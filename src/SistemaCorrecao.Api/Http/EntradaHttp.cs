using System.Text.Json;
using System.Text.Json.Serialization;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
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
