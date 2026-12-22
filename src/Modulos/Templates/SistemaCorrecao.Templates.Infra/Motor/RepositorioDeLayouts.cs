using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OmrEngine.Contracts;
using OmrEngine.Layouts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Infra.Motor;

/// <summary>
/// <see cref="ILayoutRepository"/> do motor sobre o banco e o armazenamento (contrato, 6.2). A chave é
/// <c>{clienteId:N}/{layoutId:N}</c>: o tenant vem dela, num escopo próprio, porque o motor chama de forma
/// síncrona e fora do contexto da requisição. Versão publicada é imutável, então a mesma chave devolve a
/// mesma instância enquanto estiver no cache (LRU por quantidade).
/// </summary>
public sealed class RepositorioDeLayouts(IServiceScopeFactory escopos) : ILayoutRepository
{
    public const int Capacidade = 64;

    private readonly Lock _trava = new();
    private readonly LinkedList<(string Chave, TemplateLayout Layout)> _recentes = new();
    private readonly Dictionary<string, LinkedListNode<(string Chave, TemplateLayout Layout)>> _cache =
        new(StringComparer.Ordinal);

    /// <summary>Sem tenant não há o que listar; o leitor não usa este método.</summary>
    public IReadOnlyList<string> ListarChaves() => [];

    public TemplateLayout Carregar(string chave)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(chave);
        if (DoCache(chave) is { } guardado)
        {
            return guardado;
        }

        var layout = CarregarAsync(chave).GetAwaiter().GetResult()
            ?? throw new KeyNotFoundException($"Não há layout publicado com a chave '{chave}'.");
        return Guardar(chave, layout);
    }

    private TemplateLayout? DoCache(string chave)
    {
        lock (_trava)
        {
            if (!_cache.TryGetValue(chave, out var no))
            {
                return null;
            }

            _recentes.Remove(no);
            _recentes.AddFirst(no);
            return no.Value.Layout;
        }
    }

    private TemplateLayout Guardar(string chave, TemplateLayout layout)
    {
        lock (_trava)
        {
            // Duas cargas simultâneas: vale a primeira, para todos receberem a mesma instância.
            if (_cache.TryGetValue(chave, out var existente))
            {
                return existente.Value.Layout;
            }

            _cache[chave] = _recentes.AddFirst((chave, layout));
            if (_cache.Count > Capacidade)
            {
                _cache.Remove(_recentes.Last!.Value.Chave);
                _recentes.RemoveLast();
            }

            return layout;
        }
    }

    private async Task<TemplateLayout?> CarregarAsync(string chave)
    {
        if (chave.Split('/') is not [var parteCliente, var parteLayout]
            || !Guid.TryParseExact(parteCliente, "N", out var clienteId)
            || !Guid.TryParseExact(parteLayout, "N", out var layoutId))
        {
            return null;
        }

        await using var escopo = escopos.CreateAsyncScope();
        var servicos = escopo.ServiceProvider;
        var db = servicos.GetRequiredService<AppDbContext>();
        var tenant = await db.Clientes
            .Where(c => c.PublicId == clienteId)
            .Select(c => (long?)c.Id)
            .FirstOrDefaultAsync();
        if (tenant is null)
        {
            return null;
        }

        servicos.GetRequiredService<ContextoAtual>()
            .Definir(new UsuarioAtual(0, Guid.Empty, Perfil.Leitor, null, string.Empty), tenant);

        var versao = await db.Set<VersaoLayout>()
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.PublicId == layoutId && l.PublicadoEm != null);
        if (versao is not { ArquivoLayout: { } arquivoLayout, ArquivoReferencia: { } arquivoReferencia })
        {
            return null;
        }

        var armazenamento = servicos.GetRequiredService<IArmazenamentoArquivos>();
        var json = await armazenamento.LerBytesAsync(arquivoLayout, CancellationToken.None);
        var referencia = await armazenamento.LerBytesAsync(arquivoReferencia, CancellationToken.None);
        return json is null || referencia is null
            ? null
            : TemplateLayoutJson.Desserializar(Encoding.UTF8.GetString(json)) with { ReferenciaPng = referencia };
    }
}
