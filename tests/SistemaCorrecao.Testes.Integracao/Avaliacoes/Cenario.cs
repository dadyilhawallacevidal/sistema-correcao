using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using SkiaSharp;

namespace SistemaCorrecao.Testes.Integracao.Avaliacoes;

/// <summary>
/// API com as portas dos outros módulos falsas e, no cliente A1: turma A (unidade 1) com três alunos ativos,
/// um deficiente e um transferido; turma B (unidade 2) com dois; um template de prova A–D de 5 questões.
/// </summary>
public sealed class Cenario : IAsyncDisposable
{
    public const int LarguraDoMaster = 1240;
    public const int AlturaDoMaster = 1754;
    public const int CodigoQr = 34;

    private static int _sequencia = 1000;

    private Cenario(WebApplicationFactory<Program> fabrica, FonteFalsa fonte)
    {
        Fabrica = fabrica;
        Fonte = fonte;
    }

    public WebApplicationFactory<Program> Fabrica { get; }

    public FonteFalsa Fonte { get; }

    public long Tenant { get; private set; }

    public HttpClient Gestor { get; private set; } = null!;

    public HttpClient Operador { get; private set; } = null!;

    public HttpClient Leitor { get; private set; } = null!;

    /// <summary>Operador restrito à unidade 1 (a da turma A).</summary>
    public HttpClient Restrito { get; private set; } = null!;

    public HttpClient GestorDeB { get; private set; } = null!;

    public TurmaRef TurmaA { get; private set; } = null!;

    public TurmaRef TurmaB { get; private set; } = null!;

    public TemplateRef Template { get; private set; } = null!;

    public LayoutRef Layout => Fonte.Modelos[Template.Id].Layout;

    /// <param name="leituraReal">Mantém a porta de verdade da leitura, sobre as linhas que o teste semear.</param>
    public static async Task<Cenario> CriarAsync(
        ApiFixture api, Mundo mundo, bool comJobs = false, bool leituraReal = false)
    {
        var fonte = new FonteFalsa();
        var fabrica = api.FabricaCom(
            s =>
            {
                s.AddSingleton(fonte);
                s.AddScoped<IConsultaCadastros, CadastrosFalso>();
                s.AddScoped<IConsultaTemplates, TemplatesFalso>();
                if (!leituraReal)
                {
                    s.AddScoped<IConsultaLeitura, LeituraFalsa>();
                }

                s.AddScoped<ICorrecao, CorrecaoFalsa>();
            },
            comJobs);

        var cenario = new Cenario(fabrica, fonte)
        {
            Gestor = fabrica.Como(mundo.A1.Admin.Http),
            Operador = fabrica.Como(mundo.Multi.Http),
            Leitor = fabrica.Como(mundo.A1.Leitor.Http),
            Restrito = fabrica.Como(mundo.Restrito.Http),
            GestorDeB = fabrica.Como(mundo.B.Admin.Http),
        };
        await cenario.SemearAsync(mundo);
        return cenario;
    }

    public async ValueTask DisposeAsync() => await Fabrica.DisposeAsync();

    public object NovoSimulado(string nome = "Diagnóstica 1º bim.", params TurmaRef[] turmas) => new
    {
        nome,
        anoLetivo = 2027,
        periodoInicio = "2027-03-09",
        periodoFim = "2027-03-13",
        turmaIds = (turmas.Length == 0 ? [TurmaA, TurmaB] : turmas).Select(t => t.PublicId).ToArray(),
    };

    public async Task<string> CriarSimuladoAsync(string nome = "Diagnóstica 1º bim.", params TurmaRef[] turmas)
        => (await Gestor.Enviar("POST", "/simulados", NovoSimulado(nome, turmas)).Json(201)).Texto("id");

    public object Gabarito(Guid? templateId = null, decimal? peso = null, string letras = "ABCDA") => new
    {
        templateId = templateId ?? Template.PublicId,
        qtdAlternativas = 4,
        qtdQuestoes = 5,
        questoes = letras.Select((letra, i) => new
        {
            numero = i + 1,
            gabarito = letra == ' ' ? null : letra.ToString(),
            disciplina = i < 3 ? "Língua Portuguesa" : "Matemática",
            assunto = i == 0 ? "D09" : null,
            peso,
            anulada = false,
        }).ToArray(),
    };

    public async Task<string> CriarComProvaAsync(string nome = "Diagnóstica 1º bim.", params TurmaRef[] turmas)
    {
        var id = await CriarSimuladoAsync(nome, turmas);
        await Gestor.Enviar("PUT", $"/simulados/{id}/prova", Gabarito()).Json(200);
        return id;
    }

    public Task<JsonElement> TransicionarAsync(string id, string para, bool confirmar = false, int status = 200)
        => Gestor.Enviar("POST", $"/simulados/{id}/transicoes", new { para, confirmarPendencias = confirmar }).Json(status);

    public async Task<long> IdInternoAsync(string simuladoId)
    {
        await using var escopo = Fabrica.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        escopo.ServiceProvider.GetRequiredService<ContextoAtual>()
            .Definir(new UsuarioAtual(0, Guid.Empty, Perfil.Leitor, null, string.Empty), Tenant);
        return await db.Database
            .SqlQuery<long>($"SELECT id AS \"Value\" FROM simulado WHERE public_id = {Guid.Parse(simuladoId)}")
            .SingleAsync(TestContext.Current.CancellationToken);
    }

    public AlunoRef NovoAluno(TurmaRef turma, string nome, string matricula, SituacaoAluno situacao = SituacaoAluno.Ativo, bool ativo = true)
    {
        var linha = Gravar(new Aluno(Tenant, matricula, nome, null, turma.Id, situacao));
        var aluno = new AlunoRef(linha.Id, linha.PublicId, matricula, nome, turma.Id, situacao, ativo, DateTime.UtcNow.AddMinutes(-5));
        Fonte.Alunos.Add((Tenant, aluno));
        return aluno;
    }

    public TemplateRef NovoTemplate(
        TipoTemplate tipo = TipoTemplate.Prova,
        SituacaoTemplate situacao = SituacaoTemplate.Ativo,
        int alternativas = 4,
        bool temMaster = true,
        int codigoQr = CodigoQr)
    {
        // A linha real só sustenta as FKs; o código QR dela é único, o da porta é o pedido pelo teste.
        var unico = Interlocked.Increment(ref _sequencia);
        var linha = Gravar(new Template(tipo, unico, $"Objetiva {unico}", 5, alternativas, "1.2"));
        var layout = Gravar(VersaoLayout.Extracao(linha.Id, 1, "Semeado pelo teste", new Area(900, 60, 260, 260)));
        var id = linha.Id;
        var template = new TemplateRef(
            id, linha.PublicId, tipo, codigoQr, linha.Nome, 5, alternativas, "1.2", situacao, temMaster, layout.Id);
        Fonte.Templates.Add((Tenant, template));
        Fonte.Modelos[id] = new ModeloDeCartao(
            MasterDe(id),
            new LayoutRef(layout.Id, layout.PublicId, id, 1, "chave", LarguraDoMaster, AlturaDoMaster),
            [
                new(CampoDoCartao.Qr, 900, 60, 260, 260, 10),
                new(CampoDoCartao.Nome, 100, 90, 750, 40, 12),
                new(CampoDoCartao.Matricula, 100, 140, 350, 40, 10),
                new(CampoDoCartao.Turma, 100, 190, 450, 40, 10),
                new(CampoDoCartao.Unidade, 100, 240, 750, 40, 10),
            ]);
        return template;
    }

    public T Gravar<T>(T entidade)
        where T : class
    {
        using var escopo = Fabrica.Services.CreateScope();
        escopo.ServiceProvider.GetRequiredService<ContextoAtual>()
            .Definir(new UsuarioAtual(0, Guid.Empty, Perfil.Leitor, null, string.Empty), Tenant);
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Add(entidade);
        db.SaveChanges();
        return entidade;
    }

    private static string MasterDe(long templateId) => $"clientes/teste/templates/{templateId}/master.png";

    private static byte[] Master()
    {
        using var bitmap = new SKBitmap(LarguraDoMaster, AlturaDoMaster);
        bitmap.Erase(SKColors.White);
        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    private async Task SemearAsync(Mundo mundo)
    {
        var ct = TestContext.Current.CancellationToken;
        await using var escopo = await Fabrica.EscopoDoClienteAsync(mundo.A1.Admin, mundo.A1);
        Tenant = escopo.ServiceProvider.GetRequiredService<IContextoAtual>().TenantId!.Value;
        var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();

        async Task<TurmaRef> Turma(string unidadePublicId, int codigo, string nome)
        {
            var unidade = await db.Set<UnidadeEscolar>().AsNoTracking()
                .SingleAsync(u => u.PublicId == Guid.Parse(unidadePublicId), ct);
            var linha = Gravar(new Turma(Tenant, codigo, unidade.Id, 2027, "5º ano", nome, Turno.Matutino));
            var turma = new TurmaRef(
                linha.Id, linha.PublicId, codigo, "5º ano", nome, Turno.Matutino, 2027,
                unidade.Id, unidade.PublicId, unidade.Codigo, unidade.Nome, true, DateTime.UtcNow.AddMinutes(-5));
            Fonte.Turmas.Add((Tenant, turma));
            return turma;
        }

        TurmaA = await Turma(mundo.A1.Unidade1, 3, "A");
        TurmaB = await Turma(mundo.A1.Unidade2, 4, "B");
        NovoAluno(TurmaA, "Carla Exemplo", "2027003");
        NovoAluno(TurmaA, "Ana Exemplo", "2027001");
        NovoAluno(TurmaA, "Bruno Exemplo", "2027002", SituacaoAluno.Deficiente);
        NovoAluno(TurmaA, "Transferido Exemplo", "2027009", SituacaoAluno.Transferido);
        NovoAluno(TurmaB, "Davi Exemplo", "2027004");
        NovoAluno(TurmaB, "Érica Exemplo", "2027005");
        Template = NovoTemplate();

        var armazenamento = escopo.ServiceProvider.GetRequiredService<IArmazenamentoArquivos>();
        await armazenamento.SalvarAsync(MasterDe(Template.Id), Master(), ct);
    }
}
