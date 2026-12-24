using System.Collections.Concurrent;

namespace SistemaCorrecao.Templates.Application.Services;

/// <summary>
/// Quem grava imagens de um template, um por vez: a contagem do limite e a compensação de uma gravação que falhou valem
/// só assim. É <b>singleton</b> (uma instância da API) e separada da vez do OCR (<see cref="SemaforoDeImportacao"/>).
/// </summary>
public sealed class TravasPorTemplate : IDisposable
{
    private readonly ConcurrentDictionary<long, SemaphoreSlim> _travas = new();

    public async Task<IDisposable> AguardarAsync(long templateId, CancellationToken ct)
    {
        var trava = _travas.GetOrAdd(templateId, _ => new SemaphoreSlim(1, 1));
        await trava.WaitAsync(ct);
        return new Posse(trava);
    }

    public void Dispose()
    {
        foreach (var trava in _travas.Values)
        {
            trava.Dispose();
        }
    }

    private sealed class Posse(SemaphoreSlim trava) : IDisposable
    {
        public void Dispose() => trava.Release();
    }
}
