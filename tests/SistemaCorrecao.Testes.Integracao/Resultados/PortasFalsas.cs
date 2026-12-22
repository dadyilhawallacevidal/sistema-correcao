using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Resultados;

/// <summary>O que os outros módulos teriam gravado, separado por cliente como o filtro global faria.</summary>
public sealed class DadosFalsos
{
    public long Tenant { get; set; }

    public List<SimuladoRef> Simulados { get; } = [];

    public Dictionary<long, ProvaRef> Provas { get; } = [];

    public Dictionary<long, List<ParticipanteRef>> Participantes { get; } = [];

    public List<TurmaRef> Turmas { get; } = [];

    public List<AlunoRef> Alunos { get; } = [];

    /// <summary>Cartões válidos por simulado.</summary>
    public Dictionary<long, List<CartaoValido>> Cartoes { get; } = [];

    public PendenciasDeLeitura Pendencias { get; set; } = new(2, 1, 0);

    public string VersaoTxt { get; set; } = "1.2";
}

/// <summary>Só o cliente dono enxerga os dados.</summary>
public abstract class PortaFalsa(DadosFalsos dados, ITenantAtual tenant)
{
    private static readonly DadosFalsos Vazio = new();

    protected DadosFalsos Dados => tenant.TenantId == dados.Tenant ? dados : Vazio;

    protected static Task<T> Ok<T>(T valor) => Task.FromResult(valor);
}

public sealed class AvaliacoesFalsas(DadosFalsos dados, ITenantAtual tenant) : PortaFalsa(dados, tenant), IConsultaAvaliacoes
{
    public Task<SimuladoRef?> SimuladoAsync(Guid publicId, CancellationToken ct)
        => Ok(Dados.Simulados.FirstOrDefault(s => s.PublicId == publicId));

    public Task<IReadOnlyList<SimuladoRef>> SimuladosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => Ok<IReadOnlyList<SimuladoRef>>([.. Dados.Simulados.Where(s => ids.Contains(s.Id))]);

    public Task<SimuladoRef?> SimuladoPorCodigoAsync(int codigo, CancellationToken ct) => throw new NotSupportedException();

    public Task<ProvaRef?> ProvaAsync(long simuladoId, CancellationToken ct) => Ok(Dados.Provas.GetValueOrDefault(simuladoId));

    public Task<IReadOnlyList<ParticipanteRef>> ParticipantesAsync(long simuladoId, CancellationToken ct)
        => Ok<IReadOnlyList<ParticipanteRef>>([.. Dados.Participantes.GetValueOrDefault(simuladoId) ?? []]);

    public Task<bool> TemplateEmUsoAsync(long templateId, CancellationToken ct) => throw new NotSupportedException();
}

public sealed class CadastrosFalsos(DadosFalsos dados, ITenantAtual tenant) : PortaFalsa(dados, tenant), IConsultaCadastros
{
    public Task<IReadOnlyList<TurmaRef>> TurmasPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => Ok<IReadOnlyList<TurmaRef>>([.. Dados.Turmas.Where(t => ids.Contains(t.Id))]);

    public Task<IReadOnlyList<AlunoRef>> AlunosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => Ok<IReadOnlyList<AlunoRef>>([.. Dados.Alunos.Where(a => ids.Contains(a.Id))]);

    public Task<IReadOnlyList<TurmaRef>> TurmasAsync(IReadOnlyCollection<Guid> publicIds, CancellationToken ct) => throw new NotSupportedException();

    public Task<TurmaRef?> TurmaPorCodigoAsync(int codigo, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyList<AlunoRef>> AlunosDasTurmasAsync(IReadOnlyCollection<long> turmaIds, CancellationToken ct) => throw new NotSupportedException();

    public Task<AlunoRef?> AlunoAsync(Guid publicId, CancellationToken ct)
        => Ok(Dados.Alunos.FirstOrDefault(a => a.PublicId == publicId));

    public Task<AlunoRef?> AlunoPorMatriculaAsync(string matricula, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyList<AlunoRef>> BuscarAlunosAsync(string termo, CancellationToken ct) => throw new NotSupportedException();
}

public sealed class LeituraFalsa(DadosFalsos dados, ITenantAtual tenant) : PortaFalsa(dados, tenant), IConsultaLeitura
{
    public Task<PendenciasDeLeitura> PendenciasAsync(long simuladoId, long? unidadeId, CancellationToken ct) => Ok(Dados.Pendencias);

    public Task<bool> LeituraEmAndamentoAsync(long simuladoId, CancellationToken ct) => throw new NotSupportedException();

    public Task<IReadOnlyDictionary<long, int>> CartoesLidosAsync(
        IReadOnlyCollection<long> simuladoIds, long? unidadeId, CancellationToken ct)
        => throw new NotSupportedException();

    public Task<IReadOnlyList<CartaoValido>> CartoesValidosAsync(long simuladoId, long? alunoId, CancellationToken ct)
        => Ok<IReadOnlyList<CartaoValido>>(
            [.. (Dados.Cartoes.GetValueOrDefault(simuladoId) ?? []).Where(c => alunoId is null || c.AlunoId == alunoId)]);
}

public sealed class TemplatesFalsos(DadosFalsos dados, ITenantAtual tenant) : PortaFalsa(dados, tenant), IConsultaTemplates
{
    public Task<TemplateRef?> TemplatePorIdAsync(long id, CancellationToken ct)
        => Ok<TemplateRef?>(new TemplateRef(
            id, Guid.CreateVersion7(), TipoTemplate.Prova, 34, "Objetiva", 4, 4, Dados.VersaoTxt, SituacaoTemplate.Ativo, true, 1));

    public Task<TemplateRef?> TemplateAsync(Guid publicId, CancellationToken ct) => throw new NotSupportedException();

    public Task<TemplateRef?> TemplatePorCodigoQrAsync(int codigoQr, CancellationToken ct) => throw new NotSupportedException();

    public Task<LayoutRef?> LayoutAsync(long layoutId, CancellationToken ct) => throw new NotSupportedException();

    public Task<ModeloDeCartao> ModeloDeCartaoAsync(long templateId, long layoutId, CancellationToken ct) => throw new NotSupportedException();

    public Task<CalibracaoRef> CalibracaoAtualAsync(long templateId, CancellationToken ct) => throw new NotSupportedException();
}
