using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Infra.Dados;

namespace SistemaCorrecao.Identidade.Infra.Repositorios;

public sealed class VinculoRepositorio(AppDbContext db) : IVinculoRepositorio
{
    public async Task<IReadOnlyList<VinculoDetalhado>> ListarAsync(long usuarioId, CancellationToken ct)
    {
        // Vínculos cruzam clientes: o filtro de tenant das unidades é ignorado, com o cliente explícito.
        var linhas = await (
            from v in db.Vinculos
            where v.UsuarioId == usuarioId
            join c in db.Clientes on v.ClienteId equals c.Id
            orderby c.Nome
            select new
            {
                Vinculo = v,
                Cliente = c,
                Unidade = db.Unidades
                    .IgnoreQueryFilters()
                    .Where(u => u.Id == v.UnidadeId && u.TenantId == v.ClienteId)
                    .Select(u => new { u.PublicId, u.Nome })
                    .FirstOrDefault(),
            }).ToListAsync(ct);

        return
        [
            .. linhas.Select(l => new VinculoDetalhado(
                l.Vinculo,
                l.Cliente.PublicId,
                l.Cliente.Nome,
                l.Cliente.Slug,
                l.Cliente.LogoHash,
                l.Cliente.Ativo,
                l.Unidade?.PublicId,
                l.Unidade?.Nome)),
        ];
    }

    public Task<VinculoUsuarioCliente?> ObterAsync(long usuarioId, long clienteId, CancellationToken ct)
        => db.Vinculos.FirstOrDefaultAsync(v => v.UsuarioId == usuarioId && v.ClienteId == clienteId, ct);

    public void Adicionar(VinculoUsuarioCliente vinculo) => db.Vinculos.Add(vinculo);

    public void Remover(VinculoUsuarioCliente vinculo) => db.Vinculos.Remove(vinculo);

    public async Task RemoverTodosAsync(long usuarioId, CancellationToken ct)
        => db.Vinculos.RemoveRange(await db.Vinculos.Where(v => v.UsuarioId == usuarioId).ToListAsync(ct));
}

public sealed class SessaoRepositorio(AppDbContext db) : ISessaoRepositorio
{
    public Task<RefreshToken?> ObterPorHashAsync(string tokenHash, CancellationToken ct)
        => db.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash, ct);

    public async Task<SessaoAtual?> ObterPorJtiAsync(string jti, CancellationToken ct)
    {
        var linha = await (
            from t in db.RefreshTokens
            where t.Jti == jti
            join u in db.Usuarios on t.UsuarioId equals u.Id
            select new { Token = t, Usuario = u }).FirstOrDefaultAsync(ct);

        return linha is null ? null : new SessaoAtual(linha.Usuario, linha.Token);
    }

    public async Task<bool> ConsumirAsync(long id, string substituidoPor, CancellationToken ct)
        => await db.RefreshTokens
            .Where(t => t.Id == id && t.SubstituidoPor == null && t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.SubstituidoPor, substituidoPor), ct) == 1;

    public Task RevogarSessaoAsync(Guid sessaoId, DateTime agora, CancellationToken ct)
        => RevogarAsync(db.RefreshTokens.Where(t => t.SessaoId == sessaoId), agora, ct);

    public Task RevogarDoUsuarioAsync(long usuarioId, DateTime agora, CancellationToken ct)
        => RevogarAsync(db.RefreshTokens.Where(t => t.UsuarioId == usuarioId), agora, ct);

    public async Task RevogarPorClienteAsync(long usuarioId, long clienteId, DateTime agora, CancellationToken ct)
    {
        var sessoes = await db.RefreshTokens
            .Where(t => t.UsuarioId == usuarioId && t.ClienteAtivoId == clienteId && t.RevogadoEm == null)
            .Select(t => t.SessaoId)
            .Distinct()
            .ToListAsync(ct);

        await RevogarAsync(db.RefreshTokens.Where(t => sessoes.Contains(t.SessaoId)), agora, ct);
    }

    public void Adicionar(RefreshToken token) => db.RefreshTokens.Add(token);

    private static Task RevogarAsync(IQueryable<RefreshToken> tokens, DateTime agora, CancellationToken ct)
        => tokens.Where(t => t.RevogadoEm == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevogadoEm, agora), ct);
}

public sealed class TentativaLoginRepositorio(AppDbContext db) : ITentativaLoginRepositorio
{
    public async Task<DateTime?> ReservarAsync(string email, DateTime agora, CancellationToken ct)
    {
        var bloqueadoAte = agora.Add(TentativaLogin.Bloqueio);
        while (true)
        {
            await db.Database.ExecuteSqlAsync(
                $"INSERT INTO tentativa_login (email, falhas, bloqueado_ate, atualizado_em) VALUES ({email}, 0, NULL, {agora}) ON DUPLICATE KEY UPDATE falhas = falhas",
                ct);

            // O UPDATE trava a linha, então as simultâneas entram uma a uma. O MySQL aplica o SET em
            // ordem: bloqueado_ate ainda vê o valor antigo de falhas.
            var contadas = await db.Database.ExecuteSqlAsync(
                $"UPDATE tentativa_login SET bloqueado_ate = IF(falhas + 1 >= {TentativaLogin.MaximoFalhas}, {bloqueadoAte}, NULL), falhas = IF(falhas + 1 >= {TentativaLogin.MaximoFalhas}, 0, falhas + 1), atualizado_em = {agora} WHERE email = {email} AND (bloqueado_ate IS NULL OR bloqueado_ate <= {agora})",
                ct);
            if (contadas == 1)
            {
                return null;
            }

            var vigente = await db.TentativasLogin.Where(t => t.Email == email).Select(t => t.BloqueadoAte).FirstOrDefaultAsync(ct);
            if (vigente > agora)
            {
                return vigente;
            }

            // A linha foi apagada por um login bem-sucedido no meio do caminho: conta de novo.
        }
    }

    public Task LimparAsync(string email, CancellationToken ct)
        => db.TentativasLogin.Where(t => t.Email == email).ExecuteDeleteAsync(ct);
}
