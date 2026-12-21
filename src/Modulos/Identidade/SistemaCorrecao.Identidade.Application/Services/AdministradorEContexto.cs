using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Identidade.Application.Factories;
using SistemaCorrecao.Identidade.Application.Portas;
using SistemaCorrecao.Identidade.Contracts;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Identidade.Application.Services;

public sealed class CriadorDeAdministradorEmpresa(IUsuarioRepositorio usuarios, IHashSenha hash) : ICriadorDeAdministradorEmpresa
{
    public async Task<AdministradorCriado> CriarAsync(long empresaId, string nome, string email, CancellationToken ct)
    {
        var normalizado = Usuario.NormalizarEmail(email);
        if (await usuarios.ExisteEmailAsync(normalizado, null, ct))
        {
            throw Erro.Duplicado("Já existe um usuário com o e-mail do administrador.");
        }

        var senha = PoliticaSenha.GerarTemporaria();
        var usuario = UsuarioFactory.Create(empresaId, nome, normalizado, Perfil.AdminEmpresa, hash.Gerar(senha));
        usuarios.Adicionar(usuario);

        return new AdministradorCriado(usuario.PublicId, usuario.Email, senha);
    }
}

/// <summary>Cria o primeiro AdminGeral na inicialização, se ainda não houver nenhum.</summary>
public sealed class SemeadorAdminGeral(
    IUsuarioRepositorio usuarios,
    IHashSenha hash,
    IUnidadeDeTrabalho unidadeDeTrabalho)
{
    public async Task<bool> SemearAsync(string nome, string email, string senha, CancellationToken ct)
    {
        if (await usuarios.ExisteAdminGeralAsync(ct))
        {
            return false;
        }

        usuarios.Adicionar(UsuarioFactory.Create(null, nome, email, Perfil.AdminGeral, hash.Gerar(senha)));
        await unidadeDeTrabalho.SalvarAsync(ct);
        return true;
    }
}

/// <summary>Claims do access token que o servidor traduz para ids internos.</summary>
public sealed record ClaimsDaRequisicao(Guid UsuarioId, string Jti, Guid? ClienteId, Guid? UnidadeId);

/// <summary>Preenche o contexto da requisição: o tenant vem só do claim, traduzido no servidor.</summary>
public sealed class CarregadorDeContexto(
    ISessaoRepositorio sessoes,
    IClienteRepositorio clientes,
    IUnidadeRepositorio unidades)
{
    /// <returns>Falso quando o token não vale mais (sessão revogada, usuário inativo ou claim órfão).</returns>
    public async Task<bool> CarregarAsync(
        ClaimsDaRequisicao claims,
        ContextoAtual contexto,
        bool aceitaSessaoRevogada,
        CancellationToken ct)
    {
        var sessao = await sessoes.ObterPorJtiAsync(claims.Jti, ct);
        var usuario = sessao?.Usuario;
        if (usuario is null || usuario.PublicId != claims.UsuarioId)
        {
            return false;
        }

        if (!aceitaSessaoRevogada && (sessao!.Token.RevogadoEm is not null || !usuario.Ativo))
        {
            return false;
        }

        long? tenantId = null;
        long? unidadeId = null;
        if (claims.ClienteId is { } clientePublicId)
        {
            var cliente = await clientes.ObterAsync(clientePublicId, ct);
            if (cliente is null)
            {
                return false;
            }

            tenantId = cliente.Id;
            if (claims.UnidadeId is { } unidadePublicId)
            {
                var unidade = await unidades.ObterDoClienteAsync(cliente.Id, unidadePublicId, ct);
                if (unidade is null)
                {
                    return false;
                }

                unidadeId = unidade.Id;
            }
        }

        contexto.Definir(
            new UsuarioAtual(usuario.Id, usuario.PublicId, usuario.Perfil, usuario.EmpresaId, claims.Jti),
            tenantId,
            unidadeId);
        return true;
    }
}
