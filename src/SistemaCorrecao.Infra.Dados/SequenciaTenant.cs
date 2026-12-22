using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;

namespace SistemaCorrecao.Infra.Dados;

/// <summary>Linha de <c>sequencia_tenant</c>: o próximo número livre de uma sequência do cliente.</summary>
public sealed class SequenciaDeTenant : IDeTenant
{
    public long TenantId { get; private set; }

    public string Nome { get; private set; } = string.Empty;

    public int Proximo { get; private set; }
}

public sealed class SequenciaTenant(AppDbContext db, ITenantAtual tenant) : ISequenciaTenant
{
    public async Task<int> ProximoAsync(string nome, CancellationToken ct)
    {
        var cliente = tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

        // Um comando só, atômico: a linha fica travada até o fim da transação de quem chamou.
        var reservado = await db.Database
            .SqlQuery<int>(
                $"INSERT INTO sequencia_tenant (tenant_id, nome, proximo) VALUES ({cliente}, {nome}, 2) ON CONFLICT (tenant_id, nome) DO UPDATE SET proximo = sequencia_tenant.proximo + 1 RETURNING proximo - 1 AS \"Value\"")
            .ToListAsync(ct);

        return reservado[0];
    }
}
