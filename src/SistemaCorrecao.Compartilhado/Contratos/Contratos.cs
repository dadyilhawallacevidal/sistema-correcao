using System.Text.Json;
using System.Text.Json.Serialization;

namespace SistemaCorrecao.Compartilhado.Contratos;

public sealed record Referencia(Guid Id, string Nome);

public sealed record MarcaResumo(Guid Id, string Nome, string? LogoUrl);

public sealed record TemaResponse(string? CorPrimaria, string? CorSecundaria);

public static class UrlLogo
{
    public static string? Empresa(Guid id, string? hash) => Montar("empresas", id, hash);

    public static string? Cliente(Guid id, string? hash) => Montar("clientes", id, hash);

    private static string? Montar(string recurso, Guid id, string? hash)
        => hash is null ? null : $"/api/v1/{recurso}/{id}/logo?v={hash[..8]}";
}

/// <summary>A API faz trim de todo texto recebido; este conversor preserva o valor (senhas).</summary>
public sealed class ConversorSemTrim : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => reader.GetString();

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}
