using System.Diagnostics;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OmrEngine.Contracts;
using OmrEngine.Layouts;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;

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

    public static async Task<Cenario> CriarAsync(
        ApiFixture api, Mundo mundo, Action<IServiceCollection>? trocar = null)
    {
        PortasFalsas portas;
        await using (var escopo = await api.Fabrica.EscopoDoClienteAsync(mundo.A1.Admin, mundo.A1))
        {
            var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
            var unidades = await db
                .Set<UnidadeEscolar>()
                .AsNoTracking()
                .Select(u => new { u.Id, u.PublicId })
                .ToListAsync(Ct);
            var primeira = unidades.Single(u => u.PublicId == Guid.Parse(mundo.A1.Unidade1));
            var segunda = unidades.Single(u => u.PublicId == Guid.Parse(mundo.A1.Unidade2));
            var tenant = await db.Clientes.Where(c => c.PublicId == Guid.Parse(mundo.A1.Id)).Select(c => c.Id).SingleAsync(Ct);
            var linhas = await SemearAsync(db, tenant, primeira.Id, segunda.Id);
            portas = PortasFalsas.Criar(primeira.Id, primeira.PublicId, segunda.Id, segunda.PublicId, linhas);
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
                trocar?.Invoke(s);
            },
            comJobs: true);

        return new Cenario(fabrica, portas, mundo);
    }

    private static async Task<LinhasReais> SemearAsync(AppDbContext db, long tenant, long unidade1, long unidade2)
    {
        async Task<long> Salvar(Entidade linha)
        {
            db.Add(linha);
            await db.SaveChangesAsync(Ct);
            return linha.Id;
        }

        var turmaB = await Salvar(new Turma(tenant, 12, unidade1, 2027, "5º ano", "B", Turno.Matutino));
        var turmaC = await Salvar(new Turma(tenant, 13, unidade2, 2027, "5º ano", "C", Turno.Matutino));
        long[] alunos =
        [
            await Salvar(new Aluno(tenant, Ana, "Ana Exemplo", null, turmaB, SituacaoAluno.Ativo)),
            await Salvar(new Aluno(tenant, Bruno, "Bruno Exemplo", null, turmaC, SituacaoAluno.Ativo)),
            await Salvar(new Aluno(tenant, Carla, "Carla Exemplo", null, turmaB, SituacaoAluno.Ativo)),
        ];
        long[] simulados =
        [
            await Salvar(new Simulado(tenant, 7, "Diagnóstica", 2027, new DateOnly(2027, 3, 9), new DateOnly(2027, 3, 13))),
            await Salvar(new Simulado(tenant, 8, "Encerrado", 2027, new DateOnly(2027, 3, 9), new DateOnly(2027, 3, 13))),
        ];
        long[] templates =
        [
            await Salvar(new Template(TipoTemplate.Prova, 32, "32 questões", 32, 4, "1")),
            await Salvar(new Template(TipoTemplate.Prova, 33, "Outro", 20, 4, "1")),
        ];
        var layout = await Salvar(VersaoLayout.Extracao(templates[0], 1, "teste", new Area(0, 0, 10, 10)));

        return new LinhasReais(simulados, templates, [turmaB, turmaC], alunos, layout);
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
