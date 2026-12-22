using System.Reflection;
using OmrEngine.Contracts;
using OmrEngine.Imaging;
using SistemaCorrecao.Leitura.Application;

namespace SistemaCorrecao.Leitura.Infra.Imagens;

/// <summary>
/// Um <see cref="OmrReader"/> por combinação de calibração (os limiares são do construtor do motor),
/// reaproveitado entre leituras. O leitor menos usado sai quando passa do máximo.
/// </summary>
internal sealed class LeitorDeCartoes : ILeitorDeCartoes, IDisposable
{
    private const int Maximo = 32;

    private readonly Dictionary<OpcoesLeitura, Entrada> _leitores = [];
    private readonly Lock _trava = new();
    private long _relogio;

    /// <summary>A versão do pacote, sem o commit; a do assembly só leva o número maior.</summary>
    public string VersaoDoMotor { get; } = typeof(OmrReader).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion.Split('+')[0]
        ?? "desconhecida";

    public async Task<LeituraCartao> LerAsync(
        byte[] imagem, TemplateLayout layout, OpcoesLeitura opcoes, CancellationToken ct)
    {
        var entrada = Pegar(opcoes);
        try
        {
            using var origem = new MemoryStream(imagem, writable: false);
            return await entrada.Leitor.LerAsync(origem, layout, ct);
        }
        finally
        {
            Devolver(entrada);
        }
    }

    public byte[] Alinhar(byte[] imagem, TemplateLayout layout, LeituraCartao leitura)
    {
        var entrada = Pegar(new OpcoesLeitura());
        try
        {
            return entrada.Leitor.AlinharParaPng(imagem, layout, leitura);
        }
        finally
        {
            Devolver(entrada);
        }
    }

    public void Dispose()
    {
        lock (_trava)
        {
            foreach (var entrada in _leitores.Values)
            {
                entrada.Leitor.Dispose();
            }

            _leitores.Clear();
        }
    }

    private Entrada Pegar(OpcoesLeitura opcoes)
    {
        lock (_trava)
        {
            if (!_leitores.TryGetValue(opcoes, out var entrada))
            {
                LiberarEspaco();
                _leitores[opcoes] = entrada = new Entrada(new OmrReader(opcoes));
            }

            entrada.EmUso++;
            entrada.UltimoUso = ++_relogio;
            return entrada;
        }
    }

    private void Devolver(Entrada entrada)
    {
        lock (_trava)
        {
            entrada.EmUso--;
        }
    }

    private void LiberarEspaco()
    {
        if (_leitores.Count < Maximo)
        {
            return;
        }

        var parado = _leitores.Where(p => p.Value.EmUso == 0).OrderBy(p => p.Value.UltimoUso).FirstOrDefault();
        if (parado.Key is not null)
        {
            _leitores.Remove(parado.Key);
            parado.Value.Leitor.Dispose();
        }
    }

    private sealed class Entrada(OmrReader leitor)
    {
        public OmrReader Leitor { get; } = leitor;

        public int EmUso { get; set; }

        public long UltimoUso { get; set; }
    }
}
