using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>Desenhos sintéticos. O padrão passa em todas as regras para 20 questões ABCD sem letras de código.</summary>
internal static class Desenhos
{
    public static ElementoQr Qr() => new("qr", 100, 100, 540, 540);

    public static IReadOnlyList<ElementoDoDesenho> Campos() =>
    [
        new ElementoCampoAluno("nome", 700, 180, CampoDoCartao.Nome, 1600, 70, 11),
        new ElementoCampoAluno("matricula", 700, 270, CampoDoCartao.Matricula, 700, 60, 11),
        new ElementoCampoAluno("turma", 700, 350, CampoDoCartao.Turma, 900, 60, 11),
        new ElementoCampoAluno("unidade", 700, 430, CampoDoCartao.Unidade, 1600, 60, 11),
    ];

    public static ElementoGradeDeQuestoes Grade() => new("g1", 400, 1600, 2, 10, 1, 4, 90, 90, 800);

    public static ElementoQuadroDeFlags Flags() => new(
        "f1", 400, 900, 90,
        [
            new FlagDoQuadro("ausente", "Ausente"),
            new FlagDoQuadro("deficiente", "Deficiente"),
            new FlagDoQuadro("abandono", "Abandono"),
            new FlagDoQuadro("transferido", "Transferido"),
        ]);

    /// <summary>A estrutura de um cartão de verdade, de que o alinhamento da leitura precisa.</summary>
    public static ElementoDoDesenho[] Adornos() =>
    [
        new ElementoTexto("titulo", 700, 40, 1600, 130, "AVALIAÇÃO DIAGNÓSTICA", 14, true, AlinhamentoDoTexto.Centro),
        new ElementoLinha("linha", 200, 750, 2080, OrientacaoDaLinha.Horizontal, 5),
        new ElementoRetangulo("moldura", 200, 1480, 1800, 1100, 4),
        new ElementoTexto("instrucao", 1200, 900, 900, 110, "Preencha todo o círculo.", 10),
    ];

    /// <summary>A moldura e a linha com que o editor cria um desenho novo, nas mesmas medidas (L4).</summary>
    public static ElementoDoDesenho[] EstruturaDoDesenhoNovo() =>
    [
        new ElementoRetangulo("moldura", 118, 118, 2244, 3272, 4),
        new ElementoLinha("linha", 118, 800, 2244, OrientacaoDaLinha.Horizontal, 4),
    ];

    /// <summary>O QR do desenho novo: dentro da moldura.</summary>
    public static ElementoQr QrDoDesenhoNovo() => new("qr", 150, 150, 540, 540);

    public static DocumentoDesenho Documento(params ElementoDoDesenho[] elementos)
        => new(DocumentoDesenho.VersaoAtual, DocumentoDesenho.PaginaA4, new BolhaDoDesenho(), elementos);

    public static DocumentoDesenho Padrao(params ElementoDoDesenho[] extras)
        => Documento([Qr(), .. Campos(), Grade(), Flags(), .. extras]);

    public static JsonElement Json(DocumentoDesenho documento)
    {
        using var json = JsonDocument.Parse(EsquemaDoDesenho.Serializar(documento));
        return json.RootElement.Clone();
    }
}

public abstract class TesteDeDesenho(ApiFixture api) : TesteDeTemplates(api)
{
    /// <summary>API cujos jobs ficam na fila: serve para ver o template com a geração em andamento.</summary>
    protected WebApplicationFactory<Program> FabricaSemServidorDeJobs()
        => Api.CriarFabrica(new() { ["Jobs:Fila"] = $"parada-{Guid.NewGuid():N}" })
            .WithWebHostBuilder(b => b.ConfigureTestServices(s => s.AddSingleton<IConsultaAvaliacoes>(Avaliacoes)));

    protected static object CadastroDesenhado(int codigoQr = 40, string nome = "Desenhado") => new
    {
        tipo = "Prova", codigoQr, nome, qtdQuestoes = 20, qtdAlternativas = 4, origemMaster = "Desenho",
    };

    protected static async Task<string> CriarDesenhadoAsync(HttpClient http, int codigoQr = 40)
        => (await http.Enviar("POST", "/templates", CadastroDesenhado(codigoQr, $"Desenhado {codigoQr}")).Json(201))
            .Texto("id");

    protected static Task<JsonElement> SalvarAsync(
        HttpClient http, string id, int revisao, DocumentoDesenho documento, int esperado = 200)
        => http.Enviar("PUT", $"/templates/{id}/desenho", new { revisao, documento = Desenhos.Json(documento) })
            .Json(esperado);

    /// <summary>Pede a geração e espera o job; devolve o id dele.</summary>
    protected static async Task<string> RenderizarAsync(
        HttpClient http, string id, int revisao, string estadoEsperado = "Concluido")
    {
        var aceita = await http
            .Enviar("POST", $"/templates/{id}/desenho/renderizar", new { revisao, motivo = "Cartão desenhado" })
            .Json(202);
        var job = await AteTerminarAsync(http, aceita.Texto("jobId"));
        Assert.True(job.Texto("estado") == estadoEsperado, job.GetRawText());
        return aceita.Texto("jobId");
    }

    /// <summary>
    /// Template desenhado com o desenho padrão, com a estrutura que permite publicar, e a versão 1 em rascunho.
    /// </summary>
    protected static async Task<string> CriarRenderizadoAsync(HttpClient http, int codigoQr = 40)
    {
        var id = await CriarDesenhadoAsync(http, codigoQr);
        await SalvarAsync(http, id, 0, Desenhos.Padrao(Desenhos.Adornos()));
        await RenderizarAsync(http, id, 1);
        return id;
    }

    protected static IEnumerable<string> Codigos(JsonElement resposta, string lista = "problemas")
        => resposta.Em(lista).EnumerateArray().Select(p => p.Texto("codigo"));

    protected static async Task<string> EnviarImagemAsync(HttpClient http, string id, int lado = 80)
        => (await http.Enviar("POST", $"/templates/{id}/desenho/imagens", Png(Imagens.Png(lado, lado))).Json(201))
            .Texto("imagemId");

    /// <summary>Os detalhes da auditoria do admin da rede A.</summary>
    private protected async Task<List<string?>> AuditoriaDoAdminAsync(WebApplicationFactory<Program> fabrica)
    {
        await using var escopo = fabrica.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var usuario = await db.Usuarios.Where(u => u.PublicId == Guid.Parse(M.A1.Admin.Id)).Select(u => u.Id).SingleAsync(Ct);
        return await db.Auditoria.Where(a => a.UsuarioId == usuario).Select(a => a.Detalhe).ToListAsync(Ct);
    }
}
