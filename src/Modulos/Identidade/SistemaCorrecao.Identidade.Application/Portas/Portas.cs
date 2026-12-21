using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Identidade.Application.Portas;

public interface IHashSenha
{
    string Gerar(string senha);

    bool Verificar(string hash, string senha);

    /// <summary>Gasta o mesmo tempo de uma verificação real quando o e-mail não existe.</summary>
    void VerificarFicticio(string senha);
}

public sealed record DadosAccessToken(
    Guid UsuarioId,
    string Nome,
    Perfil Perfil,
    Guid? EmpresaId,
    Guid? ClienteId,
    Guid? UnidadeId,
    bool TrocaSenha);

public sealed record AccessEmitido(string Token, string Jti, DateTime ExpiraEm);

public interface ITokenService
{
    AccessEmitido EmitirAccess(DadosAccessToken dados);

    /// <summary>Token opaco aleatório; só o hash é guardado.</summary>
    string GerarRefresh();
}
