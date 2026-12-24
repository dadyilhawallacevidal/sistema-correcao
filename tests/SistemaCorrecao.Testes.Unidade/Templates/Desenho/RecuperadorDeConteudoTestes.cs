using System.Diagnostics;
using System.Globalization;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho;
using SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;
using SkiaSharp;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>Research R9 e FR-018, FR-019, FR-031: o master enviado vira componentes editáveis.</summary>
public sealed class RecuperadorDeConteudoTestes
{
    private const int Vagas = 20;

    /// <summary>OCR de mentira: responde sempre o mesmo, depois de uma espera.</summary>
    private sealed class OcrFalso(string? texto, double confianca = 95, TimeSpan espera = default) : IReconhecedorDeTexto
    {
        private int _emCurso;

        public int Simultaneos { get; private set; }

        public async Task<TextoReconhecido?> ReconhecerAsync(byte[] png, CancellationToken ct)
        {
            Simultaneos = Math.Max(Simultaneos, Interlocked.Increment(ref _emCurso));
            try
            {
                await Task.Delay(espera == default ? TimeSpan.FromMilliseconds(1) : espera, ct);
                return texto is null ? null : new TextoReconhecido(texto, confianca);
            }
            finally
            {
                Interlocked.Decrement(ref _emCurso);
            }
        }
    }

    private sealed class OcrAusente : IReconhecedorDeTexto
    {
        public Task<TextoReconhecido?> ReconhecerAsync(byte[] png, CancellationToken ct)
            => throw new ReconhecedorIndisponivelException("ausente");
    }

    private static Task<ConteudoRecuperado> Recuperar(
        MasterEnviadoSintetico master, IReconhecedorDeTexto ocr, int vagas = Vagas, TimeSpan? prazoDoOcr = null,
        CancellationToken? ct = null)
    {
        var prazos = PrazosDaImportacao.Padrao with { Ocr = prazoDoOcr ?? PrazosDaImportacao.Padrao.Ocr };
        var recuperador = new RecuperadorDeConteudo(
            ocr, new DesenhistaDeMaster(), prazos, NullLogger<RecuperadorDeConteudo>.Instance);
        return recuperador.RecuperarAsync(
            master.Png, master.Convertido, master.Geometria, vagas, ct ?? TestContext.Current.CancellationToken);
    }

    /// <summary>Quadrados soltos na parte de baixo da folha: cada um é uma região.</summary>
    private static MasterEnviadoSintetico ComRegioes(int quantas)
        => MasterEnviadoSintetico.Criar(
            tela =>
            {
                using var preto = new SKPaint { Color = SKColors.Black };
                for (var i = 0; i < quantas; i++)
                {
                    tela.DrawRect(120 + (i % 20 * 110), 2500 + (i / 20 * 90), 40, 30 + (i % 3 * 5), preto);
                }
            },
            conteudo: false);

    private static void ExigirSemProblemasDeLugar(MasterEnviadoSintetico master, ConteudoRecuperado conteudo)
    {
        var documento = master.Convertido with { Elementos = [.. master.Convertido.Elementos, .. conteudo.Elementos] };
        var imagens = new ImagensDoDesenho(conteudo.Recortes.ToDictionary(r => r.ImagemId, r => r.Imagem));
        var desenhista = new DesenhistaDeMaster();
        var template = DesenhosDeTeste.Template();
        var problemas = ValidadorDeDesenho.Validar(
            documento, template, template.PerfilEfetivo(), desenhista.MedirTextos(documento, imagens: imagens),
            imagens.PorId.ToDictionary(p => p.Key, p => new DimensoesDeImagem(p.Value.Largura, p.Value.Altura)), 255);

        var novos = conteudo.Elementos.Select(e => e.Id).ToHashSet();
        Assert.DoesNotContain(problemas, p => p.ElementoId is { } id && novos.Contains(id));
    }

    [Fact]
    public async Task Recuperar_Regioes_DeveLimitarA150EAsImagensAsVagas()
    {
        var master = ComRegioes(200);

        var conteudo = await Recuperar(master, new OcrFalso(null));

        Assert.Equal(Vagas, conteudo.Recortes.Count);
        Assert.Equal(Vagas, conteudo.Elementos.Count);
        Assert.Equal(new ContagemRecuperada(0, Vagas, 0, 0, 180), conteudo.Contagem);
        Assert.Contains(AvisoDeImportacao.RegioesExcedentes, conteudo.Avisos);
        Assert.Contains(AvisoDeImportacao.LimiteImagens, conteudo.Avisos);
        // Ficam as maiores: as de 40 px de altura.
        Assert.All(conteudo.Elementos, e => Assert.True(((ElementoImagem)e).Altura >= 40));
        ExigirSemProblemasDeLugar(master, conteudo);
    }

    [Fact]
    public async Task Recuperar_RegioesComTexto_DeveTerNoMaximo150EDoisProcessos()
    {
        var ocr = new OcrFalso("ok");

        var conteudo = await Recuperar(ComRegioes(200), ocr);

        Assert.Equal(150, conteudo.Contagem.Textos);
        Assert.Equal(50, conteudo.Contagem.Ignorados);
        Assert.Equal(2, ocr.Simultaneos);
        Assert.Equal(150, conteudo.Elementos.Select(e => e.Id).Distinct().Count());
    }

    [Theory]
    [InlineData("Estudante\nfaltoso", 95, "Estudante faltoso")]
    [InlineData("Estudante faltoso", 50, null)]
    // Corta nos 60 caracteres do esquema, sem sobrar o espaço do ponto de corte.
    [InlineData(
        "Estudante com deficiência que não realizou a prova aplicada pela escola", 95,
        "Estudante com deficiência que não realizou a prova aplicada")]
    public async Task Recuperar_RotuloDaFlagNoMaster_DeveVirarRotuloENaoTexto(string lido, double confianca, string? rotulo)
    {
        var master = MasterEnviadoSintetico.Criar(conteudo: false);
        var flags = master.Convertido.Elementos.OfType<ElementoQuadroDeFlags>().SelectMany(q => q.Itens).ToList();

        var conteudo = await Recuperar(master, new OcrFalso(lido, confianca));

        Assert.Empty(conteudo.Elementos);
        Assert.Equal(rotulo is null ? 0 : flags.Count, conteudo.Rotulos.Count);
        Assert.All(conteudo.Rotulos.Values, r => Assert.Equal(rotulo, r));
    }

    [Fact]
    public async Task Recuperar_RotulosLidos_DevemContarNoTetoDeCaracteresDoDocumento()
    {
        var master = MasterEnviadoSintetico.Criar();
        var rotulo = new string('a', 60);
        var itens = master.Convertido.Elementos.OfType<ElementoQuadroDeFlags>().Sum(q => q.Itens.Count);
        // Sobram 100 caracteres depois dos rótulos lidos; com os rótulos padrão, mais curtos, pareceria sobrar mais.
        var cheio = new ElementoCaixaDeTexto(
            "cheio", 1700, 2900, 600, 400, 3,
            new string('x', EsquemaDoDesenho.CaracteresMaximo - (itens * rotulo.Length) - 100), 6);
        var convertido = master.Convertido with { Elementos = [.. master.Convertido.Elementos, cheio] };
        var recuperador = new RecuperadorDeConteudo(
            new OcrFalso(rotulo), new DesenhistaDeMaster(), PrazosDaImportacao.Padrao,
            NullLogger<RecuperadorDeConteudo>.Instance);

        var conteudo = await recuperador.RecuperarAsync(
            master.Png, convertido, master.Geometria, Vagas, TestContext.Current.CancellationToken);

        var total = conteudo.Rotulos.Values.Sum(r => r.Length) + cheio.Texto.Length
            + conteudo.Elementos.OfType<ElementoTexto>().Sum(t => t.Texto.Length);
        Assert.Equal(itens, conteudo.Rotulos.Count);
        Assert.InRange(total, 1, EsquemaDoDesenho.CaracteresMaximo);
    }

    /// <summary>Visto em masters reais: sobre a linha cinza o tesseract não lia o recorte colorido.</summary>
    [Fact]
    public async Task Recuperar_RotuloEmLinhaCinzaComOTesseract_DeveSerLido()
    {
        var quadro = MasterEnviadoSintetico.Criar(conteudo: false).Convertido.Elementos
            .OfType<ElementoQuadroDeFlags>().Single();
        var master = MasterEnviadoSintetico.Criar(
            tela =>
            {
                using var cinza = new SKPaint { Color = new SKColor(179, 179, 179) };
                using var branco = new SKPaint { Color = SKColors.White };
                tela.DrawRect(quadro.X + 30, quadro.Y - 40, 900, 80, branco);
                tela.DrawRect(quadro.X + 60, quadro.Y - 28, 850, 56, cinza);
                MasterEnviadoSintetico.Escrever(
                    tela, new TextoImpresso("Estudante transferido", "Liberation Sans", 10, quadro.X + 80, quadro.Y + 14));
            },
            conteudo: false);

        var conteudo = await Recuperar(master, new ReconhecedorTesseract(new OpcoesDoOcr()));

        Assert.Equal("Estudante transferido", conteudo.Rotulos[quadro.Itens[0].Nome]);
    }

    [Fact]
    public async Task Recuperar_OcrLento_DeveDevolverAsRegioesComoImagem()
    {
        var master = ComRegioes(10);

        var conteudo = await Recuperar(
            master, new OcrFalso("ok", espera: TimeSpan.FromSeconds(30)), prazoDoOcr: TimeSpan.FromMilliseconds(200));

        Assert.Equal(new ContagemRecuperada(0, 10, 0, 0, 0), conteudo.Contagem);
        Assert.Equal([AvisoDeImportacao.OcrIncompleto], conteudo.Avisos);
    }

    [Fact]
    public async Task Recuperar_SemOcr_DeveDevolverAsRegioesComoImagem()
    {
        var master = MasterEnviadoSintetico.Criar();

        var conteudo = await Recuperar(master, new OcrAusente());

        Assert.Equal(new ContagemRecuperada(0, 12, 3, 2, 0), conteudo.Contagem);
        Assert.Equal([AvisoDeImportacao.OcrIndisponivel], conteudo.Avisos);
        ExigirSemProblemasDeLugar(master, conteudo);
    }

    [Fact]
    public async Task Recuperar_Cancelado_DeveLancarSemDevolverNada()
    {
        using var cancelamento = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancelamento.CancelAfter(TimeSpan.FromSeconds(2));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Recuperar(
            ComRegioes(4), new OcrFalso("ok", espera: TimeSpan.FromSeconds(30)), ct: cancelamento.Token));
    }

    [Theory]
    [InlineData("texto incerto", 79)]
    [InlineData("marque ● aqui", 99)]
    [InlineData("\u0001\u0002", 99)]
    [InlineData("A .", 99)]
    public async Task Recuperar_TextoQueNaoServe_DeveVirarImagem(string lido, double confianca)
    {
        var conteudo = await Recuperar(ComRegioes(3), new OcrFalso(lido, confianca));

        Assert.Equal(new ContagemRecuperada(0, 3, 0, 0, 0), conteudo.Contagem);
    }

    [Fact]
    public async Task Recuperar_TextoGigante_DeveTruncarNoLimiteDoEsquema()
    {
        var gigante = string.Join(' ', Enumerable.Repeat("abcdefghi", 600));
        var master = ComRegioes(14);

        var conteudo = await Recuperar(master, new OcrFalso(gigante));

        var textos = conteudo.Elementos.OfType<ElementoTexto>().ToList();
        Assert.Contains(AvisoDeImportacao.ConteudoDescartado, conteudo.Avisos);
        Assert.All(textos, t => Assert.InRange(t.Texto.Length, 1, 2000));
        Assert.True(textos.Sum(t => t.Texto.Length) <= EsquemaDoDesenho.CaracteresMaximo);
    }

    [Fact]
    public async Task Recuperar_ComOTesseract_DeveTrazerOTextoEOsComponentes()
    {
        var master = MasterEnviadoSintetico.Criar();
        var ocr = new ReconhecedorTesseract(new OpcoesDoOcr());

        var conteudo = await Recuperar(master, ocr);

        Assert.SkipWhen(
            conteudo.Avisos.Contains(AvisoDeImportacao.OcrIndisponivel), "Sem o tesseract com o idioma por nesta máquina.");
        Assert.Equal((2, 3, 2), (conteudo.Contagem.Imagens, conteudo.Contagem.Linhas, conteudo.Contagem.Retangulos));
        var esperado = Normalizar(string.Join(' ', MasterEnviadoSintetico.Textos.Select(t => t.Texto)));
        var lido = Normalizar(string.Join(' ', conteudo.Elementos.OfType<ElementoTexto>()
            .OrderBy(t => t.Y).ThenBy(t => t.X).Select(t => t.Texto)));
        var acerto = 1 - ((double)Levenshtein(esperado, lido) / esperado.Length);
        Assert.True(acerto >= 0.9, $"Acerto de {acerto:P1}: {lido}");
        ExigirSemProblemasDeLugar(master, conteudo);
    }

    [Fact]
    public async Task Recuperar_CercaDeCemRegioesComOTesseract_DeveCaberNoPrazo()
    {
        var master = MasterEnviadoSintetico.Criar(
            tela =>
            {
                for (var i = 0; i < 104; i++)
                {
                    MasterEnviadoSintetico.Escrever(tela, new TextoImpresso(
                        $"Item {i:000}", FamiliasDeFonte.Padrao, 11, 130 + (i % 8 * 285), 2550 + (i / 8 * 65)));
                }
            },
            conteudo: false);
        var relogio = Stopwatch.StartNew();

        var conteudo = await Recuperar(master, new ReconhecedorTesseract(new OpcoesDoOcr()));

        relogio.Stop();
        Assert.SkipWhen(
            conteudo.Avisos.Contains(AvisoDeImportacao.OcrIndisponivel), "Sem o tesseract com o idioma por nesta máquina.");
        TestContext.Current.TestOutputHelper?.WriteLine(
            $"Recuperação: {conteudo.Contagem} em {relogio.Elapsed.TotalSeconds:0.0} s; avisos: {conteudo.Avisos.Count}");
        Assert.InRange(conteudo.Contagem.Textos + conteudo.Contagem.Imagens, 100, 104);
        Assert.True(relogio.Elapsed < PrazosDaImportacao.Padrao.Recuperacao, $"{relogio.Elapsed}");
    }

    /// <summary>Maiúsculas, sem acentos nem pontuação, espaços colapsados (SC-003).</summary>
    private static string Normalizar(string texto)
    {
        var semAcentos = new string([.. texto.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            .Where(c => char.IsLetterOrDigit(c) || char.IsWhiteSpace(c))]);
        return string.Join(' ', semAcentos.ToUpperInvariant().Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private static int Levenshtein(string a, string b)
    {
        var anterior = Enumerable.Range(0, b.Length + 1).ToArray();
        var atual = new int[b.Length + 1];
        for (var i = 1; i <= a.Length; i++)
        {
            atual[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                atual[j] = Math.Min(
                    Math.Min(atual[j - 1] + 1, anterior[j] + 1), anterior[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            }

            (anterior, atual) = (atual, anterior);
        }

        return anterior[b.Length];
    }
}
