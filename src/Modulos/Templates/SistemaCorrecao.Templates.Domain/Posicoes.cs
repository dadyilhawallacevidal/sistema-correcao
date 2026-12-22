using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Templates.Domain;

/// <summary>Onde um campo é impresso no cartão. Guardadas só as que o cliente informou.</summary>
public sealed class PosicaoTemplate : EntidadeDeTenant
{
    private PosicaoTemplate()
    {
    }

    public PosicaoTemplate(long templateId, Posicao posicao)
    {
        TemplateId = templateId;
        Campo = posicao.Campo;
        Definir(posicao);
    }

    public long TemplateId { get; private set; }

    public CampoDoCartao Campo { get; private set; }

    public int X { get; private set; }

    public int Y { get; private set; }

    public int Largura { get; private set; }

    public int Altura { get; private set; }

    /// <summary>6 a 24 pt; o QR não tem.</summary>
    public int? TamanhoFonte { get; private set; }

    public Posicao Valor => new(Campo, new Area(X, Y, Largura, Altura), TamanhoFonte);

    public void Definir(Posicao posicao)
    {
        (X, Y, Largura, Altura) = (posicao.Area.X, posicao.Area.Y, posicao.Area.Largura, posicao.Area.Altura);
        TamanhoFonte = posicao.TamanhoFonte;
    }
}

public sealed record Posicao(CampoDoCartao Campo, Area Area, int? TamanhoFonte);

/// <summary>Página e geometria contra as quais as posições são conferidas.</summary>
/// <param name="Pagina">Página inteira do master normalizado.</param>
/// <param name="Qr">Região do QR do layout de referência; nulo sem layout.</param>
/// <param name="Bolhas">Bolhas do layout de referência.</param>
public sealed record GeometriaDaPagina(Area Pagina, Area? Qr, IReadOnlyList<Circulo> Bolhas);

public static class RegrasPosicao
{
    public const int FonteMinima = 6;
    public const int FonteMaxima = 24;
    public const int FonteDoTexto = 11;

    public static Area QrPadrao { get; } = new(100, 100, 540, 540);

    /// <summary>As cinco posições do contrato (1.2); o QR acompanha a região do layout.</summary>
    public static IReadOnlyList<Posicao> Padroes(Area? qrDoLayout) =>
    [
        new(CampoDoCartao.Qr, qrDoLayout ?? QrPadrao, null),
        new(CampoDoCartao.Nome, new Area(700, 180, 1600, 70), FonteDoTexto),
        new(CampoDoCartao.Matricula, new Area(700, 270, 700, 60), FonteDoTexto),
        new(CampoDoCartao.Turma, new Area(700, 350, 900, 60), FonteDoTexto),
        new(CampoDoCartao.Unidade, new Area(700, 430, 1600, 60), FonteDoTexto),
    ];

    /// <summary>As cinco, com as informadas no lugar dos padrões.</summary>
    public static IReadOnlyList<Posicao> Completar(IEnumerable<Posicao> informadas, Area? qrDoLayout)
    {
        var porCampo = informadas.ToDictionary(p => p.Campo);
        return [.. Padroes(qrDoLayout).Select(p => porCampo.GetValueOrDefault(p.Campo, p))];
    }

    /// <summary>Erros por item (<c>posicoes[i]</c>): fora da página, sobre bolha ou QR fora da região do layout.</summary>
    public static IReadOnlyDictionary<string, string> Validar(IReadOnlyList<Posicao> posicoes, GeometriaDaPagina geometria)
        => Erros(posicoes, geometria).ToDictionary(e => $"posicoes[{e.Indice}]", e => e.Mensagem);

    /// <summary>
    /// As cinco, com as omitidas no padrão: as informadas respondem por item (<c>posicoes[i]</c>) e as padrão,
    /// pelo campo (<c>posicoes.Nome</c>).
    /// </summary>
    public static IReadOnlyDictionary<string, string> ValidarConjunto(
        IReadOnlyList<Posicao> informadas, GeometriaDaPagina geometria)
    {
        var campos = informadas.Select(p => p.Campo).ToHashSet();
        List<Posicao> todas = [.. informadas, .. Padroes(geometria.Qr).Where(p => !campos.Contains(p.Campo))];
        return Erros(todas, geometria).ToDictionary(
            e => e.Indice < informadas.Count ? $"posicoes[{e.Indice}]" : $"posicoes.{todas[e.Indice].Campo}",
            e => e.Indice < informadas.Count ? e.Mensagem : $"Posição padrão: {e.Mensagem}");
    }

    private static IEnumerable<(int Indice, string Mensagem)> Erros(
        IReadOnlyList<Posicao> posicoes, GeometriaDaPagina geometria)
    {
        HashSet<CampoDoCartao> vistos = [];
        for (var i = 0; i < posicoes.Count; i++)
        {
            var posicao = posicoes[i];
            var area = posicao.Area;
            string? erro = null;
            if (!vistos.Add(posicao.Campo))
            {
                erro = "Campo repetido.";
            }
            else if (area.Largura < 1 || area.Altura < 1 || !area.Dentro(geometria.Pagina))
            {
                erro = "Fora da página.";
            }
            else if (posicao.Campo == CampoDoCartao.Qr && geometria.Qr is { } regiao && !area.Dentro(regiao))
            {
                erro = "O QR deve ficar dentro da região do QR do layout.";
            }
            else if (geometria.Bolhas.Any(area.Toca))
            {
                erro = "Sobre uma bolha do layout.";
            }
            else if (posicao.Campo != CampoDoCartao.Qr && posicao.TamanhoFonte is < FonteMinima or > FonteMaxima)
            {
                erro = $"Fonte de {FonteMinima} a {FonteMaxima} pt.";
            }

            if (erro is not null)
            {
                yield return (i, erro);
            }
        }
    }
}
