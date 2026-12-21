using System.Buffers.Binary;
using System.IO.Compression;

namespace SistemaCorrecao.Testes.Unidade.Apoio;

/// <summary>Imagens mínimas e válidas geradas em memória.</summary>
public static class Imagens
{
    public static byte[] Png(int largura, int altura)
    {
        var cabecalho = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(cabecalho, largura);
        BinaryPrimitives.WriteInt32BigEndian(cabecalho.AsSpan(4), altura);
        cabecalho[8] = 8; // bits por canal
        cabecalho[9] = 0; // tons de cinza

        using var dados = new MemoryStream();
        using (var zlib = new ZLibStream(dados, CompressionLevel.Fastest, leaveOpen: true))
        {
            zlib.Write(new byte[(largura + 1) * altura]);
        }

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        Bloco(png, "IHDR", cabecalho);
        Bloco(png, "IDAT", dados.ToArray());
        Bloco(png, "IEND", []);
        return png.ToArray();
    }

    /// <summary>Estrutura JPEG (SOI, SOF0, SOS, EOI): suficiente para a validação de formato e dimensões.</summary>
    public static byte[] Jpeg(int largura, int altura) =>
    [
        0xFF, 0xD8,
        0xFF, 0xC0, 0x00, 0x0B, 0x08, (byte)(altura >> 8), (byte)altura, (byte)(largura >> 8), (byte)largura, 0x01, 0x01, 0x11, 0x00,
        0xFF, 0xDA, 0x00, 0x08, 0x01, 0x01, 0x00, 0x00, 0x3F, 0x00,
        0x12, 0x34,
        0xFF, 0xD9,
    ];

    private static void Bloco(Stream destino, string tipo, byte[] dados)
    {
        var numero = new byte[4];
        BinaryPrimitives.WriteInt32BigEndian(numero, dados.Length);
        destino.Write(numero);

        var corpo = new byte[4 + dados.Length];
        for (var i = 0; i < 4; i++)
        {
            corpo[i] = (byte)tipo[i];
        }

        dados.CopyTo(corpo, 4);
        destino.Write(corpo);

        BinaryPrimitives.WriteUInt32BigEndian(numero, Crc(corpo));
        destino.Write(numero);
    }

    private static uint Crc(ReadOnlySpan<byte> dados)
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
