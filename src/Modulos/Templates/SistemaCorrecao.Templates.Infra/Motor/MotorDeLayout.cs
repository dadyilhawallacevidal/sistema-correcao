using System.Globalization;
using OmrEngine.Contracts;
using OmrEngine.Layouts;
using OmrEngine.Remark;
using OpenCvSharp;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Infra.Motor;

/// <summary>Adaptador do motor OMR para o cadastro de templates. Sem estado.</summary>
public sealed class MotorDeLayout : IMotorDeLayout
{
    private const int LarguraDaPrevia = 1240;
    private const string Letras = "ABCDEFGHIJ";

    public LayoutGerado Extrair(byte[] master, PedidoDeExtracao pedido)
    {
        var opcoes = OpcoesAgrupamento.ParaVersao(Versao(pedido.VersaoTxt)) with
        {
            Alternativas = Letras[..pedido.QtdAlternativas],
        };
        if (pedido.MinimoAlternativas > 0)
        {
            opcoes = opcoes with { MinimoAlternativas = pedido.MinimoAlternativas };
        }

        // A versão do txt dá só os nomes: as quantidades cadastradas mandam (flags e código de deficiência).
        var perfil = PerfilDeVersao.PerfilEfetivo(pedido.VersaoTxt, pedido.QtdFlags, pedido.QtdCodigoDeficiencia);
        if (pedido.QtdFlags is not null)
        {
            opcoes = opcoes with { NomesFlags = perfil.Flags };
        }

        if (pedido.QtdCodigoDeficiencia is not null)
        {
            opcoes = opcoes with { LetrasCodigoDeficiencia = perfil.LetrasCodigo };
        }

        opcoes = opcoes with { MinimoAlternativas = Math.Min(opcoes.MinimoAlternativas, pedido.QtdAlternativas) };
        if (pedido.MinimoLinhasPorColuna > 0)
        {
            opcoes = opcoes with { MinimoLinhasPorColuna = pedido.MinimoLinhasPorColuna };
        }

        var qr = new RegiaoLayout(pedido.Qr.X, pedido.Qr.Y, pedido.Qr.Largura, pedido.Qr.Altura);
        try
        {
            using var imagem = new MemoryStream(master, writable: false);
            var resultado = new ExtratorLayout().Extrair(imagem, opcoes, pedido.Id, pedido.VersaoTxt, qr);
            return resultado.Layout.ReferenciaPng is { } referencia
                ? Gerado(resultado.Layout, referencia, resultado.NaoAgrupados.Count)
                : throw new FalhaPermanenteException("O motor não gerou a referência de alinhamento.");
        }
        catch (Exception erro) when (erro is InvalidOperationException or InvalidDataException or ArgumentException or OpenCVException)
        {
            throw new FalhaPermanenteException(erro.Message);
        }
    }

    public byte[] Previa(byte[] imagem, string layoutJson)
        => new DesenhadorLayout().Desenhar(
            imagem, TemplateLayoutJson.Desserializar(layoutJson), new OpcoesDesenhoLayout { LarguraSaida = LarguraDaPrevia });

    public IReadOnlyList<Circulo> Bolhas(string layoutJson)
    {
        var layout = TemplateLayoutJson.Desserializar(layoutJson);
        return
        [
            .. layout.Questoes.SelectMany(q => q.Alternativas)
                .Concat(layout.Flags.Values)
                .Concat(layout.CodigoDeficiencia)
                .Select(b => new Circulo(b.X, b.Y, b.Raio)),
        ];
    }

    public ImagemDeMaster NormalizarMaster(byte[] png)
    {
        try
        {
            using var original = Cv2.ImDecode(png, ImreadModes.Unchanged);
            if (original.Empty())
            {
                throw new InvalidDataException("O PNG não pôde ser decodificado.");
            }

            using var imagem = SemTransparencia(original);
            var altura = (int)Math.Round((double)RegrasTemplate.LarguraNormalizada * imagem.Height / imagem.Width);
            if (imagem.Width != RegrasTemplate.LarguraNormalizada)
            {
                var interpolacao = imagem.Width > RegrasTemplate.LarguraNormalizada
                    ? InterpolationFlags.Area
                    : InterpolationFlags.Cubic;
                Cv2.Resize(imagem, imagem, new Size(RegrasTemplate.LarguraNormalizada, altura), 0, 0, interpolacao);
            }

            Cv2.ImEncode(".png", imagem, out var normalizado);
            return new ImagemDeMaster(normalizado, imagem.Width, imagem.Height);
        }
        catch (OpenCVException erro)
        {
            throw new InvalidDataException("O PNG não pôde ser decodificado.", erro);
        }
    }

    public IReadOnlyList<LayoutEmbutido> Embutidos(string conjunto)
    {
        if (conjunto.Contains('/'))
        {
            return [];
        }

        var repositorio = EmbeddedLayoutRepository.Padrao;
        var prefixo = conjunto + "/";
        return
        [
            .. repositorio.ListarChaves()
                .Where(chave => chave.StartsWith(prefixo, StringComparison.Ordinal))
                .Select(repositorio.Carregar)
                .Select(l => new LayoutEmbutido(
                    int.Parse(l.Id.AsSpan(l.Id.LastIndexOf('/') + 1), CultureInfo.InvariantCulture),
                    l.Versao,
                    Gerado(l, l.ReferenciaPng!, 0)))
                .OrderBy(l => l.CodigoQr),
        ];
    }

    private static LayoutGerado Gerado(TemplateLayout layout, byte[] referencia, int circulosIgnorados)
        => new(
            new ResumoLayout(
                layout.LarguraMaster,
                layout.AlturaMaster,
                layout.Questoes.Count,
                layout.Questoes.Count == 0 ? 0 : layout.Questoes.Max(q => q.Alternativas.Count),
                layout.Flags.Count,
                layout.CodigoDeficiencia.Count,
                circulosIgnorados,
                new Area(
                    (int)Math.Round(layout.Qr.X),
                    (int)Math.Round(layout.Qr.Y),
                    (int)Math.Round(layout.Qr.Largura),
                    (int)Math.Round(layout.Qr.Altura))),
            TemplateLayoutJson.Serializar(layout),
            referencia);

    /// <summary>Compõe o canal alfa sobre branco e reduz para 8 bits.</summary>
    private static Mat SemTransparencia(Mat original)
    {
        var oitoBits = new Mat();
        original.ConvertTo(
            oitoBits,
            MatType.CV_8UC(original.Channels()),
            original.Depth() == MatType.CV_16U ? 1.0 / 257 : 1);
        if (oitoBits.Channels() is 1 or 3)
        {
            return oitoBits;
        }

        var canais = Cv2.Split(oitoBits);
        oitoBits.Dispose();
        try
        {
            using var alfa = new Mat();
            canais[^1].ConvertTo(alfa, MatType.CV_32F, 1.0 / 255);
            foreach (var canal in canais[..^1])
            {
                // saída = (cor - 255) * alfa + 255
                using var diferenca = new Mat();
                canal.ConvertTo(diferenca, MatType.CV_32F, 1, -255);
                Cv2.Multiply(diferenca, alfa, diferenca);
                diferenca.ConvertTo(canal, MatType.CV_8U, 1, 255);
            }

            var opaca = new Mat();
            Cv2.Merge(canais[..^1], opaca);
            return opaca;
        }
        finally
        {
            foreach (var canal in canais)
            {
                canal.Dispose();
            }
        }
    }

    private static RemarkVersao Versao(string versaoTxt) => versaoTxt switch
    {
        "1.0" => RemarkVersao.V1_0,
        "1.1" => RemarkVersao.V1_1,
        "1.3" => RemarkVersao.V1_3,
        "1.4" => RemarkVersao.V1_4,
        "discursivo-1.0" => RemarkVersao.Discursivo1_0,
        "questionario-1.0" => RemarkVersao.Questionario1_0,
        _ => RemarkVersao.V1_2,
    };
}
