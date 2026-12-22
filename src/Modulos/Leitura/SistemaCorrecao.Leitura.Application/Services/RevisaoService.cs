using SistemaCorrecao.Compartilhado.Auditoria;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Leitura.Application.Factories;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Leitura.Application.Services;

public sealed class RevisaoService(
    ICartaoRepositorio cartoes,
    ILoteRepositorio lotes,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    ICorrecao correcao,
    AcessoALeitura acesso) : IRevisaoService
{
    public async Task<ProximoDaRevisao?> ProximoAsync(FiltroDeRevisaoRequest filtro, CancellationToken ct)
    {
        _ = acesso.Tenant;
        var fila = new FiltroDeCartoes(
            LoteId: filtro.LoteId is { } lote
                ? (await lotes.ObterAsync(lote, null, null, ct))?.Id ?? AcessoALeitura.Nenhum
                : null,
            SimuladoId: await acesso.FiltroDeSimuladoAsync(filtro.SimuladoId, ct),
            UnidadeId: await acesso.FiltroDeUnidadeAsync(filtro.UnidadeId, ct),
            TurmaId: await acesso.FiltroDeTurmaAsync(filtro.TurmaId, ct),
            Estado: EstadoCartao.RequerRevisao,
            UnidadeDoUsuario: acesso.Unidade);

        return await cartoes.PrimeiroAsync(fila, filtro.DepoisDe ?? 0, ct) is { } cartao
            ? new ProximoDaRevisao(cartao.PublicId, cartao.Numero, await cartoes.ContarAsync(fila, ct))
            : null;
    }

    public async Task<DecisaoResposta> DecidirAsync(Guid id, int numero, DecisaoRequest request, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAbertoAsync(id, ct);
        cartao.ExigirVersao(request.Versao!.Value);
        cartao.ExigirRevisavel();

        var respostas = await cartoes.RespostasAsync([cartao.Id], ct);
        var resposta = respostas.FirstOrDefault(r => r.Numero == numero) ?? throw Erro.NaoEncontrado();
        var marcas = await MarcasAsync(cartao, numero, ct);
        var (valor, letra) = Decisao(request, marcas);

        var anterior = resposta.Valor;
        resposta.Decidir(valor, letra, acesso.Usuario, DateTime.UtcNow);
        cartoes.Adicionar(RevisaoFactory.Create(
            cartao, Acao(request.Acao!.Value), acesso.Usuario, numero, anterior: anterior, novo: resposta.Valor));
        cartao.RegistrarDecisao();
        await unidadeDeTrabalho.SalvarAsync(ct);

        var jobId = await RecalcularAsync(cartao, ct);
        await acesso.AuditarAsync(
            TiposAuditoria.DecisaoDeRevisao, $"cartao={cartao.PublicId}; questao={numero}", ct);

        return new DecisaoResposta(
            numero,
            resposta.Resposta,
            resposta.Letra,
            resposta.Origem,
            cartao.Versao,
            respostas.QuestoesPendentes(),
            jobId);
    }

    public async Task<FlagsResposta> DecidirFlagsAsync(Guid id, FlagsRequest request, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAbertoAsync(id, ct);
        cartao.ExigirVersao(request.Versao!.Value);
        cartao.ExigirRevisavel();

        var flags = (await cartoes.FlagsAsync([cartao.Id], ct)).ToDictionary(f => f.Nome, StringComparer.Ordinal);
        var desconhecidas = request.Flags!.Keys.Where(n => !flags.ContainsKey(n)).ToList();
        if (desconhecidas.Count > 0)
        {
            throw Erro.Validacao("flags", $"O cartão não tem o campo {string.Join(", ", desconhecidas.Take(5))}.");
        }

        foreach (var (nome, marcada) in request.Flags)
        {
            var flag = flags[nome];
            var anterior = flag.Marcada?.ToString();
            flag.Decidir(marcada, acesso.Usuario, DateTime.UtcNow);
            cartoes.Adicionar(RevisaoFactory.Create(
                cartao, AcaoRevisao.Flag, acesso.Usuario, flag: nome, anterior: anterior, novo: marcada.ToString()));
        }

        cartao.RegistrarDecisao();
        await unidadeDeTrabalho.SalvarAsync(ct);

        var jobId = await RecalcularAsync(cartao, ct);
        await acesso.AuditarAsync(TiposAuditoria.DecisaoDeRevisao, $"cartao={cartao.PublicId}; quadro", ct);

        return new FlagsResposta(
            [.. flags.Values.OrderBy(f => f.Nome, StringComparer.Ordinal).Select(f => new FlagDecidida(f.Nome, f.Marcada))],
            cartao.Versao,
            jobId);
    }

    public async Task<CartaoAceito> ConfirmarAsync(Guid id, VersaoRequest request, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAbertoAsync(id, ct);
        cartao.ExigirVersao(request.Versao!.Value);

        var respostas = await cartoes.RespostasAsync([cartao.Id], ct);
        var flags = await cartoes.FlagsAsync([cartao.Id], ct);
        cartao.Confirmar(respostas.TemPendencia(flags));
        cartoes.Adicionar(RevisaoFactory.Create(cartao, AcaoRevisao.Confirmar, acesso.Usuario));
        await unidadeDeTrabalho.SalvarAsync(ct);

        var jobId = await RecalcularAsync(cartao, ct);
        await acesso.AuditarAsync(TiposAuditoria.DecisaoDeRevisao, $"cartao={cartao.PublicId}; confirmado", ct);

        return new CartaoAceito(cartao.Estado, cartao.Versao, jobId);
    }

    private async Task<IReadOnlyList<MarcaLida>> MarcasAsync(Cartao cartao, int numero, CancellationToken ct)
        => cartao.LeituraAtualId is { } id && await cartoes.LeituraAsync(id, ct) is { } leitura
            ? [.. leitura.Marcas.Where(m => m.Numero == numero)]
            : [];

    private static (TipoResposta, char?) Decisao(DecisaoRequest request, IReadOnlyList<MarcaLida> marcas)
    {
        switch (request.Acao!.Value)
        {
            case AcaoDecisao.Aceitar:
                return RegrasDeLeitura.Sugestao(marcas.Select(m => m.ToRegra()));
            case AcaoDecisao.Branco:
                return (TipoResposta.Branco, null);
            case AcaoDecisao.Multipla:
                return (TipoResposta.Multipla, null);
            default:
                var letra = char.ToUpperInvariant(request.Letra![0]);
                return marcas.Any(m => m.Letra == letra)
                    ? (TipoResposta.Letra, letra)
                    : throw Erro.Validacao("letra", "A questão não tem essa alternativa.");
        }
    }

    private static AcaoRevisao Acao(AcaoDecisao acao) => acao switch
    {
        AcaoDecisao.Aceitar => AcaoRevisao.Aceitar,
        AcaoDecisao.Branco => AcaoRevisao.Branco,
        AcaoDecisao.Multipla => AcaoRevisao.Multipla,
        _ => AcaoRevisao.Corrigir,
    };

    /// <summary>Só o que já entra no resultado é recalculado; pendente ainda espera a confirmação.</summary>
    private async Task<Guid?> RecalcularAsync(Cartao cartao, CancellationToken ct)
        => cartao is { Estado: EstadoCartao.Lido or EstadoCartao.Revisado, SimuladoId: { } simulado, AlunoId: { } aluno }
            ? await correcao.SolicitarAsync(simulado, aluno, ct)
            : null;
}
