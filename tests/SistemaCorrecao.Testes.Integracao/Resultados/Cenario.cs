using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Resultados;

/// <summary>
/// Um simulado fictício em A1, com quatro questões (duas de LP, duas de MA) e duas turmas: na unidade 1, Ana e
/// Bruno; na unidade 2, Carla (ausente) e Davi (sem cartão). Ana acerta tudo, Bruno três (uma rasura).
/// </summary>
public sealed class CenarioDeResultados : IAsyncDisposable
{
    public const long Simulado = 700;
    public const long Ana = 1;
    public const long Bruno = 2;
    public const long Carla = 3;
    public const long Davi = 4;

    private const long TurmaA = 11;
    private const long TurmaB = 12;

    private readonly Mundo _mundo;

    private CenarioDeResultados(Mundo mundo, WebApplicationFactory<Program> fabrica, DadosFalsos dados)
    {
        _mundo = mundo;
        Fabrica = fabrica;
        Dados = dados;
    }

    public WebApplicationFactory<Program> Fabrica { get; }

    public DadosFalsos Dados { get; }

    public Guid SimuladoId { get; } = Guid.CreateVersion7();

    public Guid AlunoId(long aluno) => Dados.Alunos.Single(a => a.Id == aluno).PublicId;

    public Guid TurmaId(string nome) => Dados.Turmas.Single(t => t.Nome == nome).PublicId;

    public Guid UnidadeId(int numero) => Guid.Parse(numero == 1 ? _mundo.A1.Unidade1 : _mundo.A1.Unidade2);

    public string Rota(string sufixo) => $"/simulados/{SimuladoId}/{sufixo}";

    public HttpClient Admin => Fabrica.Como(_mundo.A1.Admin.Http);

    public HttpClient Como(HttpClient http) => Fabrica.Como(http);

    public static async Task<CenarioDeResultados> CriarAsync(ApiFixture api, Mundo mundo)
    {
        var dados = new DadosFalsos();
        var fabrica = api.FabricaCom(
            s =>
            {
                s.AddSingleton(dados);
                s.AddScoped<IConsultaAvaliacoes, AvaliacoesFalsas>();
                s.AddScoped<IConsultaCadastros, CadastrosFalsos>();
                s.AddScoped<IConsultaLeitura, LeituraFalsa>();
                s.AddScoped<IConsultaTemplates, TemplatesFalsos>();
            },
            comJobs: true);
        var cenario = new CenarioDeResultados(mundo, fabrica, dados);
        await cenario.SemearAsync();
        return cenario;
    }

    /// <summary>Uma posição por questão: letra, <c>-</c> branco, <c>*</c> múltipla, <c>?</c> pendente.</summary>
    public void DarCartao(long aluno, string respostas, EstadoCartao estado = EstadoCartao.Lido, params string[] flags)
    {
        var cartoes = Dados.Cartoes.TryGetValue(Simulado, out var lista) ? lista : Dados.Cartoes[Simulado] = [];
        cartoes.RemoveAll(c => c.AlunoId == aluno);
        cartoes.Add(new CartaoValido(
            5000 + aluno,
            Guid.CreateVersion7(),
            aluno,
            estado,
            [.. respostas.Select((c, i) => c switch
            {
                '-' => new RespostaRef(i + 1, TipoResposta.Branco, null),
                '*' => new RespostaRef(i + 1, TipoResposta.Multipla, null),
                '?' => new RespostaRef(i + 1, TipoResposta.Pendente, null),
                _ => new RespostaRef(i + 1, TipoResposta.Letra, c),
            })],
            [.. flags.Select(f => new FlagRef(f, true)), new FlagRef("outra", false)]));
    }

    public void Gabarito(string letras, params int[] anuladas)
        => Dados.Provas[Simulado] = new ProvaRef(
            Simulado,
            34,
            letras.Length,
            4,
            1,
            [.. letras.Select((letra, i) => new QuestaoRef(
                i + 1, letra, i < 2 ? "Língua Portuguesa" : "Matemática", null, null, anuladas.Contains(i + 1)))]);

    public void Situacao(SituacaoSimulado situacao)
    {
        var atual = Dados.Simulados[0];
        Dados.Simulados[0] = atual with { Situacao = situacao };
    }

    /// <summary>Pede a correção pela porta, como Leitura e Avaliações fazem, e espera o job.</summary>
    public async Task<Guid> CorrigirAsync(long? aluno = null)
    {
        var job = await SolicitarAsync(aluno);
        await EsperarAsync(job);
        return job;
    }

    public async Task<Guid> SolicitarAsync(long? aluno = null)
    {
        await using var escopo = await Fabrica.EscopoDoClienteAsync(_mundo.A1.Admin, _mundo.A1);
        return await escopo.ServiceProvider.GetRequiredService<ICorrecao>()
            .SolicitarAsync(Simulado, aluno, TestContext.Current.CancellationToken);
    }

    public async Task<JsonElement> EsperarAsync(Guid job, string estado = "Concluido")
    {
        var limite = DateTime.UtcNow.AddSeconds(60);
        while (true)
        {
            var atual = await Admin.Enviar("GET", $"/jobs/{job}").Json(200);
            if (atual.Texto("estado") is "Concluido" or "Falhou")
            {
                Assert.Equal(estado, atual.Texto("estado"));
                return atual;
            }

            Assert.True(DateTime.UtcNow < limite, $"Job não terminou: {atual.GetRawText()}");
            await Task.Delay(100, TestContext.Current.CancellationToken);
        }
    }

    public async ValueTask DisposeAsync() => await Fabrica.DisposeAsync();

    private async Task SemearAsync()
    {
        await using var escopo = await Fabrica.EscopoDoClienteAsync(_mundo.A1.Admin, _mundo.A1);
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        var ct = TestContext.Current.CancellationToken;
        Dados.Tenant = await db.Clientes.Where(c => c.PublicId == Guid.Parse(_mundo.A1.Id)).Select(c => c.Id).SingleAsync(ct);

        async Task<long> Unidade(Guid publico)
            => await db.Set<UnidadeEscolar>().Where(u => u.PublicId == publico).Select(u => u.Id).SingleAsync(ct);

        var unidade1 = await Unidade(UnidadeId(1));
        var unidade2 = await Unidade(UnidadeId(2));

        TurmaRef Turma(long id, int codigo, string nome, long unidade, int numero)
            => new(id, Guid.CreateVersion7(), codigo, "5º ano", nome, Turno.Matutino, 2027, unidade, UnidadeId(numero), numero,
                numero == 1 ? "E.M. Monte Alegre" : "E.M. Vale Verde", true, DateTime.UtcNow);

        Dados.Turmas.AddRange([Turma(TurmaA, 11, "A", unidade1, 1), Turma(TurmaB, 12, "B", unidade2, 2)]);

        AlunoRef Aluno(long id, string matricula, string nome, long turma)
            => new(id, Guid.CreateVersion7(), matricula, nome, turma, SituacaoAluno.Ativo, true, DateTime.UtcNow);

        Dados.Alunos.AddRange(
        [
            Aluno(Ana, "2019000001", "Ana Exemplo", TurmaA),
            Aluno(Bruno, "2019000002", "Bruno Exemplo", TurmaA),
            Aluno(Carla, "2019000003", "Carla Exemplo", TurmaB),
            Aluno(Davi, "2019000004", "=Davi Exemplo", TurmaB),
        ]);
        Dados.Participantes[Simulado] =
        [
            new(Ana, TurmaA, unidade1), new(Bruno, TurmaA, unidade1), new(Carla, TurmaB, unidade2), new(Davi, TurmaB, unidade2),
        ];
        Dados.Simulados.Add(new SimuladoRef(Simulado, SimuladoId, 7, "Diagnóstica", 2027, SituacaoSimulado.EmAplicacao, true));
        Gabarito("ABCD");
        DarCartao(Ana, "ABCD");
        DarCartao(Bruno, "AB*D");
        DarCartao(Carla, "----", EstadoCartao.Lido, "ausente");
    }
}
