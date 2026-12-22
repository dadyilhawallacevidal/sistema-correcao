using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Resultados.Application.Helpers;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Resultados.Application.Services;

/// <summary>Consultas dos itens 69 a 74.</summary>
public sealed class ResultadoService(
    IParticipantesDoSimulado participantes,
    IConsultaAvaliacoes avaliacoes,
    IConsultaLeitura leitura,
    IResultadoRepositorio resultados,
    IPedidoDeCorrecaoRepositorio pedidos,
    ICorrecao correcao,
    IRecalculoPendente pendente,
    IRegistroAuditoria auditoria,
    IContextoAtual contexto) : IResultadoService
{
    public async Task<ResultadoPaginado<ResultadoAlunoResponse>> ListarAsync(
        Guid simuladoId, FiltroResultadosRequest filtro, CancellationToken ct)
    {
        var dados = await participantes.CarregarAsync(simuladoId, ct);
        var consulta = ConsultaHelper.Interpretar(filtro);
        var filtrados = Filtrar(dados.Participantes, filtro.UnidadeId, filtro.TurmaId)
            .Where(p => filtro.Situacao is null || p.Situacao == filtro.Situacao)
            .Where(p => TextoPtBrHelper.Casa(consulta.Busca, p.Aluno.Nome, p.Aluno.Matricula));

        return PaginacaoEmMemoriaHelper.Paginar([.. Ordenar(filtrados, consulta)], filtro, ToListagem);
    }

    public async Task<ResultadoDetalheResponse> ObterAsync(Guid simuladoId, Guid alunoId, CancellationToken ct)
    {
        var (simulado, participante) = await participantes.CarregarAlunoAsync(simuladoId, alunoId, ct);
        var resultado = participante.Resultado;
        var cartao = (await leitura.CartoesValidosAsync(simulado.Id, participante.Aluno.Id, ct))
            .FirstOrDefault();

        return new ResultadoDetalheResponse(
            new AlunoDoResultadoResponse(participante.Aluno.PublicId, participante.Aluno.Nome, participante.Aluno.Matricula),
            participante.TurmaNome,
            participante.UnidadeNome,
            resultado?.Situacao ?? SituacaoResultado.SemCartao,
            resultado?.Motivo,
            resultado?.Nota,
            resultado?.NotaMaxima,
            resultado?.Acertos,
            resultado?.Erros,
            resultado?.Brancos,
            resultado?.Rasuras,
            resultado?.Anuladas,
            resultado?.CartaoPublicId,
            [.. (cartao?.Flags ?? []).Where(f => f.Marcada == true).Select(f => f.Nome).Order(StringComparer.Ordinal)],
            resultado.DisciplinasToResponse(),
            [.. (resultado?.Questoes ?? []).OrderBy(q => q.Numero).Select(q => q.ToResponse())],
            resultado?.CalculadoEm);
    }

    public async Task<ResumoSimuladoResponse> ResumirAsync(
        Guid simuladoId, FiltroEscopoRequest filtro, CancellationToken ct)
    {
        var dados = await participantes.CarregarAsync(simuladoId, ct);
        var grupo = Filtrar(dados.Participantes, filtro.UnidadeId, filtro.TurmaId).ToList();
        var agregado = AgregadorDeResultados.Resumir([.. grupo.Select(p => p.Resultado)]);
        // Sem participante visível (rascunho, ou nenhum cartão gerado) o resumo não revela o gabarito.
        var prova = dados.Participantes.Count == 0 ? null : await avaliacoes.ProvaAsync(dados.Simulado.Id, ct);

        return new ResumoSimuladoResponse(
            agregado.Participantes,
            agregado.Corrigidos,
            agregado.NaoCorrigidos,
            agregado.Pendentes,
            agregado.SemCartao,
            agregado.Erros,
            agregado.Media,
            agregado.Menor,
            agregado.Maior,
            prova is null ? null : CorretorDeCartao.NotaMaxima(prova),
            agregado.Distribuicao,
            [.. agregado.Disciplinas.Select(d => d.ToResponse())],
            await PendenciasAsync(dados.Simulado.Id, agregado, ct),
            await pedidos.HaPendenteAsync(dados.Simulado.Id, ct),
            await QuestoesAsync(dados.Simulado, prova, grupo, ct));
    }

    public async Task<ResultadoPaginado<ResumoTurmaResponse>> ResumirTurmasAsync(
        Guid simuladoId, FiltroResumoTurmasRequest filtro, CancellationToken ct)
    {
        var dados = await participantes.CarregarAsync(simuladoId, ct);
        var consulta = ConsultaHelper.Interpretar(filtro);
        var turmas = Filtrar(dados.Participantes, filtro.UnidadeId, null)
            .GroupBy(p => p.Turma.Id)
            .Select(g => (g.First().TurmaNome, g.First().UnidadeNome, g.First().Turma.PublicId, Agregado: Agregar(g)))
            .Where(t => TextoPtBrHelper.Casa(consulta.Busca, t.TurmaNome))
            .OrderBy(t => t.TurmaNome, TextoPtBrHelper.Ordem)
            .ThenBy(t => t.UnidadeNome, TextoPtBrHelper.Ordem)
            .ThenBy(t => t.PublicId)
            .ToList();
        if (consulta.Campo == "media")
        {
            turmas = [.. PaginacaoEmMemoriaHelper.OrdenarPorValor(turmas, t => t.Agregado.Media, consulta.Decrescente)];
        }
        else if (consulta.Decrescente)
        {
            turmas.Reverse();
        }

        return PaginacaoEmMemoriaHelper.Paginar(turmas, filtro, t => new ResumoTurmaResponse(
            t.PublicId,
            t.TurmaNome,
            t.UnidadeNome,
            t.Agregado.Participantes,
            t.Agregado.Corrigidos,
            t.Agregado.Media,
            t.Agregado.Distribuicao,
            [.. t.Agregado.Disciplinas.Select(d => d.ToResponse())]));
    }

    public async Task<ResultadoPaginado<ResumoUnidadeResponse>> ResumirUnidadesAsync(
        Guid simuladoId, FiltroResumoUnidadesRequest filtro, CancellationToken ct)
    {
        var dados = await participantes.CarregarAsync(simuladoId, ct);
        var consulta = ConsultaHelper.Interpretar(filtro);
        var unidades = dados.Participantes
            .GroupBy(p => p.UnidadePublicId)
            .Select(g => (g.First().UnidadeNome, PublicId: g.Key, Agregado: Agregar(g)))
            .Where(u => TextoPtBrHelper.Casa(consulta.Busca, u.UnidadeNome))
            .OrderBy(u => u.UnidadeNome, TextoPtBrHelper.Ordem)
            .ThenBy(u => u.PublicId)
            .ToList();
        if (consulta.Campo == "media")
        {
            unidades = [.. PaginacaoEmMemoriaHelper.OrdenarPorValor(unidades, u => u.Agregado.Media, consulta.Decrescente)];
        }
        else if (consulta.Decrescente)
        {
            unidades.Reverse();
        }

        return PaginacaoEmMemoriaHelper.Paginar(unidades, filtro, u => new ResumoUnidadeResponse(
            u.PublicId,
            u.UnidadeNome,
            u.Agregado.Participantes,
            u.Agregado.Corrigidos,
            u.Agregado.Media,
            u.Agregado.Distribuicao,
            [.. u.Agregado.Disciplinas.Select(d => d.ToResponse())]));
    }

    public async Task<Guid> RecalcularAsync(Guid simuladoId, CancellationToken ct)
    {
        var simulado = await avaliacoes.SimuladoAsync(simuladoId, ct) ?? throw Erro.NaoEncontrado();
        if (contexto.UnidadeId is not null)
        {
            throw Erro.AcessoNegado("Seu acesso é restrito a uma unidade.");
        }

        if (simulado.Situacao == SituacaoSimulado.Rascunho)
        {
            throw Erro.EstadoInvalido("O simulado está em rascunho: não há o que recalcular.");
        }

        var revisao = await pendente.LerAsync(simulado.Id, ct);
        var jobId = await correcao.SolicitarAsync(simulado.Id, null, ct);
        if (revisao is { } pendencia)
        {
            await pendente.ConcluirAsync(simulado.Id, pendencia, ct);
        }

        await auditoria.RegistrarAsync(
            new EventoAuditoria(
                TiposAuditoria.Reprocessamento,
                contexto.Usuario.Id,
                contexto.Usuario.EmpresaId,
                contexto.TenantId,
                Detalhe: $"recalculo dos resultados do simulado {simulado.Codigo}"),
            ct);

        return jobId;
    }

    private static IEnumerable<Participante> Filtrar(
        IEnumerable<Participante> itens, Guid? unidadeId, Guid? turmaId)
        => itens.Where(p => (unidadeId is null || p.UnidadePublicId == unidadeId)
            && (turmaId is null || p.Turma.PublicId == turmaId));

    private static Agregado Agregar(IEnumerable<Participante> grupo)
        => AgregadorDeResultados.Resumir([.. grupo.Select(p => p.Resultado)]);

    private static IEnumerable<Participante> Ordenar(IEnumerable<Participante> itens, Consulta consulta)
    {
        var porNome = itens.OrderBy(p => p.Aluno.Nome, TextoPtBrHelper.Ordem)
            .ThenBy(p => p.Aluno.Matricula, StringComparer.Ordinal);

        return consulta.Campo switch
        {
            // A ordenação é estável: empates seguem por nome.
            "nota" => PaginacaoEmMemoriaHelper.OrdenarPorValor(porNome, p => p.Resultado?.Nota, consulta.Decrescente),
            "matricula" => consulta.Decrescente
                ? porNome.OrderByDescending(p => p.Aluno.Matricula, StringComparer.Ordinal)
                : porNome.OrderBy(p => p.Aluno.Matricula, StringComparer.Ordinal),
            _ => consulta.Decrescente ? porNome.Reverse() : porNome,
        };
    }

    private static ResultadoAlunoResponse ToListagem(Participante p) => new(
        p.Aluno.PublicId,
        p.Aluno.Matricula,
        p.Aluno.Nome,
        p.TurmaNome,
        p.Situacao,
        p.Resultado?.Motivo,
        p.Resultado?.Nota,
        p.Resultado?.NotaMaxima,
        p.Resultado?.Acertos,
        p.Resultado?.Erros,
        p.Resultado?.Brancos,
        p.Resultado?.Rasuras,
        p.Resultado?.Anuladas,
        p.Resultado?.CartaoPublicId,
        p.Resultado.DisciplinasToResponse());

    /// <summary>
    /// A porta de leitura conta o simulado inteiro. Quem é restrito a uma unidade vê só o que dá para contar
    /// pelos próprios participantes (e nenhum alerta: ele não vê cartão sem aluno identificado).
    /// </summary>
    private async Task<PendenciasDoResumoResponse> PendenciasAsync(long simuladoId, Agregado agregado, CancellationToken ct)
    {
        if (contexto.UnidadeId is not null)
        {
            return new PendenciasDoResumoResponse(agregado.Pendentes, 0, agregado.Erros);
        }

        var pendencias = await leitura.PendenciasAsync(simuladoId, null, ct);
        return new PendenciasDoResumoResponse(pendencias.EmRevisao, pendencias.AlertasAbertos, pendencias.Erros);
    }

    private async Task<IReadOnlyList<QuestaoResumoResponse>> QuestoesAsync(
        SimuladoRef simulado, ProvaRef? prova, IReadOnlyList<Participante> grupo, CancellationToken ct)
    {
        if (prova is null)
        {
            return [];
        }

        var corrigidos = grupo
            .Where(p => p.Situacao == SituacaoResultado.Corrigido)
            .Select(p => p.Aluno.Id)
            .ToList();
        var contagens = corrigidos.Count == 0
            ? []
            : (await resultados.ContarPorQuestaoAsync(simulado.Id, corrigidos, ct))
                .ToDictionary(c => (c.Numero, c.Classe), c => c.Quantidade);
        int Contar(int numero, ClasseQuestao classe) => contagens.GetValueOrDefault((numero, classe));

        return [.. prova.Questoes.OrderBy(q => q.Numero).Select(q =>
        {
            var acertos = Contar(q.Numero, ClasseQuestao.Acerto) + Contar(q.Numero, ClasseQuestao.Anulada);
            return new QuestaoResumoResponse(
                q.Numero,
                q.Disciplina,
                q.Gabarito?.ToString(),
                acertos,
                Contar(q.Numero, ClasseQuestao.Erro),
                Contar(q.Numero, ClasseQuestao.Branco),
                Contar(q.Numero, ClasseQuestao.Rasura),
                AgregadorDeResultados.Percentual(acertos, corrigidos.Count),
                q.Anulada);
        })];
    }
}
