using System.Collections.Concurrent;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Infra.Dados;

namespace SistemaCorrecao.Testes.Integracao.Jobs;

public sealed class RotasJobs : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas =>
        ["GET jobs", "GET jobs/{id}", "POST jobs/{id}/reprocessar", "POST jobs/painel"];
}

public sealed record ParametrosDeTeste(string Modo);

/// <summary>O que o teste controla e observa do handler.</summary>
public sealed class Observador
{
    public bool Consertado { get; set; }

    public (long? Tenant, long? Unidade, Guid Usuario) Contexto { get; set; }

    public ConcurrentBag<Guid> Falhas { get; } = [];
}

public sealed class JobDeTeste(IFilaJobs fila, IContextoAtual atual, Observador observador) : IJobComFalha<ParametrosDeTeste>
{
    public Task AoFalharAsync(ParametrosDeTeste parametros, IContextoJob contexto, CancellationToken ct)
    {
        observador.Falhas.Add(contexto.JobId);
        return Task.CompletedTask;
    }

    public async Task ExecutarAsync(ParametrosDeTeste parametros, IContextoJob contexto, CancellationToken ct)
    {
        observador.Contexto = (atual.TenantId, atual.UnidadeId, atual.Usuario.PublicId);
        switch (parametros.Modo)
        {
            case "instavel" when contexto.Tentativa < 3:
            case "quebrado" when !observador.Consertado:
                throw new InvalidOperationException("detalhe interno que não pode aparecer");
            case "permanente":
                throw new FalhaPermanenteException("Arquivo sem linhas.");
            case "pai":
                await contexto.DefinirTotalAsync(3, ct);
                contexto.AguardarFilhos();
                foreach (var modo in new[] { "permanente", "ok", "ok" })
                {
                    await fila.EnfileirarAsync(
                        new NovoJob<ParametrosDeTeste>(TipoJob.LerCartao, "Pagina", Guid.NewGuid(), new(modo))
                        {
                            PaiId = contexto.JobId,
                        },
                        ct);
                }

                break;
            default:
                await contexto.DefinirTotalAsync(3, ct);
                // Só o "ok" termina com item falho.
                await contexto.AvancarAsync(3, parametros.Modo == "ok" ? 1 : 0, ct);
                break;
        }
    }
}

public sealed class JobsTestes(ApiFixture api) : TesteDeApi(api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>API com servidor de jobs numa fila própria e o handler de teste.</summary>
    private WebApplicationFactory<Program> ComServidor()
        => Api.FabricaCom(
            s =>
            {
                s.AddSingleton<Observador>();
                s.AdicionarJob<ParametrosDeTeste, JobDeTeste>(TipoJob.GerarCartoes);
                s.AdicionarJob<ParametrosDeTeste, JobDeTeste>(TipoJob.LerCartao);
            },
            comJobs: true);

    private static async Task<(Guid Job, long Tenant)> EnfileirarAsync(
        WebApplicationFactory<Program> fabrica,
        Conta conta,
        ClienteDeTeste cliente,
        string modo,
        bool restrito = false,
        Guid? referencia = null,
        bool reaproveitar = false)
    {
        await using var escopo = await fabrica.EscopoDoClienteAsync(conta, cliente, restrito ? cliente.Unidade1 : null);
        var id = await escopo.ServiceProvider.GetRequiredService<IFilaJobs>().EnfileirarAsync(
            new NovoJob<ParametrosDeTeste>(TipoJob.GerarCartoes, "Simulado", referencia ?? Guid.NewGuid(), new(modo))
            {
                ReaproveitarNaFila = reaproveitar,
            },
            Ct);
        return (id, escopo.ServiceProvider.GetRequiredService<IContextoAtual>().TenantId!.Value);
    }

    private static async Task<JsonElement> AteTerminarAsync(HttpClient http, Guid id)
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var job = await http.Enviar("GET", $"/jobs/{id}").Json(200);
            if (job.Texto("estado") is "Concluido" or "Falhou")
            {
                return job;
            }

            Assert.True(DateTime.UtcNow < limite, $"Job não terminou: {job.GetRawText()}");
            await Task.Delay(100, Ct);
        }
    }

    [Fact]
    public async Task Job_roda_no_contexto_de_quem_enfileirou_e_aparece_com_progresso()
    {
        await using var fabrica = ComServidor();
        var http = fabrica.Como(M.A1.Admin.Http);

        var (id, tenant) = await EnfileirarAsync(fabrica, M.Restrito, M.A1, "ok", restrito: true);
        var job = await AteTerminarAsync(http, id);

        Assert.Equal("Concluido", job.Texto("estado"));
        Assert.Equal("GerarCartoes", job.Texto("tipo"));
        Assert.Equal("Simulado", job.Texto("referencia.tipo"));
        Assert.Equal(3, job.Em("total").GetInt32());
        Assert.Equal(3, job.Em("processados").GetInt32());
        Assert.Equal(1, job.Em("falhas").GetInt32());
        Assert.Equal(1, job.Em("tentativas").GetInt32());
        Assert.Equal(JsonValueKind.Null, job.Em("erro").ValueKind);
        Assert.EndsWith("Z", job.Texto("concluidoEm"), StringComparison.Ordinal);

        var observado = fabrica.Services.GetRequiredService<Observador>().Contexto;
        Assert.Equal(tenant, observado.Tenant);
        Assert.NotNull(observado.Unidade);
        Assert.Equal(Guid.Parse(M.Restrito.Id), observado.Usuario);
    }

    [Fact]
    public async Task Falha_transitoria_repete_ate_tres_vezes_e_permanente_nao_repete()
    {
        await using var fabrica = ComServidor();
        var http = fabrica.Como(M.A1.Admin.Http);

        var (instavel, _) = await EnfileirarAsync(fabrica, M.A1.Admin, M.A1, "instavel");
        var (permanente, _) = await EnfileirarAsync(fabrica, M.A1.Admin, M.A1, "permanente");

        var recuperado = await AteTerminarAsync(http, instavel);
        Assert.Equal("Concluido", recuperado.Texto("estado"));
        Assert.Equal(3, recuperado.Em("tentativas").GetInt32());

        var recusado = await AteTerminarAsync(http, permanente);
        Assert.Equal("Falhou", recusado.Texto("estado"));
        Assert.Equal(1, recusado.Em("tentativas").GetInt32());
        Assert.Equal("Arquivo sem linhas.", recusado.Texto("erro"));
        // Só quem terminou em Falhou é avisado.
        Assert.Equal([permanente], fabrica.Services.GetRequiredService<Observador>().Falhas);
    }

    [Fact]
    public async Task Job_que_falhou_pode_ser_reprocessado_e_o_concluido_sem_falhas_nao()
    {
        await using var fabrica = ComServidor();
        var http = fabrica.Como(M.A1.Admin.Http);
        var (id, _) = await EnfileirarAsync(fabrica, M.A1.Admin, M.A1, "quebrado");

        var falhou = await AteTerminarAsync(http, id);
        Assert.Equal("Falhou", falhou.Texto("estado"));
        Assert.Equal(3, falhou.Em("tentativas").GetInt32());
        Assert.DoesNotContain("detalhe interno", falhou.GetRawText(), StringComparison.Ordinal);

        await fabrica.Como(M.A1.Leitor.Http).Enviar("POST", $"/jobs/{id}/reprocessar").Json(403);

        fabrica.Services.GetRequiredService<Observador>().Consertado = true;
        using (var resposta = await http.Enviar("POST", $"/jobs/{id}/reprocessar"))
        {
            Assert.Equal(202, (int)resposta.StatusCode);
            Assert.Equal($"/api/v1/jobs/{id}", resposta.Headers.Location!.OriginalString);
        }

        var refeito = await AteTerminarAsync(http, id);
        Assert.Equal("Concluido", refeito.Texto("estado"));
        Assert.Equal(1, refeito.Em("tentativas").GetInt32());

        var semNada = await http.Enviar("POST", $"/jobs/{id}/reprocessar").Json(409);
        Assert.Equal("estado-invalido", semNada.Texto("codigo"));
    }

    /// <summary>Servidor de jobs que recusa enquanto está fora do ar.</summary>
    private sealed class ClienteInstavel : IBackgroundJobClient
    {
        public bool ForaDoAr { get; set; } = true;

        public string Create(Job job, IState state)
            => ForaDoAr ? throw new InvalidOperationException("fila fora do ar") : Guid.NewGuid().ToString("N");

        public bool ChangeState(string jobId, IState state, string expectedState) => true;
    }

    [Fact]
    public async Task Falha_ao_entregar_nao_deixa_job_orfao_que_o_reaproveitamento_devolveria()
    {
        var cliente = new ClienteInstavel();
        await using var fabrica = Api.FabricaCom(s => s.AddSingleton<IBackgroundJobClient>(cliente));
        var referencia = Guid.NewGuid();
        Task<(Guid Job, long Tenant)> Pedir()
            => EnfileirarAsync(fabrica, M.A1.Admin, M.A1, "ok", referencia: referencia, reaproveitar: true);

        await Assert.ThrowsAsync<InvalidOperationException>(Pedir);
        var vazia = await fabrica.Como(M.A1.Admin.Http).Enviar("GET", $"/jobs?referenciaId={referencia}").Json(200);
        Assert.Equal(0, vazia.Em("total").GetInt32());

        cliente.ForaDoAr = false;
        var (id, _) = await Pedir();
        var (repetido, _) = await Pedir();
        Assert.Equal(id, repetido);

        // Reprocessar com o servidor fora do ar devolve o job a Falhou, e dá para tentar de novo.
        await using var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var gravado = await db.Set<SistemaCorrecao.Jobs.Domain.Job>().SingleAsync(j => j.PublicId == id, Ct);
        gravado.Falhar("Falhou na execução.", DateTime.UtcNow);
        await db.SaveChangesAsync(Ct);

        cliente.ForaDoAr = true;
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => escopo.ServiceProvider.GetRequiredService<IFilaJobs>().ReprocessarAsync(id, Ct));
        var devolvido = await fabrica.Como(M.A1.Admin.Http).Enviar("GET", $"/jobs/{id}").Json(200);
        Assert.Equal(("Falhou", "Não foi possível enfileirar."), (devolvido.Texto("estado"), devolvido.Texto("erro")));
    }

    [Fact]
    public async Task Pai_conclui_quando_o_ultimo_filho_termina_e_conta_as_falhas()
    {
        await using var fabrica = ComServidor();
        var http = fabrica.Como(M.A1.Admin.Http);
        var referencia = Guid.NewGuid();

        var (id, _) = await EnfileirarAsync(fabrica, M.A1.Admin, M.A1, "pai", referencia: referencia);
        var pai = await AteTerminarAsync(http, id);

        Assert.Equal("Concluido", pai.Texto("estado"));
        Assert.Equal(3, pai.Em("total").GetInt32());
        Assert.Equal(3, pai.Em("processados").GetInt32());
        Assert.Equal(1, pai.Em("falhas").GetInt32());

        var lista = await http.Enviar("GET", $"/jobs?referenciaId={referencia}").Json(200);
        Assert.Equal([id.ToString()], lista.Ids());
    }

    [Fact]
    public async Task Job_de_outro_cliente_nao_existe_e_o_restrito_so_ve_os_proprios()
    {
        // Sem servidor: os jobs ficam na fila, o que basta para listar.
        var referencia = Guid.NewGuid();
        var (doAdmin, _) = await EnfileirarAsync(Api.Fabrica, M.A1.Admin, M.A1, "ok", referencia: referencia);
        var (doRestrito, _) = await EnfileirarAsync(Api.Fabrica, M.Restrito, M.A1, "ok", restrito: true);

        await M.B.Admin.Http.Enviar("GET", $"/jobs/{doAdmin}").Json(404);
        await M.B.Admin.Http.Enviar("POST", $"/jobs/{doAdmin}/reprocessar").Json(404);
        var deB = await M.B.Admin.Http.Enviar("GET", $"/jobs?referenciaId={referencia}").Json(200);
        Assert.Equal(0, deB.Em("total").GetInt32());

        var restrito = await M.EmClienteAsync(M.Restrito.Email, M.Restrito.Senha, M.A1.Dominio, M.A1.Id);
        var dele = await restrito.Enviar("GET", "/jobs").Json(200);
        Assert.Equal([doRestrito.ToString()], dele.Ids());
        await restrito.Enviar("GET", $"/jobs/{doAdmin}").Json(404);

        await M.A1.Leitor.Http.Enviar("GET", "/jobs").Json(403);
        var semCliente = await M.Geral.Enviar("GET", "/jobs").Json(403);
        Assert.Equal("cliente-ativo-obrigatorio", semCliente.Texto("codigo"));
    }

    [Fact]
    public async Task Enfileirar_de_novo_reaproveita_o_job_que_ainda_esta_na_fila()
    {
        var referencia = Guid.NewGuid();

        var (primeiro, _) = await EnfileirarAsync(
            Api.CriarFabrica(new() { ["Jobs:Fila"] = "sem-consumidor" }), M.A1.Admin, M.A1, "ok", referencia: referencia, reaproveitar: true);
        var (segundo, _) = await EnfileirarAsync(
            Api.CriarFabrica(new() { ["Jobs:Fila"] = "sem-consumidor" }), M.A1.Admin, M.A1, "ok", referencia: referencia, reaproveitar: true);

        Assert.Equal(primeiro, segundo);
    }

    [Fact]
    public async Task Painel_do_Hangfire_e_so_do_AdminGeral()
    {
        var anonimo = Api.Anonimo();
        using (var semToken = await anonimo.GetAsync("/hangfire", Ct))
        {
            Assert.Equal(401, (int)semToken.StatusCode);
        }

        using (var gestor = await M.A1.Admin.Http.GetAsync("/hangfire", Ct))
        {
            Assert.Equal(403, (int)gestor.StatusCode);
        }

        using (var comCabecalho = await M.Geral.GetAsync("/hangfire", Ct))
        {
            Assert.Equal(200, (int)comCabecalho.StatusCode);
        }

        // Como o navegador: troca o token pelo cookie e abre o painel sem cabeçalho.
        await M.A1.Admin.Http.Enviar("POST", "/jobs/painel").Json(403);
        var navegador = Api.Anonimo();
        using var abrir = new HttpRequestMessage(HttpMethod.Post, "/api/v1/jobs/painel");
        abrir.Headers.Authorization = M.Geral.DefaultRequestHeaders.Authorization;
        using (var aberto = await navegador.SendAsync(abrir, Ct))
        {
            Assert.Equal(204, (int)aberto.StatusCode);
            var cookie = Assert.Single(aberto.Headers.GetValues("Set-Cookie"));
            Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
            Assert.Contains("path=/hangfire", cookie, StringComparison.OrdinalIgnoreCase);
        }

        using var comCookie = await navegador.GetAsync("/hangfire", Ct);
        Assert.Equal(200, (int)comCookie.StatusCode);
    }
}
