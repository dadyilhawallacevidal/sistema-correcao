using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Identidade.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Identidade.Application.Factories;
using SistemaCorrecao.Identidade.Application.Portas;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Identidade.Application.Services;

/// <summary>Usuários e vínculos, com o escopo por perfil da seção 4 do contrato.</summary>
public sealed class UsuarioService(
    IUsuarioRepositorio usuarios,
    IVinculoRepositorio vinculos,
    ISessaoRepositorio sessoes,
    ITentativaLoginRepositorio tentativas,
    IEmpresaRepositorio empresas,
    IClienteRepositorio clientes,
    IUnidadeRepositorio unidades,
    IHashSenha hash,
    IRegistroAuditoria auditoria,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IContextoAtual contexto,
    TimeProvider relogio) : IUsuarioService
{
    private UsuarioAtual Eu => contexto.Usuario;

    private DateTime Agora => relogio.GetUtcNow().UtcDateTime;

    public async Task<ResultadoPaginado<UsuarioItemResponse>> ListarAsync(FiltroUsuariosRequest filtro, CancellationToken ct)
    {
        Perfil? perfil = RegrasPerfil.TentarConverter(filtro.Perfil, out var convertido) ? convertido : null;
        long? empresaId = null;
        long? clienteId = null;
        long? vinculosDoCliente = null;
        Perfil? perfilMaximo = null;

        if (filtro.ClienteId is { } clientePublicId)
        {
            var cliente = await clientes.ObterAsync(clientePublicId, ct) ?? throw Erro.NaoEncontrado();
            var visivel = Eu.Perfil switch
            {
                Perfil.AdminGeral => true,
                Perfil.AdminEmpresa => cliente.EmpresaId == Eu.EmpresaId,
                _ => cliente.Id == contexto.TenantId,
            };
            clienteId = visivel ? cliente.Id : throw Erro.NaoEncontrado();
        }

        switch (Eu.Perfil)
        {
            case Perfil.AdminGeral:
                if (filtro.EmpresaId is { } empresaPublicId)
                {
                    empresaId = (await empresas.ObterAsync(empresaPublicId, ct) ?? throw Erro.NaoEncontrado()).Id;
                }

                break;
            case Perfil.AdminEmpresa:
                empresaId = Eu.EmpresaId;
                break;
            default:
                var tenant = ExigirClienteAtivo();
                empresaId = Eu.EmpresaId;
                clienteId = tenant;
                vinculosDoCliente = tenant;
                perfilMaximo = Perfil.AdminCliente;
                break;
        }

        var pagina = await usuarios.ListarAsync(
            ConsultaHelper.Interpretar(filtro),
            new FiltroUsuarios(empresaId, clienteId, perfilMaximo, perfil, filtro.Ativo),
            vinculosDoCliente,
            ct);

        return new ResultadoPaginado<UsuarioItemResponse>(
            [.. pagina.Itens.Select(i => i.ToItemResponse())], pagina.Total, filtro.Pagina, filtro.Tamanho);
    }

    public async Task<UsuarioResponse> ObterAsync(Guid id, CancellationToken ct)
        => await DetalharAsync(await ObterVisivelAsync(id, ct), ct);

    public async Task<UsuarioCriadoResponse> CriarAsync(CriarUsuarioRequest request, CancellationToken ct)
    {
        ExigirEscrita();
        RegrasPerfil.TentarConverter(request.Perfil, out var perfil);
        if (!RegrasPerfil.PodeConceder(Eu.Perfil, perfil))
        {
            throw Erro.Validacao("perfil", "Você não pode conceder um perfil acima do seu.");
        }

        var empresaId = await ResolverEmpresaDoNovoAsync(request.EmpresaId, perfil, ct);

        var pedidos = request.Vinculos ?? [];
        if (pedidos.Count > 0 && !RegrasPerfil.AceitaVinculo(perfil))
        {
            throw Erro.Validacao("vinculos", "Este perfil não aceita vínculos.");
        }

        if (pedidos.Select(v => v.ClienteId).Distinct().Count() != pedidos.Count)
        {
            throw Erro.Validacao("vinculos", "Há clientes repetidos nos vínculos.");
        }

        List<(Cliente Cliente, Unidade? Unidade)> resolvidos = [];
        for (var i = 0; i < pedidos.Count; i++)
        {
            var cliente = await ResolverClienteAsync(empresaId!.Value, pedidos[i].ClienteId!.Value, ct);
            var unidade = await ResolverUnidadeAsync(cliente, pedidos[i].UnidadeId, $"vinculos[{i}].unidadeId", ct);
            resolvidos.Add((cliente, unidade));
        }

        var email = Usuario.NormalizarEmail(request.Email!);
        if (await usuarios.ExisteEmailAsync(email, null, ct))
        {
            throw Erro.Duplicado("Já existe um usuário com este e-mail.");
        }

        var senha = PoliticaSenha.GerarTemporaria();
        var usuario = UsuarioFactory.Create(empresaId, request.Nome!, email, perfil, hash.Gerar(senha));
        if (request.Ativo == false)
        {
            usuario.Desativar();
        }

        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                usuarios.Adicionar(usuario);
                await unidadeDeTrabalho.SalvarAsync(ct);
                foreach (var (cliente, unidade) in resolvidos)
                {
                    vinculos.Adicionar(VinculoFactory.Create(usuario.Id, cliente.Id, unidade?.Id));
                }

                await unidadeDeTrabalho.SalvarAsync(ct);
                return true;
            },
            ct);

        await AuditarAsync(TiposAuditoria.Criacao, usuario, ct);

        return (await DetalharAsync(usuario, ct)).ToCriadoResponse(senha);
    }

    public async Task<UsuarioResponse> AtualizarAsync(Guid id, AtualizarUsuarioRequest request, CancellationToken ct)
    {
        ExigirEscrita();
        var usuario = await ObterVisivelAsync(id, ct);

        if (request.EmpresaId is { } empresaInformada && empresaInformada != await EmpresaPublicaAsync(usuario.EmpresaId, ct))
        {
            throw Erro.Validacao("empresaId", "A empresa do usuário não pode ser alterada.");
        }

        RegrasPerfil.TentarConverter(request.Perfil, out var perfil);
        var ativo = request.Ativo ?? usuario.Ativo;
        var mudouPerfil = perfil != usuario.Perfil;
        var mudouAtivo = ativo != usuario.Ativo;
        var proprio = usuario.Id == Eu.Id;

        if (proprio && (mudouPerfil || mudouAtivo))
        {
            throw Erro.AcessoNegado("Você não pode alterar o próprio perfil nem o próprio acesso.");
        }

        if (mudouPerfil && !RegrasPerfil.PodeConceder(Eu.Perfil, perfil))
        {
            throw Erro.AcessoNegado("Você não pode conceder um perfil acima do seu.");
        }

        if (!proprio)
        {
            await ExigirContaExclusivaAsync(usuario, ct);
        }

        var email = Usuario.NormalizarEmail(request.Email!);
        if (await usuarios.ExisteEmailAsync(email, usuario.Id, ct))
        {
            throw Erro.Duplicado("Já existe um usuário com este e-mail.");
        }

        usuario.AtualizarDados(request.Nome!, email);
        if (mudouPerfil)
        {
            usuario.AlterarPerfil(perfil);
        }

        if (ativo)
        {
            usuario.Ativar();
        }
        else
        {
            usuario.Desativar();
        }

        var perdeVinculos = mudouPerfil && !RegrasPerfil.AceitaVinculo(perfil);
        var removidos = perdeVinculos ? await vinculos.ListarAsync(usuario.Id, ct) : [];

        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                if (perdeVinculos)
                {
                    await vinculos.RemoverTodosAsync(usuario.Id, ct);
                }

                await unidadeDeTrabalho.SalvarAsync(ct);
                if (mudouPerfil || !ativo)
                {
                    await sessoes.RevogarDoUsuarioAsync(usuario.Id, Agora, ct);
                }

                return true;
            },
            ct);

        foreach (var removido in removidos)
        {
            await AuditarVinculoAsync(TiposAuditoria.Remocao, usuario, removido.Vinculo.ClienteId, ct);
        }

        if (mudouAtivo)
        {
            await AuditarAsync(ativo ? TiposAuditoria.Reativacao : TiposAuditoria.Desativacao, usuario, ct);
        }

        return await DetalharAsync(usuario, ct);
    }

    public async Task DesativarAsync(Guid id, CancellationToken ct)
    {
        ExigirEscrita();
        var usuario = await ObterVisivelAsync(id, ct);
        ExigirOutroUsuario(usuario);
        await ExigirContaExclusivaAsync(usuario, ct);

        usuario.Desativar();
        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                await unidadeDeTrabalho.SalvarAsync(ct);
                await sessoes.RevogarDoUsuarioAsync(usuario.Id, Agora, ct);
                return true;
            },
            ct);

        await AuditarAsync(TiposAuditoria.Desativacao, usuario, ct);
    }

    public async Task<SenhaTemporariaResponse> RedefinirSenhaAsync(Guid id, CancellationToken ct)
    {
        ExigirEscrita();
        var usuario = await ObterVisivelAsync(id, ct);
        ExigirOutroUsuario(usuario);
        await ExigirContaExclusivaAsync(usuario, ct);

        var senha = PoliticaSenha.GerarTemporaria();
        usuario.DefinirSenhaTemporaria(hash.Gerar(senha));
        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                await unidadeDeTrabalho.SalvarAsync(ct);
                await sessoes.RevogarDoUsuarioAsync(usuario.Id, Agora, ct);
                await tentativas.LimparAsync(usuario.Email, ct);
                return true;
            },
            ct);

        await AuditarAsync(TiposAuditoria.RedefinicaoSenha, usuario, ct);

        return new SenhaTemporariaResponse(usuario.PublicId, senha);
    }

    public async Task<IReadOnlyList<VinculoResponse>> ListarVinculosAsync(Guid id, CancellationToken ct)
        => await VinculosVisiveisAsync(await ObterVisivelAsync(id, ct), ct);

    public async Task<(VinculoResponse Vinculo, bool Criado)> DefinirVinculoAsync(
        Guid id,
        Guid clienteId,
        DefinirVinculoRequest request,
        CancellationToken ct)
    {
        ExigirEscrita();
        var usuario = await ObterVisivelAsync(id, ct);
        ExigirOutroUsuario(usuario);
        if (!RegrasPerfil.AceitaVinculo(usuario.Perfil))
        {
            throw Erro.Validacao("perfil", "O perfil deste usuário não aceita vínculos.");
        }

        var cliente = await ResolverClienteAsync(usuario.EmpresaId!.Value, clienteId, ct);
        var unidade = await ResolverUnidadeAsync(cliente, request.UnidadeId, "unidadeId", ct);

        var vinculo = await vinculos.ObterAsync(usuario.Id, cliente.Id, ct);
        var criado = vinculo is null;
        var mudouUnidade = vinculo is not null && vinculo.UnidadeId != unidade?.Id;
        if (vinculo is null)
        {
            vinculos.Adicionar(VinculoFactory.Create(usuario.Id, cliente.Id, unidade?.Id));
        }
        else
        {
            vinculo.DefinirUnidade(unidade?.Id);
        }

        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                await unidadeDeTrabalho.SalvarAsync(ct);
                // A unidade vai no token: as sessões naquele cliente precisam ser emitidas de novo.
                if (mudouUnidade)
                {
                    await sessoes.RevogarPorClienteAsync(usuario.Id, cliente.Id, Agora, ct);
                }

                return true;
            },
            ct);

        if (criado || mudouUnidade)
        {
            await AuditarVinculoAsync(criado ? TiposAuditoria.Criacao : TiposAuditoria.Alteracao, usuario, cliente.Id, ct);
        }

        var salvo = (await vinculos.ListarAsync(usuario.Id, ct)).Single(v => v.Vinculo.ClienteId == cliente.Id);
        return (salvo.ToResponse(), criado);
    }

    public async Task RemoverVinculoAsync(Guid id, Guid clienteId, CancellationToken ct)
    {
        ExigirEscrita();
        var usuario = await ObterParaRemoverVinculoAsync(id, ct);
        ExigirOutroUsuario(usuario);

        // AdminGeral e AdminEmpresa não têm vínculos: nada a remover.
        if (usuario.EmpresaId is not { } empresaId)
        {
            return;
        }

        var cliente = await ResolverClienteAsync(empresaId, clienteId, ct);
        if (await vinculos.ObterAsync(usuario.Id, cliente.Id, ct) is not { } vinculo)
        {
            return;
        }

        vinculos.Remover(vinculo);
        await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                await unidadeDeTrabalho.SalvarAsync(ct);
                await sessoes.RevogarPorClienteAsync(usuario.Id, cliente.Id, Agora, ct);
                return true;
            },
            ct);

        await AuditarVinculoAsync(TiposAuditoria.Remocao, usuario, cliente.Id, ct);
    }

    public IReadOnlyList<PerfilResponse> ListarPerfis()
        => [.. PerfilCatalogo.Todos
            .Where(p => RegrasPerfil.PodeConceder(Eu.Perfil, p.Codigo))
            .OrderByDescending(p => p.Ordem)
            .Select(p => p.ToResponse())];

    private long ExigirClienteAtivo() => contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

    /// <summary>Quem está restrito a uma unidade não administra contas (evita ampliar o próprio escopo).</summary>
    private void ExigirEscrita()
    {
        if (contexto.UnidadeId is not null)
        {
            throw Erro.AcessoNegado("Seu acesso é restrito a uma unidade.");
        }
    }

    private void ExigirOutroUsuario(Usuario usuario)
    {
        if (usuario.Id == Eu.Id)
        {
            throw Erro.AcessoNegado("Esta operação não vale para o próprio usuário.");
        }
    }

    private async Task<Usuario> ObterVisivelAsync(Guid id, CancellationToken ct)
    {
        var tenant = Eu.Perfil >= Perfil.AdminEmpresa ? (long?)null : ExigirClienteAtivo();
        var usuario = await usuarios.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado();

        var visivel = Eu.Perfil switch
        {
            Perfil.AdminGeral => true,
            Perfil.AdminEmpresa => usuario.EmpresaId == Eu.EmpresaId,
            _ => usuario.EmpresaId == Eu.EmpresaId
                && usuario.Perfil <= Perfil.AdminCliente
                && await vinculos.ObterAsync(usuario.Id, tenant!.Value, ct) is not null,
        };

        return visivel ? usuario : throw Erro.NaoEncontrado();
    }

    /// <summary>
    /// A remoção é idempotente: depois de remover, o AdminCliente já não "vê" o usuário,
    /// mas repetir o DELETE precisa continuar respondendo 204.
    /// </summary>
    private async Task<Usuario> ObterParaRemoverVinculoAsync(Guid id, CancellationToken ct)
    {
        if (Eu.Perfil >= Perfil.AdminEmpresa)
        {
            return await ObterVisivelAsync(id, ct);
        }

        ExigirClienteAtivo();
        var usuario = await usuarios.ObterAsync(id, ct);
        return usuario is not null && usuario.EmpresaId == Eu.EmpresaId && usuario.Perfil <= Perfil.AdminCliente
            ? usuario
            : throw Erro.NaoEncontrado();
    }

    /// <summary>
    /// Um AdminCliente não mexe na conta de quem também atende outros clientes: redefinir a senha
    /// dessa conta daria a ele acesso aos dados dos outros.
    /// </summary>
    private async Task ExigirContaExclusivaAsync(Usuario usuario, CancellationToken ct)
    {
        if (Eu.Perfil >= Perfil.AdminEmpresa)
        {
            return;
        }

        if ((await vinculos.ListarAsync(usuario.Id, ct)).Any(v => v.Vinculo.ClienteId != contexto.TenantId))
        {
            throw Erro.AcessoNegado("Este usuário atende outros clientes; peça ao administrador da empresa.");
        }
    }

    private async Task<long?> ResolverEmpresaDoNovoAsync(Guid? informada, Perfil perfil, CancellationToken ct)
    {
        if (Eu.Perfil != Perfil.AdminGeral)
        {
            if (Eu.Perfil < Perfil.AdminEmpresa)
            {
                ExigirClienteAtivo();
            }

            return informada is null || informada == await EmpresaPublicaAsync(Eu.EmpresaId, ct)
                ? Eu.EmpresaId
                : throw Erro.AcessoNegado("Você só cria usuários na própria empresa.");
        }

        if (perfil == Perfil.AdminGeral)
        {
            return informada is null
                ? null
                : throw Erro.Validacao("empresaId", "O administrador da plataforma não pertence a uma empresa.");
        }

        return informada is { } id
            ? (await empresas.ObterAsync(id, ct) ?? throw Erro.NaoEncontrado()).Id
            : throw Erro.Validacao("empresaId", "Informe a empresa do usuário.");
    }

    private async Task<Cliente> ResolverClienteAsync(long empresaId, Guid clienteId, CancellationToken ct)
    {
        var cliente = await clientes.ObterAsync(clienteId, ct);
        var foraDoEscopo = cliente is null
            || cliente.EmpresaId != empresaId
            || (Eu.Perfil < Perfil.AdminEmpresa && cliente.Id != contexto.TenantId);

        return foraDoEscopo ? throw Erro.NaoEncontrado() : cliente!;
    }

    private async Task<Unidade?> ResolverUnidadeAsync(Cliente cliente, Guid? unidadeId, string campo, CancellationToken ct)
    {
        if (unidadeId is not { } id)
        {
            return null;
        }

        if (await unidades.ObterDoClienteAsync(cliente.Id, id, ct) is { } unidade)
        {
            return unidade;
        }

        // "De outro cliente" só é dito a quem enxerga o outro cliente; aos demais, não existe.
        if (Eu.Perfil >= Perfil.AdminEmpresa
            && await unidades.ObterEmpresaDaUnidadeAsync(id, ct) is { } dona
            && dona == cliente.EmpresaId)
        {
            throw Erro.Validacao(campo, "A unidade não pertence ao cliente.");
        }

        throw Erro.NaoEncontrado();
    }

    private async Task<Guid?> EmpresaPublicaAsync(long? empresaId, CancellationToken ct)
        => empresaId is { } id ? (await empresas.ObterPorIdAsync(id, ct))?.PublicId : null;

    private async Task<IReadOnlyList<VinculoResponse>> VinculosVisiveisAsync(Usuario usuario, CancellationToken ct)
    {
        var todos = await vinculos.ListarAsync(usuario.Id, ct);
        var visiveis = Eu.Perfil >= Perfil.AdminEmpresa
            ? todos
            : todos.Where(v => v.Vinculo.ClienteId == contexto.TenantId);

        return [.. visiveis.Select(v => v.ToResponse())];
    }

    private async Task<UsuarioResponse> DetalharAsync(Usuario usuario, CancellationToken ct)
        => usuario.ToResponse(
            await EmpresaPublicaAsync(usuario.EmpresaId, ct),
            await VinculosVisiveisAsync(usuario, ct));

    private Task AuditarAsync(string tipo, Usuario alvo, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(tipo, Eu.Id, alvo.EmpresaId, contexto.TenantId, alvo.Email, "usuario"), ct);

    private Task AuditarVinculoAsync(string tipo, Usuario alvo, long clienteId, CancellationToken ct)
        => auditoria.RegistrarAsync(
            new EventoAuditoria(tipo, Eu.Id, alvo.EmpresaId, clienteId, alvo.Email, "vinculo"), ct);
}
