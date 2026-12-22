using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Avaliacoes.Application.Portas;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Infra.Dados;

namespace SistemaCorrecao.Avaliacoes.Infra.Persistencia;

/// <summary>Só leitura de id e nome no banco comum: não há porta de Identidade para isso.</summary>
public sealed class NomesDeUsuarios(AppDbContext db) : INomesDeUsuarios
{
    public async Task<IReadOnlyDictionary<long, string>> ObterAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => ids.Count == 0
            ? new Dictionary<long, string>()
            : await db.Usuarios.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Nome, ct);
}

public sealed class ClienteAtual(AppDbContext db, ITenantAtual tenant) : IClienteAtual
{
    public async Task<Guid> PublicIdAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio();
        return await db.Clientes.AsNoTracking().Where(c => c.Id == id).Select(c => c.PublicId).SingleAsync(ct);
    }
}
