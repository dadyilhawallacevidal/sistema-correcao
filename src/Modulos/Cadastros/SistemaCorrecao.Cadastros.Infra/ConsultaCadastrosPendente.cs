using SistemaCorrecao.Cadastros.Contracts;

namespace SistemaCorrecao.Cadastros.Infra;

internal sealed class ConsultaCadastrosPendente : IConsultaCadastros
{
    public Task<IReadOnlyList<TurmaRef>> TurmasAsync(IReadOnlyCollection<Guid> publicIds, CancellationToken ct)
        => throw new NotImplementedException("Módulo Cadastros: implementar IConsultaCadastros.TurmasAsync.");

    public Task<IReadOnlyList<TurmaRef>> TurmasPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => throw new NotImplementedException("Módulo Cadastros: implementar IConsultaCadastros.TurmasPorIdAsync.");

    public Task<TurmaRef?> TurmaPorCodigoAsync(int codigo, CancellationToken ct)
        => throw new NotImplementedException("Módulo Cadastros: implementar IConsultaCadastros.TurmaPorCodigoAsync.");

    public Task<IReadOnlyList<AlunoRef>> AlunosDasTurmasAsync(IReadOnlyCollection<long> turmaIds, CancellationToken ct)
        => throw new NotImplementedException("Módulo Cadastros: implementar IConsultaCadastros.AlunosDasTurmasAsync.");

    public Task<IReadOnlyList<AlunoRef>> AlunosPorIdAsync(IReadOnlyCollection<long> ids, CancellationToken ct)
        => throw new NotImplementedException("Módulo Cadastros: implementar IConsultaCadastros.AlunosPorIdAsync.");

    public Task<AlunoRef?> AlunoAsync(Guid publicId, CancellationToken ct)
        => throw new NotImplementedException("Módulo Cadastros: implementar IConsultaCadastros.AlunoAsync.");

    public Task<AlunoRef?> AlunoPorMatriculaAsync(string matricula, CancellationToken ct)
        => throw new NotImplementedException("Módulo Cadastros: implementar IConsultaCadastros.AlunoPorMatriculaAsync.");

    public Task<IReadOnlyList<AlunoRef>> BuscarAlunosAsync(string termo, CancellationToken ct)
        => throw new NotImplementedException("Módulo Cadastros: implementar IConsultaCadastros.BuscarAlunosAsync.");
}
