using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Identidade.Domain;

namespace SistemaCorrecao.Identidade.Application.Factories;

public static class UsuarioFactory
{
    public static Usuario Create(long? empresaId, string nome, string email, Perfil perfil, string senhaHash)
        => new(empresaId, nome, email, perfil, senhaHash);
}

public static class VinculoFactory
{
    public static VinculoUsuarioCliente Create(long usuarioId, long clienteId, long? unidadeId)
        => new(usuarioId, clienteId, unidadeId);
}

public static class RefreshTokenFactory
{
    public static RefreshToken Create(
        long usuarioId,
        Guid sessaoId,
        string tokenHash,
        string jti,
        long? clienteAtivoId,
        long? unidadeId,
        bool persistente,
        DateTime criadoEm,
        DateTime expiraEm)
        => new(usuarioId, sessaoId, tokenHash, jti, clienteAtivoId, unidadeId, persistente, criadoEm, expiraEm);
}
