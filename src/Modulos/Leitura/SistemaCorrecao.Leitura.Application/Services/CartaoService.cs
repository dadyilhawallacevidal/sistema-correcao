using OmrEngine.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Leitura.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Leitura.Application.Helpers;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Leitura.Application.Services;

public sealed class CartaoService(
    ICartaoRepositorio cartoes,
    ILoteRepositorio lotes,
    IAlertaRepositorio alertas,
    IImagensDeCartao imagens,
    IArmazenamentoArquivos arquivos,
    ILayoutRepository layouts,
    IConsultaCadastros cadastros,
    IConsultaTemplates templates,
    AlertaService telaDeAlertas,
    AcessoALeitura acesso) : ICartaoService
{
    private const int AmpliacaoDoRecorte = 2;
    private const double MargemDoRecorte = 2;

    public async Task<ResultadoPaginado<CartaoItem>> ListarAsync(FiltroDeCartoesRequest filtro, CancellationToken ct)
    {
        _ = acesso.Tenant;
        var consulta = ConsultaHelper.Interpretar(filtro, "numero");
        var pagina = await cartoes.ListarAsync(
            consulta,
            new FiltroDeCartoes(
                LoteId: filtro.LoteId is { } lote
                    ? (await lotes.ObterAsync(lote, null, null, ct))?.Id ?? AcessoALeitura.Nenhum
                    : null,
                SimuladoId: await acesso.FiltroDeSimuladoAsync(filtro.SimuladoId, ct),
                UnidadeId: await acesso.FiltroDeUnidadeAsync(filtro.UnidadeId, ct),
                TurmaId: await acesso.FiltroDeTurmaAsync(filtro.TurmaId, ct),
                Estado: filtro.Estado,
                UnidadeDoUsuario: acesso.Unidade,
                Busca: await BuscaAsync(consulta.Busca, ct)),
            ct);

        var ids = pagina.Itens.Select(c => c.Id).ToList();
        var codigos = (await lotes.PorIdAsync([.. pagina.Itens.Select(c => c.LoteId).Distinct()], ct))
            .ToDictionary(l => l.Id, l => l.Codigo);
        var alunos = (await cadastros.AlunosPorIdAsync(
                [.. pagina.Itens.Select(c => c.AlunoId).OfType<long>().Distinct()], ct))
            .ToDictionary(a => a.Id);
        var turmas = (await cadastros.TurmasPorIdAsync(
                [.. pagina.Itens.Select(c => c.TurmaId).OfType<long>().Distinct()], ct))
            .ToDictionary(t => t.Id);
        var respostas = (await cartoes.RespostasAsync(ids, ct)).ToLookup(r => r.CartaoId);
        var flags = (await cartoes.FlagsAsync(ids, ct)).ToLookup(f => f.CartaoId);

        return new ResultadoPaginado<CartaoItem>(
            [
                .. pagina.Itens.Select(c => c.ToItem(
                    codigos[c.LoteId],
                    c.AlunoId is { } a ? alunos.GetValueOrDefault(a) : null,
                    c.TurmaId is { } t ? turmas.GetValueOrDefault(t) : null,
                    respostas[c.Id],
                    flags[c.Id])),
            ],
            pagina.Total,
            filtro.Pagina,
            filtro.Tamanho);
    }

    public async Task<CartaoDetalhe> ObterAsync(Guid id, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAsync(id, ct);
        var leitura = cartao.LeituraAtualId is { } l ? await cartoes.LeituraAsync(l, ct) : null;
        var layout = leitura is null ? null : await LayoutAsync(leitura.Leitura.LayoutVersaoId, ct);
        var respostas = (await cartoes.RespostasAsync([cartao.Id], ct)).ToDictionary(r => r.Numero);
        var flags = await cartoes.FlagsAsync([cartao.Id], ct);
        var simulado = await acesso.SimuladoAsync(cartao.SimuladoId, ct);
        var aluno = cartao.AlunoId is { } a ? (await cadastros.AlunosPorIdAsync([a], ct)).FirstOrDefault() : null;
        var alerta = await alertas.AbertoDoCartaoAsync(cartao.Id, ct);

        return new CartaoDetalhe(
            cartao.PublicId,
            cartao.Numero,
            cartao.Versao,
            cartao.Estado,
            simulado is null ? null : new SimuladoDoCartao(simulado.PublicId, simulado.Nome),
            aluno is null ? null : new AlunoDoCartao(aluno.PublicId, aluno.Nome, aluno.Matricula),
            cartao.QrConteudo is not null,
            leitura is null ? null : new DadosDaLeitura(
                leitura.Leitura.Confianca,
                leitura.Leitura.ConfiancaAlinhamento,
                leitura.Leitura.VersaoLayout,
                leitura.Leitura.VersaoCalibracao,
                leitura.Leitura.VersaoMotor,
                [.. leitura.Avisos.Select(x => x.Texto)]),
            Questoes(leitura, layout, respostas),
            [
                .. flags.OrderBy(f => f.Nome, StringComparer.Ordinal).Select(f => new FlagDoCartao(
                    f.Nome,
                    f.Marcada,
                    f.Marcada is null,
                    leitura?.Flags.FirstOrDefault(x => x.Nome == f.Nome)?.Preenchimento)),
            ],
            alerta is null ? null : (await telaDeAlertas.MontarAsync([new AlertaDeCartao(alerta, cartao)], ct))[0]);
    }

    public async Task<ImagemDeCartao> ImagemAsync(Guid id, TipoDeImagem tipo, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAsync(id, ct);
        var chave = tipo == TipoDeImagem.Original ? cartao.ImagemPagina : cartao.ImagemAlinhada;
        var png = (chave is null ? null : await arquivos.LerBytesAsync(chave, ct)) ?? throw Erro.NaoEncontrado();

        return new ImagemDeCartao(png, $"cartao-{cartao.Numero}.png");
    }

    public async Task<ImagemDeCartao> RecorteAsync(Guid id, int numero, CancellationToken ct)
    {
        var cartao = await acesso.CartaoAsync(id, ct);
        if (cartao.LeituraAtualId is not { } leituraId || cartao.ImagemAlinhada is not { } chave
            || await cartoes.LeituraAsync(leituraId, ct) is not { } leitura)
        {
            throw Erro.EstadoInvalido("O cartão ainda não foi lido.");
        }

        var questao = (await LayoutAsync(leitura.Leitura.LayoutVersaoId, ct))?.Questoes.FirstOrDefault(q => q.Numero == numero)
            ?? throw Erro.NaoEncontrado();
        var png = await arquivos.LerBytesAsync(chave, ct) ?? throw Erro.NaoEncontrado();
        var regiao = GeometriaHelper.Envolver([.. questao.Alternativas], MargemDoRecorte);

        return new ImagemDeCartao(
            imagens.Recortar(png, regiao, AmpliacaoDoRecorte), $"cartao-{cartao.Numero}-questao-{numero}.png");
    }

    private static IReadOnlyList<QuestaoDoCartao> Questoes(
        LeituraCompleta? leitura, TemplateLayout? layout, IReadOnlyDictionary<int, CartaoResposta> respostas)
    {
        if (leitura is null)
        {
            return [];
        }

        var marcas = leitura.Marcas.ToLookup(m => m.Numero);
        var posicoes = layout?.Questoes.ToDictionary(q => q.Numero);

        return
        [
            .. leitura.Questoes.OrderBy(q => q.Numero).Select(q => q.ToResponse(
                respostas.GetValueOrDefault(q.Numero),
                [.. marcas[q.Numero].OrderBy(m => m.Letra)],
                posicoes?.GetValueOrDefault(q.Numero))),
        ];
    }

    private async Task<TemplateLayout?> LayoutAsync(long layoutId, CancellationToken ct)
        => await templates.LayoutAsync(layoutId, ct) is { } versao ? layouts.Carregar(versao.Chave) : null;

    /// <summary>Matrícula ou nome (pelos cadastros) e, se for número, o número do cartão.</summary>
    private async Task<BuscaDeCartao?> BuscaAsync(string? termo, CancellationToken ct)
        => termo is null
            ? null
            : new BuscaDeCartao(
                long.TryParse(termo, out var numero) ? numero : null,
                [.. (await cadastros.BuscarAlunosAsync(termo, ct)).Select(a => a.Id)]);
}
