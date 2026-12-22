using System.Diagnostics;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OmrEngine.Contracts;
using OmrEngine.Layouts;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

/// <summary>A API com as portas dos outros módulos falsas e um servidor de jobs próprio, sobre o mundo do teste.</summary>
public sealed class Cenario : IAsyncDisposable
{
    public const string Ana = "2027000001";
    public const string Bruno = "2027000002";
    public const string Carla = "2027000003";

    private Cenario(WebApplicationFactory<Program> fabrica, PortasFalsas portas, Mundo mundo)
    {
        Fabrica = fabrica;
        Portas = portas;
        Operador = fabrica.Como(mundo.Multi.Http);
        Restrito = fabrica.Como(mundo.Restrito.Http);
        Leitor = fabrica.Como(mundo.A1.Leitor.Http);
        OutroCliente = fabrica.Como(mundo.B.Admin.Http);
    }

    public WebApplicationFactory<Program> Fabrica { get; }

    public PortasFalsas Portas { get; }

    /// <summary>Operador de A1.</summary>
    public HttpClient Operador { get; }

    /// <summary>Operador de A1 restrito à primeira unidade (a da Ana).</summary>
    public HttpClient Restrito { get; }

    public HttpClient Leitor { get; }

    /// <summary>AdminCliente de B.</summary>
    public HttpClient OutroCliente { get; }

    public string Simulado => Portas.Simulados[0].PublicId.ToString();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public static async Task<Cenario> CriarAsync(ApiFixture api, Mundo mundo)
    {
        PortasFalsas portas;
        await using (var escopo = await api.Fabrica.EscopoDoClienteAsync(mundo.A1.Admin, mundo.A1))
        {
            var unidades = await escopo.ServiceProvider.GetRequiredService<AppDbContext>()
                .Set<UnidadeEscolar>()
                .AsNoTracking()
                .Select(u => new { u.Id, u.PublicId })
                .ToListAsync(Ct);
            var primeira = unidades.Single(u => u.PublicId == Guid.Parse(mundo.A1.Unidade1));
            var segunda = unidades.Single(u => u.PublicId == Guid.Parse(mundo.A1.Unidade2));
            portas = PortasFalsas.Criar(primeira.Id, primeira.PublicId, segunda.Id, segunda.PublicId);
        }

        var layouts = new InMemoryLayoutRepository();
        layouts.Adicionar(CartaoSintetico.ChaveDoLayout, CartaoSintetico.Layout, CartaoSintetico.Layout.ReferenciaPng!);
        var fabrica = api.FabricaCom(
            s =>
            {
                s.AddSingleton<IConsultaTemplates>(portas);
                s.AddSingleton<IConsultaAvaliacoes>(portas);
                s.AddSingleton<IParticipacaoAvaliacoes>(portas);
                s.AddSingleton<IConsultaCadastros>(portas);
                s.AddSingleton<ICorrecao>(portas);
                s.AddSingleton<ILayoutRepository>(layouts);
            },
            comJobs: true);

        return new Cenario(fabrica, portas, mundo);
    }

    public static string Qr(string matricula, int template = 32, int simulado = 7, int turma = 12)
        => $"1;{template};1;{turma};{simulado};{matricula}";

    public static MultipartFormDataContent Envio(string? simuladoId, params (string Nome, byte[] Conteudo)[] arquivos)
    {
        var formulario = new MultipartFormDataContent();
        foreach (var (nome, conteudo) in arquivos)
        {
            var parte = new ByteArrayContent(conteudo);
            parte.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            formulario.Add(parte, "arquivos", nome);
        }

        if (simuladoId is not null)
        {
            formulario.Add(new StringContent(simuladoId), "simuladoId");
        }

        return formulario;
    }

    /// <summary>Envia um PDF com as páginas e espera a leitura de todas.</summary>
    /// <returns>O lote e os cartões, na ordem das páginas.</returns>
    public async Task<(string Lote, IReadOnlyList<string> Cartoes)> LoteLidoAsync(params Pagina[] paginas)
    {
        var enviado = await Operador
            .Enviar("POST", "/lotes", Envio(Simulado, ("turma.pdf", CartaoSintetico.Pdf(paginas))))
            .Json(202);
        await AguardarJobAsync(enviado.Texto("jobId"));

        var cartoes = await Operador.Enviar("GET", $"/cartoes?loteId={enviado.Texto("id")}&tamanho=100").Json(200);
        return (
            enviado.Texto("id"),
            [.. cartoes.GetProperty("itens").EnumerateArray()
                .OrderBy(c => c.GetProperty("pagina").GetInt32())
                .Select(c => c.Texto("id"))]);
    }

    public async Task AguardarJobAsync(string jobId, string esperado = "Concluido")
    {
        var relogio = Stopwatch.StartNew();
        while (true)
        {
            var job = await Operador.Enviar("GET", $"/jobs/{jobId}").Json(200);
            var estado = job.Texto("estado");
            if (estado is "Concluido" or "Falhou")
            {
                Assert.True(estado == esperado, $"Job {estado}: {job.GetRawText()}");
                return;
            }

            Assert.True(relogio.Elapsed < TimeSpan.FromSeconds(90), $"Job parado: {job.GetRawText()}");
            await Task.Delay(100, Ct);
        }
    }

    public Task<JsonElement> CartaoAsync(string id) => Operador.Enviar("GET", $"/cartoes/{id}").Json(200);

    public async Task<int> VersaoAsync(string id) => (await CartaoAsync(id)).GetProperty("versao").GetInt32();

    public async ValueTask DisposeAsync() => await Fabrica.DisposeAsync();
}
