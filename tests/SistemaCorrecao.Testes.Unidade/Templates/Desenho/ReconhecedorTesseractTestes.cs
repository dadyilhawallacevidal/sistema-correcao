using System.Diagnostics;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;
using SkiaSharp;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>US1.6 e FR-031: o OCR como processo, com executáveis falsos em shell e o real quando instalado.</summary>
public sealed class ReconhecedorTesseractTestes : IDisposable
{
    private const string Sentinela = "SENTINELA-DE-DADO-DO-CARTAO";

    private readonly string _pasta = Directory.CreateTempSubdirectory("ocr-testes-").FullName;

    public void Dispose() => Directory.Delete(_pasta, recursive: true);

    private static byte[] Recorte(string texto = "teste")
    {
        using var bitmap = new SKBitmap(900, 80);
        using (var tela = new SKCanvas(bitmap))
        {
            tela.Clear(SKColors.White);
            MasterEnviadoSintetico.Escrever(tela, new TextoImpresso(texto, FamiliasDeFonte.Padrao, 12, 10, 60));
        }

        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private ReconhecedorTesseract Falso(string corpo, TimeSpan? porRegiao = null)
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Os executáveis falsos são scripts de shell.");
        var script = Path.Combine(_pasta, "tesseract-falso");
        File.WriteAllText(script, "#!/bin/sh\n" + corpo + "\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        return new ReconhecedorTesseract(new OpcoesDoOcr(script, porRegiao, _pasta));
    }

    private string[] Temporarios() => Directory.GetFiles(_pasta, "ocr-*.png");

    [Fact]
    public async Task Reconhecer_SemOPrograma_DeveLancarIndisponivel()
    {
        var reconhecedor = new ReconhecedorTesseract(
            new OpcoesDoOcr(Path.Combine(_pasta, "nao-existe"), DiretorioTemporario: _pasta));

        await Assert.ThrowsAsync<ReconhecedorIndisponivelException>(
            () => reconhecedor.ReconhecerAsync(Recorte(), TestContext.Current.CancellationToken));
        Assert.Empty(Temporarios());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reconhecer_ProgramaLento_DeveMatarAArvoreEApagarOTemporario(bool cancelado)
    {
        var pids = Path.Combine(_pasta, "pids");
        var reconhecedor = Falso(
            $"sleep 30 &\necho \"$$ $!\" > '{pids}'\nwait", cancelado ? null : TimeSpan.FromSeconds(1));
        using var cancelamento = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        if (cancelado)
        {
            cancelamento.CancelAfter(TimeSpan.FromSeconds(1));
        }

        var erro = await Record.ExceptionAsync(() => reconhecedor.ReconhecerAsync(Recorte(), cancelamento.Token));

        if (cancelado)
        {
            Assert.IsAssignableFrom<OperationCanceledException>(erro);
        }
        else
        {
            Assert.IsType<TimeoutException>(erro);
        }

        Assert.Empty(Temporarios());
        var processos = (await File.ReadAllTextAsync(pids, TestContext.Current.CancellationToken))
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(p => int.Parse(p, System.Globalization.CultureInfo.InvariantCulture))
            .ToList();
        Assert.Equal(2, processos.Count);
        foreach (var processo in processos)
        {
            Assert.True(await TerminouAsync(processo), $"O processo {processo} continua vivo.");
        }
    }

    /// <summary>Espera um instante: o filho órfão morto ainda é recolhido pelo sistema.</summary>
    private static async Task<bool> TerminouAsync(int pid)
    {
        for (var tentativa = 0; tentativa < 50; tentativa++)
        {
            var estado = $"/proc/{pid}/stat";
            try
            {
                if (!File.Exists(estado) || (await File.ReadAllTextAsync(estado)).Contains(") Z ", StringComparison.Ordinal))
                {
                    return true;
                }
            }
            catch (IOException)
            {
                return true; // O processo saiu entre a consulta e a leitura.
            }

            await Task.Delay(100);
        }

        return false;
    }

    [Theory]
    [InlineData("Erro qualquer", false)]
    [InlineData("Failed loading language 'por'", true)]
    public async Task Reconhecer_ProgramaComFalha_NaoDeveExporASaidaDeErro(string motivo, bool indisponivel)
    {
        var reconhecedor = Falso($"echo \"{motivo} {Sentinela}\" >&2\necho {Sentinela}\nexit 1");
        TextoReconhecido? lido = null;

        var erro = await Record.ExceptionAsync(
            async () => lido = await reconhecedor.ReconhecerAsync(Recorte(), TestContext.Current.CancellationToken));

        Assert.Null(lido);
        Assert.Equal(indisponivel, erro is ReconhecedorIndisponivelException);
        Assert.DoesNotContain(Sentinela, erro?.ToString() ?? string.Empty, StringComparison.Ordinal);
        Assert.Empty(Temporarios());
    }

    [Fact]
    public async Task Reconhecer_Tsv_DeveJuntarAsPalavrasPorLinhaComAConfiancaMedia()
    {
        const string cabecalho = "level page block par line word left top width height conf text";
        string[] registros =
        [
            cabecalho, "4 1 1 1 1 0 0 0 1 1 -1 ", "5 1 1 1 1 1 0 0 1 1 90 Não", "5 1 1 1 1 2 0 0 1 1 80 rasure",
            "5 1 1 1 2 1 0 0 1 1 100 aqui",
        ];
        var saida = string.Concat(registros.Select(r => r.Replace(" ", "\\t", StringComparison.Ordinal) + "\\n"));

        var lido = await Falso($"printf '{saida}'").ReconhecerAsync(Recorte(), TestContext.Current.CancellationToken);

        Assert.Equal(new TextoReconhecido("Não rasure\naqui", 90), lido);
    }

    [Fact]
    public async Task Reconhecer_ComOTesseractInstalado_DeveLerEmPortugues()
    {
        var reconhecedor = new ReconhecedorTesseract(new OpcoesDoOcr(DiretorioTemporario: _pasta));
        TextoReconhecido? lido = null;
        try
        {
            lido = await reconhecedor.ReconhecerAsync(
                Recorte("Não rasure o cartão de respostas"), TestContext.Current.CancellationToken);
        }
        catch (ReconhecedorIndisponivelException)
        {
            Assert.Skip("Sem o tesseract com o idioma por nesta máquina.");
        }

        Assert.Equal("Não rasure o cartão de respostas", lido!.Texto);
        Assert.True(lido.ConfiancaMedia >= 80);
        Assert.Empty(Temporarios());
    }
}
