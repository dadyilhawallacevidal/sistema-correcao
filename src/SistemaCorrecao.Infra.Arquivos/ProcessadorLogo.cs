using System.Buffers.Binary;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Resultados;

namespace SistemaCorrecao.Infra.Arquivos;

/// <summary>Valida PNG, JPEG e SVG pelo conteúdo (contrato, seção 6).</summary>
public sealed class ProcessadorLogo : IProcessadorLogo
{
    public const int TamanhoMaximo = 1_048_576;
    public const int DimensaoMaxima = 2000;

    public const string Png = "image/png";
    public const string Jpeg = "image/jpeg";
    public const string Svg = "image/svg+xml";

    private static ReadOnlySpan<byte> AssinaturaPng => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    public Resultado<LogoProcessada> Processar(ReadOnlyMemory<byte> conteudo, string? tipoDeclarado)
    {
        try
        {
            return Resultado<LogoProcessada>.Ok(Validar(conteudo, tipoDeclarado));
        }
        catch (ErroAplicacaoException erro)
        {
            return Resultado<LogoProcessada>.Erro(erro);
        }
    }

    private static LogoProcessada Validar(ReadOnlyMemory<byte> conteudo, string? tipoDeclarado)
    {
        if (conteudo.Length > TamanhoMaximo)
        {
            throw Erro.ArquivoGrande();
        }

        var bytes = conteudo.Span;
        var tipo = Detectar(bytes);
        ConferirDeclarado(tipo, tipoDeclarado);

        var final = tipo switch
        {
            Png => ValidarPng(bytes),
            Jpeg => ValidarJpeg(bytes),
            _ => SanitizadorSvg.Sanitizar(bytes.ToArray()),
        };

        return new LogoProcessada(tipo, final, TextoHelper.Sha256Hex(final));
    }

    private static string Detectar(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(AssinaturaPng))
        {
            return Png;
        }

        if (bytes.Length > 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return Jpeg;
        }

        return SanitizadorSvg.PareceSvg(bytes.ToArray()) ? Svg : throw Erro.TipoNaoSuportado();
    }

    /// <summary>Só recusa quando a parte declara um dos tipos aceitos e o conteúdo é outro.</summary>
    private static void ConferirDeclarado(string detectado, string? declarado)
    {
        var tipo = declarado?.Split(';')[0].Trim().ToLowerInvariant() switch
        {
            "image/png" => Png,
            "image/jpeg" or "image/jpg" => Jpeg,
            "image/svg+xml" => Svg,
            _ => null,
        };

        if (tipo is not null && tipo != detectado)
        {
            throw Erro.TipoNaoSuportado();
        }
    }

    private static byte[] ValidarPng(ReadOnlySpan<byte> bytes)
    {
        var posicao = AssinaturaPng.Length;
        var temCabecalho = false;
        var temDados = false;

        while (posicao + 12 <= bytes.Length)
        {
            var tamanho = BinaryPrimitives.ReadUInt32BigEndian(bytes[posicao..]);
            if (tamanho > bytes.Length - posicao - 12)
            {
                break;
            }

            var corpo = bytes.Slice(posicao + 4, 4 + (int)tamanho);
            var crc = BinaryPrimitives.ReadUInt32BigEndian(bytes[(posicao + 8 + (int)tamanho)..]);
            if (crc != Crc32(corpo))
            {
                break;
            }

            var tipo = corpo[..4];
            if (!temCabecalho)
            {
                if (!tipo.SequenceEqual("IHDR"u8) || tamanho != 13)
                {
                    break;
                }

                ValidarDimensoes(
                    BinaryPrimitives.ReadUInt32BigEndian(corpo[4..]),
                    BinaryPrimitives.ReadUInt32BigEndian(corpo[8..]));
                temCabecalho = true;
            }
            else if (tipo.SequenceEqual("IDAT"u8))
            {
                temDados = true;
            }
            else if (tipo.SequenceEqual("IEND"u8) && temDados)
            {
                // Bytes depois do IEND não fazem parte da imagem: ficam de fora.
                return bytes[..(posicao + 12)].ToArray();
            }

            posicao += 12 + (int)tamanho;
        }

        throw Corrompida();
    }

    private static byte[] ValidarJpeg(ReadOnlySpan<byte> bytes)
    {
        var posicao = 2;
        var temDimensoes = false;

        while (posicao + 4 <= bytes.Length && bytes[posicao] == 0xFF)
        {
            var marcador = bytes[posicao + 1];
            if (marcador == 0xFF)
            {
                posicao++;
                continue;
            }

            var tamanho = BinaryPrimitives.ReadUInt16BigEndian(bytes[(posicao + 2)..]);
            if (tamanho < 2 || posicao + 2 + tamanho > bytes.Length)
            {
                break;
            }

            var inicioDeQuadro = marcador is >= 0xC0 and <= 0xCF && marcador is not (0xC4 or 0xC8 or 0xCC);
            if (inicioDeQuadro && tamanho >= 7)
            {
                ValidarDimensoes(
                    BinaryPrimitives.ReadUInt16BigEndian(bytes[(posicao + 7)..]),
                    BinaryPrimitives.ReadUInt16BigEndian(bytes[(posicao + 5)..]));
                temDimensoes = true;
            }

            if (marcador == 0xDA)
            {
                var fim = bytes[(posicao + 2 + tamanho)..].IndexOf((ReadOnlySpan<byte>)[0xFF, 0xD9]);
                return temDimensoes && fim >= 0
                    ? bytes[..(posicao + 2 + tamanho + fim + 2)].ToArray()
                    : throw Corrompida();
            }

            posicao += 2 + tamanho;
        }

        throw Corrompida();
    }

    private static void ValidarDimensoes(uint largura, uint altura)
    {
        if (largura == 0 || altura == 0)
        {
            throw Corrompida();
        }

        if (largura > DimensaoMaxima || altura > DimensaoMaxima)
        {
            throw Erro.Validacao("arquivo", $"A imagem deve ter no máximo {DimensaoMaxima} x {DimensaoMaxima} pixels.");
        }
    }

    private static ErroAplicacaoException Corrompida() => Erro.Validacao("arquivo", "A imagem está corrompida.");

    private static uint Crc32(ReadOnlySpan<byte> dados)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in dados)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}
