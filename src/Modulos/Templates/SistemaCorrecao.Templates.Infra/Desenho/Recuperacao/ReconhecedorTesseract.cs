using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using OpenCvSharp;
using SistemaCorrecao.Templates.Application.Portas;

namespace SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;

/// <param name="Executavel">Configuração <c>Ocr:Executavel</c>; sem ela, o <c>tesseract</c> do <c>PATH</c>.</param>
/// <param name="PorRegiao">Prazo de cada recorte; nulo = 10 segundos.</param>
/// <param name="DiretorioTemporario">Onde o recorte é gravado para o processo ler; nulo = o do sistema.</param>
public sealed record OpcoesDoOcr(
    string? Executavel = null, TimeSpan? PorRegiao = null, string? DiretorioTemporario = null);

/// <summary>
/// O <c>tesseract</c> como processo, um por recorte, com saída TSV. O que ele lê e o que escreve na saída de erro não vão
/// para log nem para mensagem (FR-031): só o texto reconhecido é devolvido.
/// </summary>
public sealed class ReconhecedorTesseract(OpcoesDoOcr opcoes) : IReconhecedorDeTexto
{
    /// <summary>Papel em volta do recorte: o reconhecimento erra em letras encostadas na borda.</summary>
    private const int Borda = 10;

    private const string Indisponivel = "O programa de reconhecimento de texto não está disponível.";

    private static readonly TimeSpan PrazoPadrao = TimeSpan.FromSeconds(10);

    public async Task<TextoReconhecido?> ReconhecerAsync(byte[] png, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var arquivo = Path.Combine(opcoes.DiretorioTemporario ?? Path.GetTempPath(), $"ocr-{Guid.NewGuid():N}.png");
        try
        {
            if (ComBorda(png) is not { } recorte)
            {
                return null;
            }

            await File.WriteAllBytesAsync(arquivo, recorte, ct);
            return await ExecutarAsync(arquivo, ct);
        }
        finally
        {
            File.Delete(arquivo);
        }
    }

    private async Task<TextoReconhecido?> ExecutarAsync(string arquivo, CancellationToken ct)
    {
        using var processo = new Process
        {
            StartInfo = new ProcessStartInfo(opcoes.Executavel ?? "tesseract")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                UseShellExecute = false,
                CreateNoWindow = true,
            },
        };
        foreach (var argumento in (string[])[arquivo, "stdout", "-l", "por", "--psm", "6", "tsv"])
        {
            processo.StartInfo.ArgumentList.Add(argumento);
        }

        // Os dois processos paralelos já usam os núcleos; as threads internas só disputariam entre si.
        processo.StartInfo.Environment["OMP_THREAD_LIMIT"] = "1";
        try
        {
            processo.Start();
        }
        catch (Win32Exception erro)
        {
            throw new ReconhecedorIndisponivelException(Indisponivel, erro);
        }

        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(opcoes.PorRegiao ?? PrazoPadrao);
        string saida, erros;
        try
        {
            var lendoSaida = processo.StandardOutput.ReadToEndAsync(prazo.Token);
            var lendoErros = processo.StandardError.ReadToEndAsync(prazo.Token);
            await Task.WhenAll(lendoSaida, lendoErros, processo.WaitForExitAsync(prazo.Token));
            (saida, erros) = (await lendoSaida, await lendoErros);
        }
        catch (OperationCanceledException)
        {
            await EncerrarAsync(processo);
            ct.ThrowIfCancellationRequested();
            throw new TimeoutException("O reconhecimento de texto passou do prazo.");
        }

        if (processo.ExitCode == 0)
        {
            return Interpretar(saida);
        }

        // Sem o idioma instalado, nenhum recorte vai funcionar.
        return erros.Contains("Failed loading language", StringComparison.Ordinal)
            ? throw new ReconhecedorIndisponivelException(Indisponivel)
            : null;
    }

    private static async Task EncerrarAsync(Process processo)
    {
        try
        {
            processo.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // Já tinha terminado.
        }

        await processo.WaitForExitAsync(CancellationToken.None);
    }

    private static byte[]? ComBorda(byte[] png)
    {
        using var original = Cv2.ImDecode(png, ImreadModes.Color);
        if (original.Empty())
        {
            return null;
        }

        using var comBorda = new Mat();
        Cv2.CopyMakeBorder(original, comBorda, Borda, Borda, Borda, Borda, BorderTypes.Constant, Scalar.All(255));
        Cv2.ImEncode(".png", comBorda, out var saida);
        return saida;
    }

    /// <summary>Palavras (nível 5 do TSV) juntadas por linha; a confiança é a média delas.</summary>
    private static TextoReconhecido? Interpretar(string tsv)
    {
        List<(string Linha, string Palavra, double Confianca)> palavras = [];
        foreach (var registro in tsv.Split('\n'))
        {
            // level page block par line word left top width height conf text
            var campos = registro.TrimEnd('\r').Split('\t');
            if (campos.Length >= 12 && campos[0] == "5" && !string.IsNullOrWhiteSpace(campos[11])
                && double.TryParse(campos[10], NumberStyles.Float, CultureInfo.InvariantCulture, out var confianca))
            {
                palavras.Add(($"{campos[2]}.{campos[3]}.{campos[4]}", campos[11].Trim(), confianca));
            }
        }

        return palavras.Count == 0
            ? null
            : new TextoReconhecido(
                string.Join('\n', palavras.GroupBy(p => p.Linha).Select(l => string.Join(' ', l.Select(p => p.Palavra)))),
                palavras.Average(p => p.Confianca));
    }
}
