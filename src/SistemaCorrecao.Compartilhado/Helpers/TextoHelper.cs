using System.Security.Cryptography;
using System.Text;

namespace SistemaCorrecao.Compartilhado.Helpers;

public static class TextoHelper
{
    /// <summary>Trim; string vazia vira nulo.</summary>
    public static string? Opcional(string? valor)
    {
        var texto = valor?.Trim();
        return string.IsNullOrEmpty(texto) ? null : texto;
    }

    public static string? OpcionalMinusculo(string? valor) => Opcional(valor)?.ToLowerInvariant();

    public static string Sha256Hex(string texto) => Sha256Hex(Encoding.UTF8.GetBytes(texto));

    public static string Sha256Hex(ReadOnlySpan<byte> dados) => Convert.ToHexStringLower(SHA256.HashData(dados));
}
