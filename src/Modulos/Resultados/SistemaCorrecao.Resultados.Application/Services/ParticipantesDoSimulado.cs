using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Services;

/// <summary>Um participante com os nomes de quem vem de outros módulos e o resultado, se houver.</summary>
public sealed record Participante(
    AlunoRef Aluno,
    TurmaRef Turma,
    Guid UnidadePublicId,
    string UnidadeNome,
    Resultado? Resultado)
{
    public string TurmaNome => TurmaHelper.Rotulo(Turma.Serie, Turma.Nome);

    public SituacaoResultado Situacao => Resultado?.Situacao ?? SituacaoResultado.SemCartao;
}

public sealed record SimuladoComParticipantes(SimuladoRef Simulado, IReadOnlyList<Participante> Participantes);

public interface IParticipantesDoSimulado
{
    /// <summary>
    /// Simulado do cliente ativo e os participantes visíveis. 404 se não existe ou se, para quem é restrito a
    /// uma unidade, não há participante dela e o simulado não tem turma nela (ou os participantes são todos de
    /// outras). Em rascunho, ninguém.
    /// </summary>
    Task<SimuladoComParticipantes> CarregarAsync(Guid simuladoId, CancellationToken ct);

    /// <summary>
    /// Um participante só, com o resultado detalhado (questões e disciplinas). 404 se o simulado está em
    /// rascunho, se o aluno não participa ou se está fora da unidade de quem consulta.
    /// </summary>
    Task<(SimuladoRef Simulado, Participante Participante)> CarregarAlunoAsync(
        Guid simuladoId, Guid alunoId, CancellationToken ct);
}

public sealed class ParticipantesDoSimulado(
    IConsultaAvaliacoes avaliacoes,
    IConsultaCadastros cadastros,
    IResultadoRepositorio resultados,
    IContextoAtual contexto) : IParticipantesDoSimulado
{
    public async Task<SimuladoComParticipantes> CarregarAsync(Guid simuladoId, CancellationToken ct)
    {
        var simulado = await avaliacoes.SimuladoAsync(simuladoId, ct) ?? throw Erro.NaoEncontrado();
        var participantes = await avaliacoes.ParticipantesAsync(simulado.Id, ct);
        if (contexto.UnidadeId is { } unidade)
        {
            var daUnidade = participantes.Where(p => p.UnidadeId == unidade).ToList();
            if (daUnidade.Count == 0 && (participantes.Count > 0 || !simulado.UnidadeIds.Contains(unidade)))
            {
                throw Erro.NaoEncontrado();
            }

            participantes = daUnidade;
        }

        if (simulado.Situacao == SituacaoSimulado.Rascunho || participantes.Count == 0)
        {
            return new SimuladoComParticipantes(simulado, []);
        }

        var alunos = (await cadastros.AlunosPorIdAsync([.. participantes.Select(p => p.AlunoId)], ct))
            .ToDictionary(a => a.Id);
        var turmas = (await cadastros.TurmasPorIdAsync([.. participantes.Select(p => p.TurmaId).Distinct()], ct))
            .ToDictionary(t => t.Id);
        // Nome da unidade da fotografia; as turmas carregadas trazem as unidades.
        var unidades = turmas.Values.GroupBy(t => t.UnidadeId).ToDictionary(g => g.Key, g => g.First());
        var calculados = (await resultados.ListarAsync(simulado.Id, ct)).ToDictionary(r => r.AlunoId);

        var lista = new List<Participante>(participantes.Count);
        foreach (var participante in participantes)
        {
            // Aluno ou turma que os cadastros não devolvem fica de fora: não há o que mostrar.
            if (alunos.TryGetValue(participante.AlunoId, out var aluno)
                && turmas.TryGetValue(participante.TurmaId, out var turma))
            {
                var daUnidade = unidades.GetValueOrDefault(participante.UnidadeId) ?? turma;
                lista.Add(new Participante(
                    aluno,
                    turma,
                    daUnidade.UnidadePublicId,
                    daUnidade.UnidadeNome,
                    calculados.GetValueOrDefault(participante.AlunoId)));
            }
        }

        return new SimuladoComParticipantes(simulado, lista);
    }

    public async Task<(SimuladoRef Simulado, Participante Participante)> CarregarAlunoAsync(
        Guid simuladoId, Guid alunoId, CancellationToken ct)
    {
        var simulado = await avaliacoes.SimuladoAsync(simuladoId, ct) ?? throw Erro.NaoEncontrado();
        if (simulado.Situacao == SituacaoSimulado.Rascunho)
        {
            throw Erro.NaoEncontrado();
        }

        var aluno = await cadastros.AlunoAsync(alunoId, ct) ?? throw Erro.NaoEncontrado();
        var participante = await avaliacoes.ParticipanteAsync(simulado.Id, aluno.Id, ct);
        if (participante is null || (contexto.UnidadeId is { } unidade && participante.UnidadeId != unidade))
        {
            throw Erro.NaoEncontrado();
        }

        // A unidade de uma turma não muda: é a mesma da fotografia do participante.
        var turma = (await cadastros.TurmasPorIdAsync([participante.TurmaId], ct)).FirstOrDefault()
            ?? throw Erro.NaoEncontrado();
        var resultado = await resultados.ObterAsync(simulado.Id, aluno.Id, ct);

        return (simulado, new Participante(aluno, turma, turma.UnidadePublicId, turma.UnidadeNome, resultado));
    }
}
