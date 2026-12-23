using System.Buffers.Binary;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using OmrEngine.Contracts;
using OmrEngine.Layouts;
using OpenCvSharp;
using SistemaCorrecao.Avaliacoes.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>Só responde se o template está em uso, que é o que Templates pergunta.</summary>
internal sealed class AvaliacoesFalsas : IConsultaAvaliacoes
{
    public bool TemplateEmUso { get; set; }

    public Task<bool> TemplateEmUsoAsync(long templateId, CancellationToken ct) => Task.FromResult(TemplateEmUso);

    public Task<SimuladoRef?> SimuladoAsync(Guid publicId, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyList<SimuladoRef>> SimuladosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => throw new NotSupportedException();

    public Task<SimuladoRef?> SimuladoPorCodigoAsync(int codigo, CancellationToken ct) => throw new NotSupportedException();

    public Task<ProvaRef?> ProvaAsync(long simuladoId, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyList<ParticipanteRef>> ParticipantesAsync(long simuladoId, CancellationToken ct)
        => throw new NotSupportedException();
}

public abstract class TesteDeTemplates(ApiFixture api) : TesteDeApi(api)
{
    /// <summary>Referência embutida usada como master nos testes: 32 questões de A a D.</summary>
    protected const string ChaveEmbutida = "semed-manaus/32";

    private static readonly Lazy<byte[]> MasterDoCartao32 = new(() => GerarMaster(ChaveEmbutida));

    private protected AvaliacoesFalsas Avaliacoes { get; } = new();

    protected static CancellationToken Ct => TestContext.Current.CancellationToken;

    protected static byte[] Master => MasterDoCartao32.Value;

    protected static TemplateLayout Embutido => EmbeddedLayoutRepository.Padrao.Carregar(ChaveEmbutida);

    /// <summary>API com o módulo Avaliações trocado por um falso e uma fila de jobs própria.</summary>
    protected WebApplicationFactory<Program> Fabrica()
        => Api.FabricaCom(s => s.AddSingleton<IConsultaAvaliacoes>(Avaliacoes), comJobs: true);

    protected static object Cadastro(
        int codigoQr = 32, string nome = "Cartão 32", int questoes = 32, int alternativas = 4, string tipo = "Prova")
        => new { tipo, codigoQr, nome, qtdQuestoes = questoes, qtdAlternativas = alternativas };

    protected static async Task<string> CriarAsync(HttpClient http, int codigoQr = 32, string nome = "Cartão 32")
        => (await http.Enviar("POST", "/templates", Cadastro(codigoQr, nome)).Json(201)).Texto("id");

    protected static MultipartFormDataContent Png(byte[] conteudo) => HttpDeTeste.Arquivo(conteudo, "image/png");

    /// <summary>Envia o master, extrai o layout e espera o job; devolve o id do template.</summary>
    protected static async Task<string> CriarComLayoutAsync(HttpClient http, int codigoQr = 32)
    {
        var id = await CriarAsync(http, codigoQr, $"Cartão {codigoQr}");
        await http.Enviar("PUT", $"/templates/{id}/master", Png(Master)).Json(200);
        await ExtrairAsync(http, id, "Primeira extração", "Concluido");
        return id;
    }

    protected static async Task<JsonElement> ExtrairAsync(HttpClient http, string id, string motivo, string estadoEsperado)
    {
        var aceita = await http.Enviar("POST", $"/templates/{id}/layouts", new { motivo }).Json(202);
        var job = await AteTerminarAsync(http, aceita.Texto("jobId"));
        Assert.True(job.Texto("estado") == estadoEsperado, job.GetRawText());
        return job;
    }

    protected static async Task<JsonElement> AteTerminarAsync(HttpClient http, string jobId)
    {
        var limite = DateTime.UtcNow.AddSeconds(90);
        while (true)
        {
            var job = await http.Enviar("GET", $"/jobs/{jobId}").Json(200);
            if (job.Texto("estado") is "Concluido" or "Falhou")
            {
                return job;
            }

            Assert.True(DateTime.UtcNow < limite, $"Job não terminou: {job.GetRawText()}");
            await Task.Delay(100, Ct);
        }
    }

    /// <summary>O master com um bloco preto numa área livre abaixo das questões, para reconhecer sobre o que a prévia sai.</summary>
    protected static byte[] MasterMarcado(int x = 900, int y = 2850)
    {
        using var imagem = Cv2.ImDecode(Master, ImreadModes.Grayscale);
        Cv2.Rectangle(imagem, new Rect(x, y, 300, 200), Scalar.Black, thickness: -1);
        Cv2.ImEncode(".png", imagem, out var png);
        return png;
    }

    /// <summary>A prévia (metade da escala do master) tem o bloco de <see cref="MasterMarcado"/>.</summary>
    protected static async Task<bool> TemMarcaAsync(HttpClient http, string rota, int x = 900, int y = 2850)
    {
        using var resposta = await http.Enviar("GET", rota);
        Assert.Equal(200, (int)resposta.StatusCode);
        using var imagem = Cv2.ImDecode(await resposta.Content.ReadAsByteArrayAsync(Ct), ImreadModes.Grayscale);
        return imagem.At<byte>((y + 100) / 2, (x + 150) / 2) < 64;
    }

    /// <summary>Baixa um PNG e devolve largura e altura do cabeçalho.</summary>
    protected static async Task<(int Largura, int Altura)> PngAsync(HttpClient http, string rota)
    {
        using var resposta = await http.Enviar("GET", rota);
        Assert.Equal(200, (int)resposta.StatusCode);
        Assert.Equal("image/png", resposta.Content.Headers.ContentType!.MediaType);
        var bytes = await resposta.Content.ReadAsByteArrayAsync(Ct);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], bytes[..4]);
        using var imagem = Cv2.ImDecode(bytes, ImreadModes.Unchanged);
        Assert.False(imagem.Empty());
        Assert.Equal(imagem.Width, BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)));
        return (imagem.Width, imagem.Height);
    }

    /// <summary>A referência embutida ampliada e binarizada faz o papel do formulário em branco.</summary>
    private static byte[] GerarMaster(string chave)
    {
        var layout = EmbeddedLayoutRepository.Padrao.Carregar(chave);
        using var referencia = Cv2.ImDecode(layout.ReferenciaPng!, ImreadModes.Grayscale);
        using var master = new Mat();
        Cv2.Resize(
            referencia, master, new Size(layout.LarguraMaster, layout.AlturaMaster), 0, 0, InterpolationFlags.Cubic);
        Cv2.Threshold(master, master, 200, 255, ThresholdTypes.Binary);
        Cv2.ImEncode(".png", master, out var png);
        return png;
    }
}
