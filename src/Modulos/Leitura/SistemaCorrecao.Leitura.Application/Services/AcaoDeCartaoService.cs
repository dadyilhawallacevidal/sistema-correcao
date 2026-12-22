using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Application.Factories;
using SistemaCorrecao.Leitura.Application.Helpers;
using SistemaCorrecao.Leitura.Application.Jobs;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Leitura.Application.Services;

/// <summary>Identificar, descartar, trocar o cartão válido e reler um cartão.</summary>
public sealed class AcaoDeCartaoService(
    ICartaoRepositorio cartoes,
    IAlertaRepositorio alertas,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IFilaJobs fila,
    IConsultaAvaliacoes avaliacoes,
    IParticipacaoAvaliacoes participacao,
    IConsultaCadastros cadastros,
    ICorrecao correcao,
    AcessoALeitura acesso) : IAcaoDeCartaoService
{
    public async Task<CartaoAceito> IdentificarAsync(Guid id, IdentificarRequest request, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAbertoAsync(id, ct);
        cartao.ExigirVersao(request.Versao!.Value);
        var alerta = await alertas.AbertoDoCartaoAsync(cartao.Id, ct);
        if (alerta is not null && MotivosDeAlerta.SoDescarte(alerta.Motivo))
        {
            throw Erro.EstadoInvalido("Este cartão não serve para a prova: descarte-o.");
        }

        cartao.ExigirIdentificavel();
        var (simulado, aluno, turma) = await DestinoAsync(request, ct);
        var participante = await participacao.GarantirParticipanteAsync(
            simulado.Id, aluno.Id, turma.Id, turma.UnidadeId, ct);
        ExigirDaUnidade(participante.UnidadeId);

        var anterior = (cartao.SimuladoId, cartao.AlunoValidoId);
        cartao.Identificar(simulado.Id, aluno.Id, participante.TurmaId, participante.UnidadeId);
        alerta?.Resolver(acesso.Usuario, DateTime.UtcNow);
        cartoes.Adicionar(RevisaoFactory.Create(
            cartao, AcaoRevisao.Identificar, acesso.Usuario, novo: aluno.PublicId.ToString()));
        await unidadeDeTrabalho.SalvarAsync(ct);

        // A correção de quem perdeu o cartão vai antes: vale mesmo que a releitura não entre na fila.
        var jobId = await EnfileirarAsync(
            cartao,
            async () =>
            {
                await CorrigirAsync(anterior.SimuladoId, anterior.AlunoValidoId, ct);
                return await LerAsync(cartao, ct);
            });
        await acesso.AuditarAsync(TiposAuditoria.IdentificacaoManual, $"cartao={cartao.PublicId}", ct);

        return new CartaoAceito(cartao.Estado, cartao.Versao, jobId);
    }

    public async Task<CartaoDescartado> DescartarAsync(Guid id, DescartarRequest request, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAbertoAsync(id, ct);
        cartao.ExigirVersao(request.Versao!.Value);

        var anterior = (cartao.SimuladoId, cartao.AlunoValidoId);
        cartao.Descartar();
        (await alertas.AbertoDoCartaoAsync(cartao.Id, ct))?.Descartar(acesso.Usuario, DateTime.UtcNow);
        cartoes.Adicionar(RevisaoFactory.Create(cartao, AcaoRevisao.Descartar, acesso.Usuario, motivo: request.Motivo));
        await unidadeDeTrabalho.SalvarAsync(ct);

        await CorrigirAsync(anterior.SimuladoId, anterior.AlunoValidoId, ct);
        await acesso.AuditarAsync(TiposAuditoria.DescarteDeCartao, $"cartao={cartao.PublicId}", ct);

        return new CartaoDescartado(cartao.Estado, cartao.Versao);
    }

    public async Task<TornarValidoResposta> TornarValidoAsync(Guid id, VersaoRequest request, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAbertoAsync(id, ct);
        cartao.ExigirVersao(request.Versao!.Value);
        if (cartao is not { Estado: EstadoCartao.Duplicado, SimuladoId: { } simulado, AlunoId: { } aluno })
        {
            throw Erro.EstadoInvalido("Só um cartão duplicado pode passar a valer.");
        }

        var substituido = await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                await cartoes.BloquearAlunoAsync(simulado, aluno, ct);
                var valido = await cartoes.ObterValidoAsync(simulado, aluno, ct);
                if (valido is not null)
                {
                    valido.PerderValidade();
                    (await alertas.AbertoDoCartaoAsync(valido.Id, ct))?.Resolver(acesso.Usuario, DateTime.UtcNow);
                    // Solta a chave do aluno antes de o outro cartão pegá-la.
                    await unidadeDeTrabalho.SalvarAsync(ct);
                    alertas.Adicionar(AlertaFactory.CreateDuplicado(valido, cartao.Id));
                }

                (await alertas.AbertoDoCartaoAsync(cartao.Id, ct))?.Resolver(acesso.Usuario, DateTime.UtcNow);
                cartao.TornarValido(await EstadoDoCartaoHelper.PelaLeituraAsync(cartoes, cartao, ct));
                cartoes.Adicionar(RevisaoFactory.Create(cartao, AcaoRevisao.TornarValido, acesso.Usuario));
                await unidadeDeTrabalho.SalvarAsync(ct);
                return valido;
            },
            ct);

        var jobId = await correcao.SolicitarAsync(simulado, aluno, ct);
        await acesso.AuditarAsync(
            TiposAuditoria.TrocaDeCartaoValido,
            $"cartao={cartao.PublicId}; substituido={substituido?.PublicId}",
            ct);

        return new TornarValidoResposta(cartao.Estado, cartao.Versao, substituido?.PublicId, jobId);
    }

    public async Task<CartaoReprocessado> ReprocessarAsync(
        Guid id, ReprocessarCartaoRequest request, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAbertoAsync(id, ct);
        cartao.Reprocessar();
        cartoes.Adicionar(RevisaoFactory.Create(cartao, AcaoRevisao.Reprocessar, acesso.Usuario, motivo: request.Motivo));
        await unidadeDeTrabalho.SalvarAsync(ct);

        var jobId = await EnfileirarAsync(cartao, () => LerAsync(cartao, ct));
        await acesso.AuditarAsync(TiposAuditoria.Reprocessamento, $"cartao={cartao.PublicId}", ct);

        return new CartaoReprocessado(cartao.Estado, jobId);
    }

    private async Task<(SimuladoRef, AlunoRef, TurmaRef)> DestinoAsync(IdentificarRequest request, CancellationToken ct)
    {
        var simulado = await avaliacoes.SimuladoAsync(request.SimuladoId!.Value, ct)
            ?? throw Erro.Validacao("simuladoId", "Simulado não encontrado.");
        AcessoALeitura.ExigirEmAplicacao(simulado);
        var aluno = await cadastros.AlunoAsync(request.AlunoId!.Value, ct) ?? throw AlunoDesconhecido();
        var turma = (await cadastros.TurmasPorIdAsync([aluno.TurmaId], ct)).FirstOrDefault() ?? throw AlunoDesconhecido();
        ExigirDaUnidade(turma.UnidadeId);

        return (simulado, aluno, turma);
    }

    private void ExigirDaUnidade(long unidadeId)
    {
        if (acesso.Unidade is { } minha && minha != unidadeId)
        {
            throw AlunoDesconhecido();
        }
    }

    private static ErroAplicacaoException AlunoDesconhecido() => Erro.Validacao("alunoId", "Aluno não encontrado.");

    /// <summary>Só depois do commit; sem o job, o cartão sai da fila para <c>Erro</c> e pode ser reprocessado.</summary>
    private async Task<Guid> EnfileirarAsync(Cartao cartao, Func<Task<Guid>> enfileirar)
    {
        try
        {
            return await enfileirar();
        }
        catch
        {
            cartao.Falhar("A leitura não foi agendada.");
            await unidadeDeTrabalho.SalvarAsync(CancellationToken.None);
            throw;
        }
    }

    private Task<Guid> LerAsync(Cartao cartao, CancellationToken ct)
        => fila.EnfileirarAsync(
            new NovoJob<ParametrosLerCartao>(
                TipoJob.LerCartao, ReferenciasDeJob.Cartao, cartao.PublicId, ParametrosLerCartao.De(cartao)),
            ct);

    /// <summary>O aluno perdeu o cartão que valia: a nota dele muda.</summary>
    private async Task CorrigirAsync(long? simuladoId, long? alunoId, CancellationToken ct)
    {
        if (simuladoId is { } simulado && alunoId is { } aluno)
        {
            await correcao.SolicitarAsync(simulado, aluno, ct);
        }
    }
}
