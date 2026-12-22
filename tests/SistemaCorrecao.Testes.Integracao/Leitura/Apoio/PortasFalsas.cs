using System.Collections.Concurrent;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Testes.Integracao.Leitura.Apoio;

/// <summary>Ids das linhas reais que sustentam as FKs; os dados lidos continuam vindo das portas falsas.</summary>
public sealed record LinhasReais(
    IReadOnlyList<long> Simulados,
    IReadOnlyList<long> Templates,
    IReadOnlyList<long> Turmas,
    IReadOnlyList<long> Alunos,
    long Layout);

/// <summary>Os outros módulos, em memória: só o que a leitura consulta.</summary>
public sealed class PortasFalsas :
    IConsultaTemplates, IConsultaAvaliacoes, IParticipacaoAvaliacoes, IConsultaCadastros, ICorrecao
{
    public long LayoutId { get; private set; }

    public List<SimuladoRef> Simulados { get; } = [];

    public List<TemplateRef> Templates { get; } = [];

    public List<TurmaRef> Turmas { get; } = [];

    public List<AlunoRef> Alunos { get; } = [];

    public ConcurrentDictionary<(long Simulado, long Aluno), ParticipanteRef> Participantes { get; } = new();

    public ConcurrentQueue<(long Simulado, long? Aluno)> Correcoes { get; } = new();

    public long? LayoutFixado { get; private set; }

    /// <summary>Diferente das 32 do layout, simula um template trocado por engano.</summary>
    public int QuestoesDaProva { get; set; } = 32;

    public Task<Guid> SolicitarAsync(long simuladoId, long? alunoId, CancellationToken ct)
    {
        Correcoes.Enqueue((simuladoId, alunoId));
        return Task.FromResult(Guid.CreateVersion7());
    }

    public Task<SimuladoRef?> SimuladoAsync(Guid publicId, CancellationToken ct)
        => Task.FromResult(Simulados.FirstOrDefault(s => s.PublicId == publicId));

    public Task<IReadOnlyList<SimuladoRef>> SimuladosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<SimuladoRef>>([.. Simulados.Where(s => ids.Contains(s.Id))]);

    public Task<SimuladoRef?> SimuladoPorCodigoAsync(int codigo, CancellationToken ct)
        => Task.FromResult(Simulados.FirstOrDefault(s => s.Codigo == codigo));

    public Task<ProvaRef?> ProvaAsync(long simuladoId, CancellationToken ct)
        => Task.FromResult<ProvaRef?>(new ProvaRef(simuladoId, Templates[0].Id, QuestoesDaProva, 4, LayoutFixado, []));

    public Task<IReadOnlyList<ParticipanteRef>> ParticipantesAsync(long simuladoId, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<ParticipanteRef>>([]);

    public Task<bool> TemplateEmUsoAsync(long templateId, CancellationToken ct) => Task.FromResult(true);

    public Task<long> FixarLayoutAsync(long simuladoId, long layoutPublicadoId, CancellationToken ct)
        => Task.FromResult<long>(LayoutFixado ??= layoutPublicadoId);

    public Task<ParticipanteRef> GarantirParticipanteAsync(
        long simuladoId, long alunoId, long turmaId, long unidadeId, CancellationToken ct)
        => Task.FromResult(Participantes.GetOrAdd((simuladoId, alunoId), new ParticipanteRef(alunoId, turmaId, unidadeId)));

    public Task<TemplateRef?> TemplateAsync(Guid publicId, CancellationToken ct)
        => Task.FromResult(Templates.FirstOrDefault(t => t.PublicId == publicId));

    public Task<TemplateRef?> TemplatePorIdAsync(long id, CancellationToken ct)
        => Task.FromResult(Templates.FirstOrDefault(t => t.Id == id));

    public Task<TemplateRef?> TemplatePorCodigoQrAsync(int codigoQr, CancellationToken ct)
        => Task.FromResult(Templates.FirstOrDefault(t => t.CodigoQr == codigoQr));

    public Task<LayoutRef?> LayoutAsync(long layoutId, CancellationToken ct)
        => Task.FromResult<LayoutRef?>(layoutId == LayoutId
            ? new LayoutRef(LayoutId, Guid.Empty, Templates[0].Id, 1, CartaoSintetico.ChaveDoLayout, 2480, 3508)
            : null);

    public Task<ModeloDeCartao> ModeloDeCartaoAsync(long templateId, long layoutId, CancellationToken ct)
        => throw new NotSupportedException();

    public Task<CalibracaoRef> CalibracaoAtualAsync(long templateId, CancellationToken ct)
        => Task.FromResult(new CalibracaoRef(null, 0, null, null, null, null, null));

    public Task<IReadOnlyList<TurmaRef>> TurmasAsync(IReadOnlyCollection<Guid> publicIds, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<TurmaRef>>([.. Turmas.Where(t => publicIds.Contains(t.PublicId))]);

    public Task<IReadOnlyList<TurmaRef>> TurmasPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<TurmaRef>>([.. Turmas.Where(t => ids.Contains(t.Id))]);

    public Task<TurmaRef?> TurmaPorCodigoAsync(int codigo, CancellationToken ct)
        => Task.FromResult(Turmas.FirstOrDefault(t => t.Codigo == codigo));

    public Task<IReadOnlyList<AlunoRef>> AlunosDasTurmasAsync(IReadOnlyCollection<long> turmaIds, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<AlunoRef>>([.. Alunos.Where(a => turmaIds.Contains(a.TurmaId))]);

    public Task<IReadOnlyList<AlunoRef>> AlunosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<AlunoRef>>([.. Alunos.Where(a => ids.Contains(a.Id))]);

    public Task<AlunoRef?> AlunoAsync(Guid publicId, CancellationToken ct)
        => Task.FromResult(Alunos.FirstOrDefault(a => a.PublicId == publicId));

    public Task<AlunoRef?> AlunoPorMatriculaAsync(string matricula, CancellationToken ct)
        => Task.FromResult(Alunos.FirstOrDefault(a => a.Matricula == matricula));

    public Task<IReadOnlyList<AlunoRef>> BuscarAlunosAsync(string termo, CancellationToken ct)
        => Task.FromResult<IReadOnlyList<AlunoRef>>(
        [
            .. Alunos.Where(a => a.Matricula.Contains(termo, StringComparison.OrdinalIgnoreCase)
                || a.Nome.Contains(termo, StringComparison.OrdinalIgnoreCase)),
        ]);

    public static PortasFalsas Criar(
        long unidade1, Guid unidade1Publica, long unidade2, Guid unidade2Publica, LinhasReais linhas)
    {
        var portas = new PortasFalsas { LayoutId = linhas.Layout };
        portas.Simulados.Add(new SimuladoRef(linhas.Simulados[0], Guid.CreateVersion7(), 7, "Diagnóstica", 2027, SituacaoSimulado.EmAplicacao, true));
        portas.Simulados.Add(new SimuladoRef(linhas.Simulados[1], Guid.CreateVersion7(), 8, "Encerrado", 2027, SituacaoSimulado.Encerrado, true));
        portas.Templates.Add(new TemplateRef(
            linhas.Templates[0], Guid.CreateVersion7(), TipoTemplate.Prova, 32, "32 questões", 32, 4, "1", SituacaoTemplate.Ativo, true, linhas.Layout));
        portas.Templates.Add(new TemplateRef(
            linhas.Templates[1], Guid.CreateVersion7(), TipoTemplate.Prova, 33, "Outro", 20, 4, "1", SituacaoTemplate.Ativo, true, linhas.Layout));

        portas.Turmas.Add(new TurmaRef(
            linhas.Turmas[0], Guid.CreateVersion7(), 12, "5º ano", "B", Turno.Matutino, 2027, unidade1, unidade1Publica, 1, "Escola 1", true, DateTime.UtcNow));
        portas.Turmas.Add(new TurmaRef(
            linhas.Turmas[1], Guid.CreateVersion7(), 13, "5º ano", "C", Turno.Matutino, 2027, unidade2, unidade2Publica, 2, "Escola 2", true, DateTime.UtcNow));

        AlunoRef Aluno(long id, string matricula, string nome, long turma)
            => new(id, Guid.CreateVersion7(), matricula, nome, turma, SituacaoAluno.Ativo, true, DateTime.UtcNow);
        portas.Alunos.Add(Aluno(linhas.Alunos[0], "2027000001", "Ana Exemplo", linhas.Turmas[0]));
        portas.Alunos.Add(Aluno(linhas.Alunos[1], "2027000002", "Bruno Exemplo", linhas.Turmas[1]));
        portas.Alunos.Add(Aluno(linhas.Alunos[2], "2027000003", "Carla Exemplo", linhas.Turmas[0]));
        return portas;
    }
}
