using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Application.Portas;

namespace SistemaCorrecao.Templates.Infra.Persistencia;

/// <summary>
/// Lê o id público e o slug do cliente ativo. Não há porta comum para isso; se o Tenancy ganhar uma,
/// esta classe sai.
/// </summary>
public sealed class ClienteDoContexto(AppDbContext db, ITenantAtual tenant) : IClienteDoContexto
{
    private ClienteAtual? _cliente;

    public async Task<ClienteAtual> ObterAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio();
        return _cliente ??= await db.Clientes
            .Where(c => c.Id == id)
            .Select(c => new ClienteAtual(c.PublicId, c.Slug))
            .FirstAsync(ct);
    }
}
