using System.Text.Json;
using Microsoft.Extensions.Logging;
using SistemaCorrecao.Comum.Fontes;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;
using SkiaSharp;

namespace SistemaCorrecao.Templates.Infra.Desenho.Recuperacao;

/// <summary>
/// Recupera o conteúdo de um master enviado (research R9): segmenta, reconhece o texto (2 processos por vez) e devolve
/// só o que não sai da página nem chega perto de bolha ou do QR. O texto reconhecido não vai para log (FR-031).
/// </summary>
public sealed partial class RecuperadorDeConteudo(
    IReconhecedorDeTexto reconhecedor,
    IDesenhistaDeMaster desenhista,
    PrazosDaImportacao prazos,
    ILogger<RecuperadorDeConteudo> logger) : IRecuperadorDeConteudo
{
    private const int RegioesMaximo = 150;
    private const int ProcessosDeOcr = 2;
    private const double ConfiancaMinima = 80;

    /// <summary>Um recorte mais alto que isto é figura, não um bloco de texto que valha reconhecer.</summary>
    private const int AlturaMaximaDoTexto = 400;

    private const int CaracteresPorTexto = 2000;

    /// <summary>O limite do esquema para o rótulo de flag.</summary>
    private const int CaracteresPorRotulo = 60;
    private const float PontosPorPt = 300f / 72f;

    /// <summary>A altura das maiúsculas com descendentes, em relação ao corpo da fonte.</summary>
    private const double AlturaDaTinta = 0.93;

    /// <summary>A mesma margem interna do desenhista.</summary>
    private const int MargemDoTexto = 24;

    public async Task<ConteudoRecuperado> RecuperarAsync(
        byte[] master, DocumentoDesenho documentoConvertido, GeometriaGerada geometria, int vagasDeImagem,
        CancellationToken ct)
    {
        try
        {
            return await ComporAsync(master, documentoConvertido, geometria, vagasDeImagem, ct);
        }
        catch (Exception erro) when (erro is not OperationCanceledException)
        {
            // Só o tipo: a mensagem pode carregar o que foi lido do cartão.
            RegistrarFalha(logger, erro.GetType().Name);
            throw;
        }
    }

    [LoggerMessage(LogLevel.Warning, "Falha ao recuperar o conteúdo de um master: {Tipo}")]
    private static partial void RegistrarFalha(ILogger logger, string tipo);

    private async Task<ConteudoRecuperado> ComporAsync(
        byte[] master, DocumentoDesenho documento, GeometriaGerada geometria, int vagasDeImagem, CancellationToken ct)
    {
        using var segmentos = SegmentadorDeMaster.Segmentar(master, documento, geometria, ct);
        var filtro = Filtro.De(documento, geometria);
        HashSet<AvisoDeImportacao> avisos = [];
        var ignorados = 0;

        List<Candidato> candidatos = [];
        foreach (var r in segmentos.Retangulos)
        {
            var area = r.Area;
            var faixas = CaixasDeTinta.Contorno(area, r.Espessura);
            if (area.Largura >= 8 && area.Altura >= 8 && faixas.All(filtro.Livre))
            {
                candidatos.Add(new Candidato(TipoDeCandidato.Retangulo, area, r.Espessura));
            }
            else
            {
                ignorados++;
            }
        }

        foreach (var l in segmentos.Linhas)
        {
            var horizontal = l.Orientacao == OrientacaoDaLinha.Horizontal;
            if ((horizontal ? l.Area.Largura : l.Area.Altura) >= 8 && filtro.Livre(Caixa.Da(l.Area)))
            {
                candidatos.Add(new Candidato(
                    TipoDeCandidato.Linha, l.Area, horizontal ? l.Area.Altura : l.Area.Largura, l.Orientacao));
            }
            else
            {
                ignorados++;
            }
        }

        foreach (var regiao in segmentos.Regioes)
        {
            var caixa = segmentos.CaixaDoRecorte(regiao);
            if (filtro.Livre(Caixa.Da(caixa)))
            {
                candidatos.Add(new Candidato(TipoDeCandidato.Regiao, regiao));
            }
            else
            {
                ignorados++;
            }
        }

        // Ficam os maiores, dentro do teto de regiões e do de componentes do documento.
        var teto = Math.Min(RegioesMaximo, EsquemaDoDesenho.ElementosMaximo - documento.Elementos.Count);
        var escolhidos = candidatos.OrderByDescending(c => (long)c.Area.Largura * c.Area.Altura).Take(teto).ToList();
        if (escolhidos.Count < candidatos.Count)
        {
            ignorados += candidatos.Count - escolhidos.Count;
            avisos.Add(AvisoDeImportacao.RegioesExcedentes);
        }

        // Os rótulos primeiro: são poucos e não podem ficar para depois do prazo.
        var rotuladas = segmentos.Rotulos.ToDictionary(
            r => new Candidato(TipoDeCandidato.Rotulo, r.Value), r => r.Key);
        var lidos = await ReconhecerAsync(
            segmentos, [.. rotuladas.Keys, .. escolhidos.Where(c => c.Tipo == TipoDeCandidato.Regiao && !segmentos.Blocos.Contains(c.Area))],
            avisos, ct);

        // Os rótulos entram antes: contam no teto de caracteres e na conferência do que for recuperado.
        var rotulos = Rotulos(rotuladas, lidos);
        documento = ImagensDoDocumentoHelper.Estilizar(
            ImagensDoDocumentoHelper.Rotular(documento, rotulos), segmentos.Estilos);
        var textos = Textos(documento, escolhidos, lidos, filtro, avisos);
        List<ElementoDoDesenho> elementos = [];
        var retangulos = 0;
        foreach (var c in escolhidos.Where(c => c.Tipo == TipoDeCandidato.Retangulo))
        {
            elementos.Add(new ElementoRetangulo(
                $"rec-r{++retangulos}", c.Area.X, c.Area.Y, c.Area.Largura, c.Area.Altura, c.Espessura));
        }

        var linhas = 0;
        foreach (var c in escolhidos.Where(c => c.Tipo == TipoDeCandidato.Linha))
        {
            var comprimento = c.Orientacao == OrientacaoDaLinha.Horizontal ? c.Area.Largura : c.Area.Altura;
            elementos.Add(new ElementoLinha(
                $"rec-l{++linhas}", c.Area.X, c.Area.Y, comprimento, c.Orientacao, c.Espessura));
        }

        List<RecorteRecuperado> recortes = [];
        long pixels = 0;
        // Na ordem dos escolhidos, do maior para o menor.
        foreach (var candidato in escolhidos.Where(c => c.Tipo == TipoDeCandidato.Regiao && !textos.ContainsKey(c)))
        {
            ct.ThrowIfCancellationRequested();
            var caixa = segmentos.CaixaDoRecorte(candidato.Area);
            if (recortes.Count >= vagasDeImagem)
            {
                ignorados++;
                avisos.Add(AvisoDeImportacao.LimiteImagens);
                continue;
            }

            var imagem = segmentos.Recortar(caixa);
            if (pixels + ((long)imagem.Largura * imagem.Altura) > ValidadorDeDesenho.PixelsDasImagensMaximo)
            {
                ignorados++;
                avisos.Add(AvisoDeImportacao.LimiteImagens);
                continue;
            }

            pixels += (long)imagem.Largura * imagem.Altura;
            var id = Guid.NewGuid();
            recortes.Add(new RecorteRecuperado(id, imagem));
            elementos.Add(new ElementoImagem(
                $"rec-i{recortes.Count}", caixa.X, caixa.Y, caixa.Largura, caixa.Altura, id));
        }

        // Os textos por último: ficam por cima das imagens.
        elementos.AddRange(textos.Values.OrderBy(t => t.Y).ThenBy(t => t.X)
            .Select((t, i) => t with { Id = $"rec-t{i + 1}" }));

        var aceitos = Conferir(documento, elementos, avisos);
        ignorados += elementos.Count - aceitos.Count;
        var usadas = aceitos.OfType<ElementoImagem>().Select(i => i.ImagemId).ToHashSet();
        return new ConteudoRecuperado(
            aceitos,
            [.. recortes.Where(r => usadas.Contains(r.ImagemId))],
            new ContagemRecuperada(
                aceitos.OfType<ElementoTexto>().Count(),
                usadas.Count,
                aceitos.OfType<ElementoLinha>().Count(),
                aceitos.OfType<ElementoRetangulo>().Count(),
                ignorados),
            [.. avisos])
        {
            Rotulos = rotulos,
            Estilos = segmentos.Estilos,
        };
    }

    private static Dictionary<string, string> Rotulos(
        IReadOnlyDictionary<Candidato, string> faixas, IReadOnlyDictionary<Candidato, TextoReconhecido> lidos)
    {
        Dictionary<string, string> rotulos = [];
        foreach (var (faixa, nome) in faixas)
        {
            if (!lidos.TryGetValue(faixa, out var lido) || lido.ConfiancaMedia < ConfiancaMinima)
            {
                continue;
            }

            var rotulo = Truncar(Limpar(lido.Texto).Replace('\n', ' '), CaracteresPorRotulo);
            if (rotulo.Count(char.IsLetterOrDigit) >= 2 && !ValidadorDeDesenho.TemCaractereCircular(rotulo))
            {
                rotulos[nome] = rotulo;
            }
        }

        return rotulos;
    }

    private async Task<Dictionary<Candidato, TextoReconhecido>> ReconhecerAsync(
        MasterSegmentado segmentos, IReadOnlyList<Candidato> regioes, HashSet<AvisoDeImportacao> avisos,
        CancellationToken ct)
    {
        using var prazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
        prazo.CancelAfter(prazos.Ocr);
        using var vagas = new SemaphoreSlim(ProcessosDeOcr);
        var indisponivel = false;
        var incompleto = false;

        async Task<(Candidato Candidato, TextoReconhecido? Lido)> LerAsync(Candidato candidato)
        {
            try
            {
                await vagas.WaitAsync(prazo.Token);
                try
                {
                    if (Volatile.Read(ref indisponivel))
                    {
                        return (candidato, null);
                    }

                    var caixa = segmentos.CaixaDoRecorte(candidato.Area);
                    var recorte = candidato.Tipo == TipoDeCandidato.Rotulo
                        ? segmentos.RecortarParaLeitura(caixa)
                        : segmentos.Recortar(caixa);
                    return (candidato, await reconhecedor.ReconhecerAsync(recorte.Conteudo, prazo.Token));
                }
                finally
                {
                    vagas.Release();
                }
            }
            catch (ReconhecedorIndisponivelException)
            {
                Volatile.Write(ref indisponivel, true);
            }
            catch (TimeoutException)
            {
                Volatile.Write(ref incompleto, true);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                Volatile.Write(ref incompleto, true);
            }

            return (candidato, null);
        }

        var lidos = await Task.WhenAll(regioes.Where(r => r.Area.Altura <= AlturaMaximaDoTexto).Select(LerAsync));
        ct.ThrowIfCancellationRequested();
        if (indisponivel)
        {
            avisos.Add(AvisoDeImportacao.OcrIndisponivel);
        }
        else if (incompleto)
        {
            avisos.Add(AvisoDeImportacao.OcrIncompleto);
        }

        return lidos.Where(l => l.Lido is not null).ToDictionary(l => l.Candidato, l => l.Lido!);
    }

    /// <summary>Os candidatos que viram <c>Texto</c>; os demais ficam para as imagens.</summary>
    private Dictionary<Candidato, ElementoTexto> Textos(
        DocumentoDesenho documento, IReadOnlyList<Candidato> escolhidos,
        IReadOnlyDictionary<Candidato, TextoReconhecido> lidos, Filtro filtro, HashSet<AvisoDeImportacao> avisos)
    {
        var caracteres = EsquemaDoDesenho.CaracteresMaximo - documento.Elementos.Sum(Caracteres);
        Dictionary<Candidato, ElementoTexto> textos = [];
        foreach (var candidato in escolhidos)
        {
            if (!lidos.TryGetValue(candidato, out var lido) || lido.ConfiancaMedia < ConfiancaMinima)
            {
                continue;
            }

            var texto = Limpar(lido.Texto);
            // Um caractere sozinho costuma ser uma figura (um triângulo lido como "A"): o recorte é mais fiel.
            if (texto.Count(char.IsLetterOrDigit) < 2 || ValidadorDeDesenho.TemCaractereCircular(texto))
            {
                continue;
            }

            var limite = Math.Min(CaracteresPorTexto, caracteres);
            if (texto.Length > limite)
            {
                avisos.Add(AvisoDeImportacao.ConteudoDescartado);
                texto = Truncar(texto, limite);
                if (texto.Length == 0)
                {
                    continue;
                }
            }

            if (Caber(candidato.Area, texto, documento.Pagina) is { } elemento)
            {
                textos[candidato] = elemento with { Id = $"rec-t{textos.Count + 1}" };
                caracteres -= texto.Length;
            }
        }

        // O que vale é a tinta medida pelo desenhista, a mesma que o validador confere.
        var glifos = desenhista.MedirTextos(documento with { Elementos = [.. textos.Values] });
        foreach (var (candidato, elemento) in textos.ToList())
        {
            if (glifos.TryGetValue(elemento.Id, out var caixas) && !caixas.All(c => filtro.Livre(Caixa.Da(c))))
            {
                textos.Remove(candidato);
            }
        }

        return textos;
    }

    /// <summary>A caixa de texto em volta da região, com a fonte estimada pela altura; nulo se não cabe na página.</summary>
    private static ElementoTexto? Caber(Area regiao, string texto, PaginaDoDesenho pagina)
    {
        var linhas = texto.Split('\n');
        var estimado = (int)Math.Round(regiao.Altura / (double)linhas.Length / PontosPorPt / AlturaDaTinta);
        using var fonte = new SKFont(FontesDejaVu.Obter(FamiliasDeFonte.Padrao, negrito: false, italico: false))
        {
            Subpixel = true,
            Hinting = SKFontHinting.None,
        };
        var tamanho = Math.Clamp(estimado, 6, 72);
        float medida;
        while (true)
        {
            fonte.Size = tamanho * PontosPorPt;
            medida = linhas.Max(l => fonte.MeasureText(l));
            if (tamanho == 6 || medida <= regiao.Largura * 1.04)
            {
                break;
            }

            tamanho--;
        }

        var largura = (int)Math.Ceiling(Math.Max(regiao.Largura, medida)) + (2 * MargemDoTexto) + 2;
        var altura = (int)Math.Ceiling(1.2 * tamanho * PontosPorPt * linhas.Length) + (2 * MargemDoTexto);
        if (largura > pagina.Largura || altura > pagina.Altura)
        {
            return null;
        }

        var x = Math.Clamp(regiao.X - MargemDoTexto, 0, pagina.Largura - largura);
        var y = Math.Clamp(regiao.Y + (regiao.Altura / 2) - (altura / 2), 0, pagina.Altura - altura);
        return new ElementoTexto("rec-t", x, y, largura, altura, texto, tamanho);
    }

    /// <summary>A conferência do esquema (FR-031): o que ele recusar sai, com aviso.</summary>
    private static List<ElementoDoDesenho> Conferir(
        DocumentoDesenho documento, List<ElementoDoDesenho> elementos, HashSet<AvisoDeImportacao> avisos)
    {
        var aceitos = elementos.ToList();
        while (aceitos.Count > 0)
        {
            var completo = documento with { Elementos = [.. documento.Elementos, .. aceitos] };
            using var json = JsonDocument.Parse(EsquemaDoDesenho.Serializar(completo));
            var erros = EsquemaDoDesenho.Ler(json.RootElement).Erros;
            if (erros.Count == 0)
            {
                break;
            }

            var recusados = erros.Keys.Select(IndiceDoElemento)
                .Where(i => i >= documento.Elementos.Count)
                .Select(i => completo.Elementos[i!.Value])
                .ToHashSet(ReferenceEqualityComparer.Instance);
            avisos.Add(AvisoDeImportacao.ConteudoDescartado);
            // Sem apontar um componente recuperado, o problema é do conjunto: sai o último.
            if (aceitos.RemoveAll(e => recusados.Contains(e)) == 0)
            {
                aceitos.RemoveAt(aceitos.Count - 1);
            }
        }

        return aceitos;
    }

    /// <summary>De <c>documento.elementos[7].texto</c>, o 7; nulo para os demais caminhos.</summary>
    private static int? IndiceDoElemento(string caminho)
    {
        const string prefixo = "documento.elementos[";
        return caminho.StartsWith(prefixo, StringComparison.Ordinal)
            && int.TryParse(caminho.AsSpan(prefixo.Length, caminho.IndexOf(']', StringComparison.Ordinal) - prefixo.Length), out var i)
            ? i
            : null;
    }

    private static int Caracteres(ElementoDoDesenho elemento) => elemento switch
    {
        ElementoTexto t => t.Texto.Length,
        ElementoCaixaDeTexto c => c.Texto.Length,
        ElementoQuadroDeFlags q => q.Itens.Sum(i => i.Rotulo.Length),
        _ => 0,
    };

    private static string Limpar(string texto)
        => new string([.. texto.ReplaceLineEndings("\n").Where(c => c == '\n' || !char.IsControl(c))]).Trim();

    /// <summary>Corta sem deixar metade de um par substituto.</summary>
    private static string Truncar(string texto, int limite)
    {
        var corte = Math.Clamp(limite, 0, texto.Length);
        if (corte > 0 && char.IsHighSurrogate(texto[corte - 1]))
        {
            corte--;
        }

        return texto[..corte].TrimEnd();
    }

    private enum TipoDeCandidato
    {
        Retangulo,
        Linha,
        Regiao,
        Rotulo,
    }

    private sealed record Candidato(
        TipoDeCandidato Tipo, Area Area, int Espessura = 0, OrientacaoDaLinha Orientacao = default);

    /// <summary>Onde a importação pode criar componente: na página, fora do QR e longe das bolhas.</summary>
    private sealed record Filtro(int Raio, IReadOnlyList<(double X, double Y)> Bolhas, Area Qr)
    {
        public static Filtro De(DocumentoDesenho documento, GeometriaGerada geometria)
            => new(
                documento.Bolha.Raio,
                [.. geometria.Circulos().Select(c => (c.X, c.Y))],
                GeometriaDoDesenho.RegiaoDoQr(documento));

        public bool Livre(Caixa tinta) => !ConversorDeLayout.Invade(tinta, Raio, Bolhas, Qr);
    }
}
