using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Infra.Repositorios;

public sealed class PedidoDeCorrecaoRepositorio(AppDbContext db, ITenantAtual tenant, TimeProvider relogio)
    : IPedidoDeCorrecaoRepositorio
{
    public Task RegistrarAsync(long simuladoId, long alunoId, CancellationToken ct)
    {
        var cliente = tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio();
        var agora = relogio.GetUtcNow().UtcDateTime;

        // Um comando só: pedidos ao mesmo tempo não se perdem nem colidem.
        return db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO resultado_pedido (tenant_id, simulado_id, aluno_id, versao, versao_atendida, criado_em, atualizado_em)
            VALUES ({cliente}, {simuladoId}, {alunoId}, 1, 0, {agora}, {agora})
            ON CONFLICT (tenant_id, simulado_id, aluno_id)
            DO UPDATE SET versao = resultado_pedido.versao + 1, atualizado_em = {agora}
            """,
            ct);
    }

    public async Task<IReadOnlyList<PedidoLido>> LerAsync(long simuladoId, long? alunoId, CancellationToken ct)
        => await db.Set<PedidoDeCorrecao>()
            .AsNoTracking()
            .Where(p => p.SimuladoId == simuladoId && (alunoId == null || p.AlunoId == alunoId))
            .Select(p => new PedidoLido(p.Id, p.Versao))
            .ToListAsync(ct);

    public async Task MarcarAtendidosAsync(IReadOnlyCollection<PedidoLido> pedidos, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        foreach (var grupo in pedidos.GroupBy(p => p.Versao))
        {
            var versao = grupo.Key;
            var ids = grupo.Select(p => p.Id).ToList();
            await db.Set<PedidoDeCorrecao>()
                .Where(p => ids.Contains(p.Id) && p.VersaoAtendida < versao)
                .ExecuteUpdateAsync(
                    s => s.SetProperty(p => p.VersaoAtendida, versao).SetProperty(p => p.AtualizadoEm, agora), ct);
        }
    }

    public Task<bool> HaPendenteAsync(long simuladoId, CancellationToken ct)
        => db.Set<PedidoDeCorrecao>().AnyAsync(p => p.SimuladoId == simuladoId && p.Versao > p.VersaoAtendida, ct);
}
