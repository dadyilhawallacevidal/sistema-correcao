using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Resultados;

/// <summary>
/// Um simulado fictício em A1, com quatro questões (duas de LP, duas de MA) e duas turmas: na unidade 1, Ana e
/// Bruno; na unidade 2, Carla (ausente) e Davi (sem cartão). Ana acerta tudo, Bruno três (uma rasura).
/// </summary>
public sealed class CenarioDeResultados : IAsyncDisposable
{
    private readonly Mundo _mundo;

    /// <summary>Linha real de cartão de cada aluno, para a FK do resultado.</summary>
    private readonly Dictionary<long, long> _cartoes = [];

    private CenarioDeResultados(Mundo mundo, WebApplicationFactory<Program> fabrica, DadosFalsos dados)
    {
        _mundo = mundo;
        Fabrica = fabrica;
        Dados = dados;
    }

    public WebApplicationFactory<Program> Fabrica { get; }

    public DadosFalsos Dados { get; }

    // Ids internos das linhas reais que sustentam as FKs; os dados lidos continuam vindo das portas falsas.
    public long Simulado { get; private set; }

    public long Ana { get; private set; }

    public long Bruno { get; private set; }

    public long Carla { get; private set; }

    public long Davi { get; private set; }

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
        var linha = _cartoes[aluno];
        var cartoes = Dados.Cartoes.TryGetValue(Simulado, out var lista) ? lista : Dados.Cartoes[Simulado] = [];
        cartoes.RemoveAll(c => c.AlunoId == aluno);
        cartoes.Add(new CartaoValido(
            linha,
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

    /// <summary>Simulado sem cartão gerado: só as turmas, de todas as unidades ou só as da segunda.</summary>
    public void SemParticipantes(bool turmaNaUnidade1)
    {
        Dados.Participantes[Simulado] = [];
        if (!turmaNaUnidade1)
        {
            var atual = Dados.Simulados[0];
            Dados.Simulados[0] = atual with { UnidadeIds = [Dados.Turmas.Single(t => t.Nome == "B").UnidadeId] };
        }
    }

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

    private async Task SemearCartoesAsync(AppDbContext db, CancellationToken ct)
    {
        var usuario = await db.Usuarios.Select(u => u.Id).FirstAsync(ct);
        var lote = new Lote(Dados.Tenant, "L-20270309-001", null, Simulado, usuario, 4);
        db.Add(lote);
        await db.SaveChangesAsync(ct);
        var arquivo = new LoteArquivo(Dados.Tenant, lote.Id, "turma.pdf", 1);
        db.Add(arquivo);
        await db.SaveChangesAsync(ct);

        long[] alunos = [Ana, Bruno, Carla, Davi];
        foreach (var (aluno, indice) in alunos.Select((aluno, indice) => (aluno, indice)))
        {
            var cartao = new Cartao(Dados.Tenant, indice + 1, lote.Id, arquivo.Id, indice + 1, Simulado, "pagina.png");
            db.Add(cartao);
            await db.SaveChangesAsync(ct);
            _cartoes[aluno] = cartao.Id;
        }
    }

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

        async Task<TurmaRef> Turma(int codigo, string nome, long unidade, int numero)
        {
            var linha = new Turma(Dados.Tenant, codigo, unidade, 2027, "5º ano", nome, Turno.Matutino);
            db.Add(linha);
            await db.SaveChangesAsync(ct);
            return new(linha.Id, linha.PublicId, codigo, "5º ano", nome, Turno.Matutino, 2027, unidade, UnidadeId(numero), numero,
                numero == 1 ? "E.M. Monte Alegre" : "E.M. Vale Verde", true, DateTime.UtcNow);
        }

        var turmaA = await Turma(11, "A", unidade1, 1);
        var turmaB = await Turma(12, "B", unidade2, 2);
        Dados.Turmas.AddRange([turmaA, turmaB]);

        async Task<long> Aluno(string matricula, string nome, long turma)
        {
            var linha = new Aluno(Dados.Tenant, matricula, nome, null, turma, SituacaoAluno.Ativo);
            db.Add(linha);
            await db.SaveChangesAsync(ct);
            Dados.Alunos.Add(new(linha.Id, linha.PublicId, matricula, nome, turma, SituacaoAluno.Ativo, true, DateTime.UtcNow));
            return linha.Id;
        }

        Ana = await Aluno("2019000001", "Ana Exemplo", turmaA.Id);
        Bruno = await Aluno("2019000002", "Bruno Exemplo", turmaA.Id);
        Carla = await Aluno("2019000003", "Carla Exemplo", turmaB.Id);
        Davi = await Aluno("2019000004", "=Davi Exemplo", turmaB.Id);

        var simulado = new Simulado(Dados.Tenant, 7, "Diagnóstica", 2027, new DateOnly(2027, 3, 9), new DateOnly(2027, 3, 13));
        db.Add(simulado);
        await db.SaveChangesAsync(ct);
        Simulado = simulado.Id;
        await SemearCartoesAsync(db, ct);

        Dados.Participantes[Simulado] =
        [
            new(Ana, turmaA.Id, unidade1), new(Bruno, turmaA.Id, unidade1),
            new(Carla, turmaB.Id, unidade2), new(Davi, turmaB.Id, unidade2),
        ];
        Dados.Simulados.Add(new SimuladoRef(Simulado, SimuladoId, 7, "Diagnóstica", 2027, SituacaoSimulado.EmAplicacao, true)
        {
            UnidadeIds = [unidade1, unidade2],
        });
        Gabarito("ABCD");
        DarCartao(Ana, "ABCD");
        DarCartao(Bruno, "AB*D");
        DarCartao(Carla, "----", EstadoCartao.Lido, "ausente");
    }
}
