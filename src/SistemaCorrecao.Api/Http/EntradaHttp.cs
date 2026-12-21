using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Api.Http;

/// <summary>Trim em todo texto recebido; vazio vira nulo (contrato 1.2).</summary>
public sealed class ConversorTrim : JsonConverter<string>
{
    public override string? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var texto = reader.GetString()?.Trim();
        return string.IsNullOrEmpty(texto) ? null : texto;
    }

    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);

    public override string ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => reader.GetString()!;

    public override void WriteAsPropertyName(Utf8JsonWriter writer, string value, JsonSerializerOptions options)
        => writer.WritePropertyName(value);
}

/// <summary>Aplica o FluentValidation de cada argumento e responde 400 com os campos em camelCase.</summary>
public sealed class FiltroDeValidacao : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        foreach (var argumento in context.ActionArguments.Values)
        {
            if (argumento is null)
            {
                continue;
            }

            var tipo = typeof(IValidator<>).MakeGenericType(argumento.GetType());
            if (context.HttpContext.RequestServices.GetService(tipo) is not IValidator validador)
            {
                continue;
            }

            var resultado = await validador.ValidateAsync(
                new ValidationContext<object>(argumento), context.HttpContext.RequestAborted);
            if (!resultado.IsValid)
            {
                throw Erro.Validacao(resultado.Errors
                    .GroupBy(e => CamelCase(e.PropertyName))
                    .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).Distinct().ToArray()));
            }
        }

        await next();
    }

    public static string CamelCase(string caminho)
        => string.Join('.', caminho.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));

    /// <summary>Falhas de binding (JSON malformado, GUID ou número inválido).</summary>
    public static IActionResult RequisicaoInvalida(ActionContext context)
        => new ResultadoDeErro(Erro.RequisicaoInvalida(
            "Confira os campos: " + string.Join(", ", context.ModelState
                .Where(m => m.Value?.ValidationState == ModelValidationState.Invalid)
                .Select(m => CamelCase(m.Key.TrimStart('$', '.')))
                .Where(c => c.Length > 0)
                .DefaultIfEmpty("corpo")
                .Distinct())));

    private sealed class ResultadoDeErro(ErroAplicacaoException erro) : IActionResult
    {
        public Task ExecuteResultAsync(ActionContext context) => ProblemaHttp.EscreverAsync(context.HttpContext, erro);
    }
}

/// <summary>Impede o MVC de ler o multipart inteiro antes da action.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class SemBindingDeFormularioAttribute : Attribute, IResourceFilter
{
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        context.ValueProviderFactories.RemoveType<FormValueProviderFactory>();
        context.ValueProviderFactories.RemoveType<FormFileValueProviderFactory>();
        context.ValueProviderFactories.RemoveType<JQueryFormValueProviderFactory>();
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}

public sealed record ArquivoRecebido(byte[] Conteudo, string? TipoDeclarado);

public static class LeitorDeUpload
{
    private const int TamanhoMaximo = 1_048_576;
    private const int FolgaDoMultipart = 16 * 1024;
    private const string Parte = "arquivo";

    /// <summary>Lê só a parte <c>arquivo</c>, parando assim que o limite de 1 MB é ultrapassado.</summary>
    public static async Task<ArquivoRecebido> LerAsync(HttpRequest request, CancellationToken ct)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var tipo)
            || !tipo.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase)
            || HeaderUtilities.RemoveQuotes(tipo.Boundary).Value is not { Length: > 0 and <= 100 } fronteira)
        {
            throw Erro.TipoNaoSuportado();
        }

        if (request.ContentLength > TamanhoMaximo + FolgaDoMultipart)
        {
            throw Erro.ArquivoGrande();
        }

        try
        {
            var leitor = new MultipartReader(fronteira, request.Body);
            while (await leitor.ReadNextSectionAsync(ct) is { } secao)
            {
                if (ContentDispositionHeaderValue.TryParse(secao.ContentDisposition, out var disposicao)
                    && HeaderUtilities.RemoveQuotes(disposicao.Name).Value == Parte)
                {
                    return new ArquivoRecebido(await LerLimitadoAsync(secao.Body, ct), secao.ContentType);
                }
            }
        }
        catch (Exception erro) when (erro is InvalidDataException or IOException and not BadHttpRequestException)
        {
            throw Erro.RequisicaoInvalida("O envio do arquivo está mal formado.");
        }

        throw Erro.Validacao(Parte, "Envie o arquivo na parte \"arquivo\".");
    }

    private static async Task<byte[]> LerLimitadoAsync(Stream origem, CancellationToken ct)
    {
        using var destino = new MemoryStream();
        var bloco = new byte[81920];
        int lidos;
        while ((lidos = await origem.ReadAsync(bloco, ct)) > 0)
        {
            if (destino.Length + lidos > TamanhoMaximo)
            {
                throw Erro.ArquivoGrande();
            }

            destino.Write(bloco, 0, lidos);
        }

        return destino.ToArray();
    }
}
