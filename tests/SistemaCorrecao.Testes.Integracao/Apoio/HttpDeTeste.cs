using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;

namespace SistemaCorrecao.Testes.Integracao.Apoio;

public static class HttpDeTeste
{
    public static Task<HttpResponseMessage> Enviar(this HttpClient http, string metodo, string rota, object? corpo = null)
    {
        var requisicao = new HttpRequestMessage(new HttpMethod(metodo), "/api/v1" + rota)
        {
            Content = corpo switch
            {
                null => null,
                HttpContent conteudo => conteudo,
                _ => JsonContent.Create(corpo),
            },
        };

        return http.SendAsync(requisicao, TestContext.Current.CancellationToken);
    }

    /// <summary>Multipart com a parte <c>arquivo</c>, como no contrato.</summary>
    public static MultipartFormDataContent Arquivo(byte[] conteudo, string tipo, string parte = "arquivo")
    {
        var arquivo = new ByteArrayContent(conteudo);
        arquivo.Headers.ContentType = new MediaTypeHeaderValue(tipo);
        return new MultipartFormDataContent { { arquivo, parte, "logo" } };
    }

    /// <summary>Confere o status (mostrando o corpo quando falha) e devolve o JSON.</summary>
    public static async Task<JsonElement> Json(this Task<HttpResponseMessage> chamada, int esperado)
    {
        using var resposta = await chamada;
        var corpo = await resposta.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(
            (int)resposta.StatusCode == esperado,
            $"{resposta.RequestMessage!.Method} {resposta.RequestMessage.RequestUri!.PathAndQuery}: "
            + $"esperado {esperado}, veio {(int)resposta.StatusCode}. {corpo}");

        if (resposta.Content.Headers.ContentType?.MediaType?.EndsWith("json", StringComparison.Ordinal) != true)
        {
            return default;
        }

        using var documento = JsonDocument.Parse(corpo);
        return documento.RootElement.Clone();
    }

    /// <summary>Texto de uma propriedade, com ponto para descer: <c>usuario.id</c>.</summary>
    public static string Texto(this JsonElement elemento, string caminho)
        => elemento.Em(caminho).GetString()!;

    public static JsonElement Em(this JsonElement elemento, string caminho)
        => caminho.Split('.').Aggregate(elemento, (atual, parte) => atual.GetProperty(parte));

    public static IEnumerable<string> Ids(this JsonElement pagina)
        => pagina.GetProperty("itens").EnumerateArray().Select(i => i.Texto("id"));

    public static JsonElement ClaimsDe(string jwt)
    {
        var parte = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        var bytes = Convert.FromBase64String(parte.PadRight(parte.Length + (4 - parte.Length % 4) % 4, '='));
        using var documento = JsonDocument.Parse(Encoding.UTF8.GetString(bytes));
        return documento.RootElement.Clone();
    }
}
