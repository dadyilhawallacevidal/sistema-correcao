using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Compartilhado.Web;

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

/// <summary>Arquivo único e pequeno (logo): a parte <c>arquivo</c>, em memória, até 1 MB.</summary>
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
