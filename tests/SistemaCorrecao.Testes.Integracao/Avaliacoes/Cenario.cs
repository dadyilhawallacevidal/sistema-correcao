using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;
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

    private static long _proximoId = 1000;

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

    public static async Task<Cenario> CriarAsync(ApiFixture api, Mundo mundo, bool comJobs = false)
    {
        var fonte = new FonteFalsa();
        var fabrica = api.FabricaCom(
            s =>
            {
                s.AddSingleton(fonte);
                s.AddScoped<IConsultaCadastros, CadastrosFalso>();
                s.AddScoped<IConsultaTemplates, TemplatesFalso>();
                s.AddScoped<IConsultaLeitura, LeituraFalsa>();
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
        var id = Interlocked.Increment(ref _proximoId);
        var aluno = new AlunoRef(id, Guid.CreateVersion7(), matricula, nome, turma.Id, situacao, ativo, DateTime.UtcNow.AddMinutes(-5));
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
        var id = Interlocked.Increment(ref _proximoId);
        var template = new TemplateRef(
            id, Guid.CreateVersion7(), tipo, codigoQr, $"Objetiva {id}", 5, alternativas, "1.2", situacao, temMaster, id + 100_000);
        Fonte.Templates.Add((Tenant, template));
        Fonte.Modelos[id] = new ModeloDeCartao(
            MasterDe(id),
            new LayoutRef(id + 100_000, Guid.CreateVersion7(), id, 1, "chave", LarguraDoMaster, AlturaDoMaster),
            [
                new(CampoDoCartao.Qr, 900, 60, 260, 260, 10),
                new(CampoDoCartao.Nome, 100, 90, 750, 40, 12),
                new(CampoDoCartao.Matricula, 100, 140, 350, 40, 10),
                new(CampoDoCartao.Turma, 100, 190, 450, 40, 10),
                new(CampoDoCartao.Unidade, 100, 240, 750, 40, 10),
            ]);
        return template;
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
            var turma = new TurmaRef(
                Interlocked.Increment(ref _proximoId), Guid.CreateVersion7(), codigo, "5º ano", nome, Turno.Matutino, 2027,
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
