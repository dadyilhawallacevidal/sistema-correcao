using Microsoft.EntityFrameworkCore;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Infra.Dados;

public sealed class ClienteAtual(AppDbContext db, ITenantAtual tenant) : IClienteAtual
{
    private (long Tenant, ClienteAtivo Cliente)? _lido;

    public async Task<ClienteAtivo> ObterAsync(CancellationToken ct)
    {
        var id = tenant.TenantId ?? throw Erro.ClienteAtivoObrigatorio();
        if (_lido is { } lido && lido.Tenant == id)
        {
            return lido.Cliente;
        }

        var cliente = await db.Clientes
            .Where(c => c.Id == id)
            .Select(c => new ClienteAtivo(c.PublicId, c.Slug))
            .FirstOrDefaultAsync(ct) ?? throw Erro.NaoEncontrado();
        _lido = (id, cliente);
        return cliente;
    }
}
