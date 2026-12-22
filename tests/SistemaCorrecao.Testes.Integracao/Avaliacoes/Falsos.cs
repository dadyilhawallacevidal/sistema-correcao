using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Avaliacoes;

/// <summary>Dados dos outros módulos, por cliente, como as portas de verdade os entregam.</summary>
public sealed class FonteFalsa
{
    public List<(long Tenant, TurmaRef Turma)> Turmas { get; } = [];

    public List<(long Tenant, AlunoRef Aluno)> Alunos { get; } = [];

    public List<(long Tenant, TemplateRef Template)> Templates { get; } = [];

    public Dictionary<long, ModeloDeCartao> Modelos { get; } = [];

    public Dictionary<long, int> CartoesLidos { get; } = [];

    public Dictionary<long, PendenciasDeLeitura> Pendencias { get; } = [];

    public List<CartaoValido> Cartoes { get; } = [];

    public List<(long Simulado, long? Aluno, Guid Job)> Correcoes { get; } = [];
}

public sealed class CadastrosFalso(FonteFalsa fonte, ITenantAtual tenant) : IConsultaCadastros
{
    private IEnumerable<TurmaRef> Turmas => fonte.Turmas.Where(t => t.Tenant == tenant.TenantId).Select(t => t.Turma);

    private IEnumerable<AlunoRef> Alunos => fonte.Alunos.Where(a => a.Tenant == tenant.TenantId).Select(a => a.Aluno);

    public Task<IReadOnlyList<TurmaRef>> TurmasAsync(IReadOnlyCollection<Guid> publicIds, CancellationToken ct)
        => Lista(Turmas.Where(t => publicIds.Contains(t.PublicId)));

    public Task<IReadOnlyList<TurmaRef>> TurmasPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => Lista(Turmas.Where(t => ids.Contains(t.Id)));

    public Task<TurmaRef?> TurmaPorCodigoAsync(int codigo, CancellationToken ct)
        => Task.FromResult(Turmas.FirstOrDefault(t => t.Codigo == codigo));

    public Task<IReadOnlyList<AlunoRef>> AlunosDasTurmasAsync(IReadOnlyCollection<long> turmaIds, CancellationToken ct)
        => Lista(Alunos.Where(a => a.Ativo && turmaIds.Contains(a.TurmaId)));

    public Task<IReadOnlyList<AlunoRef>> AlunosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => Lista(Alunos.Where(a => ids.Contains(a.Id)));

    public Task<AlunoRef?> AlunoAsync(Guid publicId, CancellationToken ct)
        => Task.FromResult(Alunos.FirstOrDefault(a => a.PublicId == publicId));

    public Task<AlunoRef?> AlunoPorMatriculaAsync(string matricula, CancellationToken ct)
        => Task.FromResult(Alunos.FirstOrDefault(a => a.Matricula == matricula));

    public Task<IReadOnlyList<AlunoRef>> BuscarAlunosAsync(string termo, CancellationToken ct)
        => Lista(Alunos.Where(a => a.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)));

    private static Task<IReadOnlyList<T>> Lista<T>(IEnumerable<T> itens) => Task.FromResult<IReadOnlyList<T>>([.. itens]);
}

public sealed class TemplatesFalso(FonteFalsa fonte, ITenantAtual tenant) : IConsultaTemplates
{
    private IEnumerable<TemplateRef> Templates
        => fonte.Templates.Where(t => t.Tenant == tenant.TenantId).Select(t => t.Template);

    public Task<TemplateRef?> TemplateAsync(Guid publicId, CancellationToken ct)
        => Task.FromResult(Templates.FirstOrDefault(t => t.PublicId == publicId));

    public Task<TemplateRef?> TemplatePorIdAsync(long id, CancellationToken ct)
        => Task.FromResult(Templates.FirstOrDefault(t => t.Id == id));

    public Task<TemplateRef?> TemplatePorCodigoQrAsync(int codigoQr, CancellationToken ct)
        => Task.FromResult(Templates.FirstOrDefault(t => t.CodigoQr == codigoQr));

    public Task<LayoutRef?> LayoutAsync(long layoutId, CancellationToken ct)
        => Task.FromResult(fonte.Modelos.Values.Select(m => m.Layout).FirstOrDefault(l => l.Id == layoutId));

    public Task<ModeloDeCartao> ModeloDeCartaoAsync(long templateId, long layoutId, CancellationToken ct)
        => Task.FromResult(fonte.Modelos[templateId]);

    public Task<CalibracaoRef> CalibracaoAtualAsync(long templateId, CancellationToken ct)
        => Task.FromResult(new CalibracaoRef(null, 0, null, null, null, null, null));
}

public sealed class LeituraFalsa(FonteFalsa fonte) : IConsultaLeitura
{
    public Task<PendenciasDeLeitura> PendenciasAsync(long simuladoId, long? unidadeId, CancellationToken ct)
        => Task.FromResult(fonte.Pendencias.GetValueOrDefault(simuladoId) ?? new PendenciasDeLeitura(0, 0, 0));

    public Task<bool> LeituraEmAndamentoAsync(long simuladoId, CancellationToken ct) => Task.FromResult(false);

    public Task<IReadOnlyDictionary<long, int>> CartoesLidosAsync(
        IReadOnlyCollection<long> simuladoIds, long? unidadeId, CancellationToken ct)
        => Task.FromResult<IReadOnlyDictionary<long, int>>(
            fonte.CartoesLidos.Where(c => simuladoIds.Contains(c.Key)).ToDictionary());

    public Task<IReadOnlyList<CartaoValido>> CartoesValidosAsync(long simuladoId, long? alunoId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<CartaoValido>>(
            [.. fonte.Cartoes.Where(c => alunoId is null || c.AlunoId == alunoId)]);
}

public sealed class CorrecaoFalsa(FonteFalsa fonte) : ICorrecao
{
    public Task<Guid> SolicitarAsync(long simuladoId, long? alunoId, CancellationToken ct)
    {
        var job = Guid.CreateVersion7();
        fonte.Correcoes.Add((simuladoId, alunoId, job));
        return Task.FromResult(job);
    }
}
