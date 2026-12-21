using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Contratos;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Identidade.Application.Factories;
using SistemaCorrecao.Identidade.Application.Portas;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Identidade.Application.Services;

public sealed class AutenticacaoService(
    IUsuarioRepositorio usuarios,
    IVinculoRepositorio vinculos,
    ISessaoRepositorio sessoes,
    ITentativaLoginRepositorio tentativas,
    IEmpresaRepositorio empresas,
    IClienteRepositorio clientes,
    IUnidadeRepositorio unidades,
    IHashSenha hash,
    ITokenService tokens,
    IRegistroAuditoria auditoria,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IContextoAtual contexto,
    TimeProvider relogio) : IAutenticacaoService
{
    public static readonly TimeSpan SessaoCurta = TimeSpan.FromHours(12);
    public static readonly TimeSpan SessaoLonga = TimeSpan.FromDays(7);

    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = Usuario.NormalizarEmail(request.Email!);
        await ExigirSemBloqueioAsync(email, ct);

        var usuario = await usuarios.ObterPorEmailAsync(email, ct);
        if (usuario is null)
        {
            hash.VerificarFicticio(request.Senha!);
            throw await RegistrarFalhaAsync(email, null, ct);
        }

        var dominio = TextoHelper.OpcionalMinusculo(request.Dominio);
        if (!hash.Verificar(usuario.SenhaHash, request.Senha!) || !await DominioPermiteAsync(usuario, dominio, ct))
        {
            throw await RegistrarFalhaAsync(email, usuario, ct);
        }

        await tentativas.LimparAsync(email, ct);

        if (!usuario.Ativo)
        {
            throw Erro.UsuarioInativo();
        }

        if (!await EmpresaPermiteAsync(usuario, ct))
        {
            throw Erro.EmpresaInativa();
        }

        var escolha = await EscolherClienteAsync(usuario, dominio, ct);
        usuario.RegistrarAcesso(Agora);

        var persistente = request.ManterConectado;
        var expira = Agora.Add(persistente ? SessaoLonga : SessaoCurta);
        var resposta = await EmitirAsync(usuario, escolha, Guid.CreateVersion7(), persistente, expira, ct);

        await unidadeDeTrabalho.SalvarAsync(ct);
        await auditoria.RegistrarAsync(
            new EventoAuditoria(TiposAuditoria.Login, usuario.Id, usuario.EmpresaId, escolha.Cliente?.Id), ct);

        return resposta;
    }

    public async Task<AuthResponse> RefreshAsync(RefreshRequest request, CancellationToken ct)
    {
        var token = await sessoes.ObterPorHashAsync(TextoHelper.Sha256Hex(request.RefreshToken!), ct)
            ?? throw Erro.RefreshInvalido();

        if (token.Consumido)
        {
            throw await RevogarPorReusoAsync(token, ct);
        }

        if (!token.ValidoEm(Agora))
        {
            throw Erro.RefreshInvalido();
        }

        var usuario = await usuarios.ObterPorIdAsync(token.UsuarioId, ct);
        if (usuario is not { Ativo: true } || !await EmpresaPermiteAsync(usuario, ct))
        {
            throw Erro.RefreshInvalido();
        }

        Escolha escolha;
        if (token.ClienteAtivoId is { } clienteId)
        {
            var cliente = await clientes.ObterPorIdAsync(clienteId, ct);
            escolha = await AcessarAsync(usuario, cliente, ct) ?? throw Erro.RefreshInvalido();
        }
        else
        {
            escolha = await EscolherClienteAsync(usuario, null, ct);
        }

        AuthResponse? resposta = null;
        var consumido = await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                var novo = tokens.GerarRefresh();
                if (!await sessoes.ConsumirAsync(token.Id, TextoHelper.Sha256Hex(novo), ct))
                {
                    return false;
                }

                resposta = await EmitirAsync(usuario, escolha, token.SessaoId, token.Persistente, token.ExpiraEm, ct, novo);
                await unidadeDeTrabalho.SalvarAsync(ct);
                return true;
            },
            ct);

        // Outra requisição consumiu o mesmo token no meio do caminho: também é reuso.
        return consumido ? resposta! : throw await RevogarPorReusoAsync(token, ct);
    }

    public async Task LogoutAsync(LogoutRequest? request, CancellationToken ct)
    {
        var informado = TextoHelper.Opcional(request?.RefreshToken);
        var token = informado is null
            ? (await sessoes.ObterPorJtiAsync(contexto.Usuario.Jti, ct))?.Token
            : await sessoes.ObterPorHashAsync(TextoHelper.Sha256Hex(informado), ct);

        if (token is not null && token.UsuarioId == contexto.Usuario.Id)
        {
            await sessoes.RevogarSessaoAsync(token.SessaoId, Agora, ct);
        }
    }

    public async Task<AuthResponse> TrocarClienteAsync(TrocarClienteRequest request, CancellationToken ct)
    {
        var sessao = await ExigirSessaoAsync(ct);
        var usuario = sessao.Usuario;
        if (!await EmpresaPermiteAsync(usuario, ct))
        {
            throw Erro.ClienteNaoPermitido();
        }

        var cliente = await clientes.ObterAsync(request.ClienteId!.Value, ct);
        var escolha = await AcessarAsync(usuario, cliente, ct) ?? throw Erro.ClienteNaoPermitido();

        var resposta = await RenovarSessaoAsync(sessao, escolha, () => sessoes.RevogarSessaoAsync(sessao.Token.SessaoId, Agora, ct), ct);
        await auditoria.RegistrarAsync(
            new EventoAuditoria(TiposAuditoria.TrocaCliente, usuario.Id, usuario.EmpresaId, escolha.Cliente!.Id), ct);

        return resposta;
    }

    public async Task<AuthResponse> TrocarSenhaAsync(TrocarSenhaRequest request, CancellationToken ct)
    {
        var sessao = await ExigirSessaoAsync(ct);
        var usuario = sessao.Usuario;
        if (!await EmpresaPermiteAsync(usuario, ct))
        {
            throw Erro.EmpresaInativa();
        }

        await ExigirSemBloqueioAsync(usuario.Email, ct);

        var falhas = PoliticaSenha.Validar(request.NovaSenha, usuario.Email, request.SenhaAtual);
        if (falhas.Count > 0)
        {
            throw Erro.Validacao(new Dictionary<string, string[]> { ["novaSenha"] = [.. falhas] });
        }

        if (!hash.Verificar(usuario.SenhaHash, request.SenhaAtual!))
        {
            throw await RegistrarFalhaAsync(usuario.Email, usuario, ct);
        }

        await tentativas.LimparAsync(usuario.Email, ct);
        usuario.DefinirSenha(hash.Gerar(request.NovaSenha!));

        var cliente = sessao.Token.ClienteAtivoId is { } id ? await clientes.ObterPorIdAsync(id, ct) : null;
        var escolha = await AcessarAsync(usuario, cliente, ct) ?? await EscolherClienteAsync(usuario, null, ct);

        return await RenovarSessaoAsync(sessao, escolha, () => sessoes.RevogarDoUsuarioAsync(usuario.Id, Agora, ct), ct);
    }

    public async Task<EuResponse> ObterEuAsync(CancellationToken ct)
    {
        var usuario = await usuarios.ObterPorIdAsync(contexto.Usuario.Id, ct) ?? throw Erro.NaoAutenticado();
        var cliente = contexto.TenantId is { } tenant ? await clientes.ObterPorIdAsync(tenant, ct) : null;
        var empresaId = cliente?.EmpresaId ?? usuario.EmpresaId;
        var empresa = empresaId is { } id ? await empresas.ObterPorIdAsync(id, ct) : null;
        var unidade = cliente is not null && contexto.UnidadeId is { } unidadeId
            ? await unidades.ObterPorIdDoClienteAsync(cliente.Id, unidadeId, ct)
            : null;
        var tema = Tema.Efetivo(cliente?.Tema, empresa?.Tema);

        return new EuResponse(
            new EuUsuario(usuario.PublicId, usuario.Nome, usuario.Email, usuario.Perfil.ToString(), usuario.TrocaSenhaObrigatoria),
            empresa is null ? null : new MarcaResumo(empresa.PublicId, empresa.Nome, UrlLogo.Empresa(empresa.PublicId, empresa.LogoHash)),
            cliente is null ? null : new MarcaResumo(cliente.PublicId, cliente.Nome, UrlLogo.Cliente(cliente.PublicId, cliente.LogoHash)),
            unidade is null ? null : new Referencia(unidade.PublicId, unidade.Nome),
            new TemaResponse(tema.CorPrimaria, tema.CorSecundaria),
            await ListarDisponiveisAsync(usuario, ct));
    }

    private async Task<IReadOnlyList<ClienteDisponivel>> ListarDisponiveisAsync(Usuario usuario, CancellationToken ct)
    {
        if (RegrasPerfil.AceitaVinculo(usuario.Perfil))
        {
            if (!await EmpresaPermiteAsync(usuario, ct))
            {
                return [];
            }

            return [.. (await vinculos.ListarAsync(usuario.Id, ct))
                .Where(v => v.ClienteAtivo)
                .Select(v => new ClienteDisponivel(
                    v.ClientePublicId,
                    v.ClienteNome,
                    v.ClienteSlug,
                    UrlLogo.Cliente(v.ClientePublicId, v.ClienteLogoHash),
                    v.UnidadePublicId))];
        }

        var empresaId = usuario.Perfil == Perfil.AdminGeral ? null : usuario.EmpresaId;
        return [.. (await clientes.ListarAtivosAsync(empresaId, ct))
            .Select(c => new ClienteDisponivel(c.PublicId, c.Nome, c.Slug, UrlLogo.Cliente(c.PublicId, c.LogoHash), null))];
    }

    private async Task ExigirSemBloqueioAsync(string email, CancellationToken ct)
    {
        var bloqueadoAte = await tentativas.ObterBloqueioAsync(email, ct);
        if (bloqueadoAte is { } ate && ate > Agora)
        {
            throw Erro.MuitasTentativas(ate - Agora);
        }
    }

    private async Task<ErroAplicacaoException> RegistrarFalhaAsync(string email, Usuario? usuario, CancellationToken ct)
    {
        await tentativas.RegistrarFalhaAsync(email, Agora, ct);
        await auditoria.RegistrarAsync(
            new EventoAuditoria(TiposAuditoria.LoginFalhou, usuario?.Id, usuario?.EmpresaId, Email: email), ct);
        return Erro.CredenciaisInvalidas();
    }

    private async Task<ErroAplicacaoException> RevogarPorReusoAsync(RefreshToken token, CancellationToken ct)
    {
        await sessoes.RevogarSessaoAsync(token.SessaoId, Agora, ct);
        await auditoria.RegistrarAsync(new EventoAuditoria(TiposAuditoria.RefreshReutilizado, token.UsuarioId), ct);
        return Erro.RefreshInvalido();
    }

    /// <summary>O domínio não é fronteira de segurança: impede o login de quem é de outra marca.</summary>
    private async Task<bool> DominioPermiteAsync(Usuario usuario, string? dominio, CancellationToken ct)
    {
        if (usuario.Perfil == Perfil.AdminGeral)
        {
            return true;
        }

        if (dominio is null)
        {
            return false;
        }

        if (await clientes.ObterPorDominioAsync(dominio, ct) is { } cliente)
        {
            return cliente.EmpresaId == usuario.EmpresaId
                && (usuario.Perfil == Perfil.AdminEmpresa || await vinculos.ObterAsync(usuario.Id, cliente.Id, ct) is not null);
        }

        return await empresas.ObterPorDominioAsync(dominio, ct) is { } empresa && empresa.Id == usuario.EmpresaId;
    }

    private async Task<bool> EmpresaPermiteAsync(Usuario usuario, CancellationToken ct)
        => usuario.Perfil == Perfil.AdminGeral
            || (usuario.EmpresaId is { } id && await empresas.ObterPorIdAsync(id, ct) is { Ativo: true });

    /// <summary>Nulo quando o usuário não pode operar no cliente.</summary>
    private async Task<Escolha?> AcessarAsync(Usuario usuario, Cliente? cliente, CancellationToken ct)
    {
        if (cliente is not { Ativo: true, Empresa.Ativo: true })
        {
            return null;
        }

        if (usuario.Perfil == Perfil.AdminGeral)
        {
            return new Escolha(cliente, null, null, false);
        }

        if (cliente.EmpresaId != usuario.EmpresaId)
        {
            return null;
        }

        if (usuario.Perfil == Perfil.AdminEmpresa)
        {
            return new Escolha(cliente, null, null, false);
        }

        var vinculo = (await vinculos.ListarAsync(usuario.Id, ct)).FirstOrDefault(v => v.Vinculo.ClienteId == cliente.Id);
        return vinculo is null ? null : new Escolha(cliente, vinculo.Vinculo.UnidadeId, vinculo.UnidadePublicId, false);
    }

    private async Task<Escolha> EscolherClienteAsync(Usuario usuario, string? dominio, CancellationToken ct)
    {
        if (dominio is not null
            && await clientes.ObterPorDominioAsync(dominio, ct) is { } doDominio
            && await AcessarAsync(usuario, doDominio, ct) is { } escolhaDoDominio)
        {
            return escolhaDoDominio;
        }

        if (!RegrasPerfil.AceitaVinculo(usuario.Perfil))
        {
            return Escolha.Nenhuma;
        }

        var ativos = (await vinculos.ListarAsync(usuario.Id, ct)).Where(v => v.ClienteAtivo).ToList();
        if (ativos.Count > 1)
        {
            return Escolha.Nenhuma with { RequerSelecao = true };
        }

        if (ativos.Count == 0)
        {
            return Escolha.Nenhuma;
        }

        var cliente = await clientes.ObterPorIdAsync(ativos[0].Vinculo.ClienteId, ct);
        return await AcessarAsync(usuario, cliente, ct) ?? Escolha.Nenhuma;
    }

    /// <summary>Só renova a sessão que ainda está viva no servidor.</summary>
    private async Task<SessaoAtual> ExigirSessaoAsync(CancellationToken ct)
        => await sessoes.ObterPorJtiAsync(contexto.Usuario.Jti, ct) is { Token.RevogadoEm: null, Usuario.Ativo: true } sessao
            ? sessao
            : throw Erro.NaoAutenticado();

    private async Task<AuthResponse> RenovarSessaoAsync(
        SessaoAtual sessao,
        Escolha escolha,
        Func<Task> revogar,
        CancellationToken ct)
    {
        AuthResponse? resposta = null;
        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                await revogar();
                resposta = await EmitirAsync(
                    sessao.Usuario, escolha, sessao.Token.SessaoId, sessao.Token.Persistente, sessao.Token.ExpiraEm, ct);
                await unidadeDeTrabalho.SalvarAsync(ct);
                return true;
            },
            ct);

        return resposta!;
    }

    private async Task<AuthResponse> EmitirAsync(
        Usuario usuario,
        Escolha escolha,
        Guid sessaoId,
        bool persistente,
        DateTime expiraRefresh,
        CancellationToken ct,
        string? refresh = null)
    {
        var cliente = escolha.Cliente;
        var empresaId = cliente?.Empresa?.PublicId
            ?? (usuario.EmpresaId is { } id ? (await empresas.ObterPorIdAsync(id, ct))?.PublicId : null);

        var access = tokens.EmitirAccess(new DadosAccessToken(
            usuario.PublicId,
            usuario.Nome,
            usuario.Perfil,
            empresaId,
            cliente?.PublicId,
            escolha.UnidadePublicId,
            usuario.TrocaSenhaObrigatoria));

        refresh ??= tokens.GerarRefresh();
        sessoes.Adicionar(RefreshTokenFactory.Create(
            usuario.Id,
            sessaoId,
            TextoHelper.Sha256Hex(refresh),
            access.Jti,
            cliente?.Id,
            escolha.UnidadeId,
            persistente,
            Agora,
            expiraRefresh));

        return new AuthResponse(
            access.Token,
            "Bearer",
            access.ExpiraEm,
            refresh,
            expiraRefresh,
            usuario.TrocaSenhaObrigatoria,
            escolha.RequerSelecao,
            new UsuarioSessao(usuario.PublicId, usuario.Nome, usuario.Perfil.ToString()),
            cliente is null ? null : new Referencia(cliente.PublicId, cliente.Nome));
    }

    private sealed record Escolha(Cliente? Cliente, long? UnidadeId, Guid? UnidadePublicId, bool RequerSelecao)
    {
        public static Escolha Nenhuma { get; } = new(null, null, null, false);
    }
}
