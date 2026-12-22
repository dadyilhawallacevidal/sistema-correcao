using OmrEngine.Contracts;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Leitura.Application.Factories;
using SistemaCorrecao.Leitura.Application.Helpers;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Templates.Contracts;
using System.Diagnostics;

namespace SistemaCorrecao.Leitura.Application.Services;

/// <summary>Resolução do QR, do aluno, do layout e da duplicidade (contrato, 4.2).</summary>
public sealed class ProcessamentoDeCartao(
    ILoteRepositorio lotes,
    ICartaoRepositorio cartoes,
    IAlertaRepositorio alertas,
    IImagensDeCartao imagens,
    ILeitorDeCartoes leitor,
    ILayoutRepository layouts,
    IArmazenamentoArquivos arquivos,
    IConsultaAvaliacoes avaliacoes,
    IParticipacaoAvaliacoes participacao,
    IConsultaCadastros cadastros,
    IConsultaTemplates templates,
    ICorrecao correcao,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    AcessoALeitura acesso,
    IClienteAtual cliente) : IProcessamentoDeCartao
{
    /// <summary>Texto do motor 0.2.0 para o QR não decodificado.</summary>
    private const string AvisoDeQrAusente = "Não foi possível decodificar o QR Code.";

    public async Task ProcessarAsync(Cartao cartao, CancellationToken ct)
    {
        if (await ManterSeForaDeAplicacaoAsync(cartao, ct))
        {
            return;
        }

        var pagina = await arquivos.LerBytesAsync(cartao.ImagemPagina, ct)
            ?? throw new FalhaPermanenteException("A imagem da página não foi encontrada.");

        var resolucao = cartao.IdentificacaoManual
            ? await ResolverManualAsync(cartao, pagina, ct)
            : await ResolverPeloQrAsync(cartao, pagina, ct);

        await GravarAsync(cartao, pagina, resolucao, ct);
    }

    public async Task<bool> ManterSeForaDeAplicacaoAsync(Cartao cartao, CancellationToken ct)
    {
        if (cartao.AlunoId is null
            || await acesso.SimuladoAsync(cartao.SimuladoId, ct) is not { } simulado
            || simulado.Situacao == SituacaoSimulado.EmAplicacao)
        {
            return false;
        }

        var aberto = await alertas.AbertoDoCartaoAsync(cartao.Id, ct);
        var estado = cartao.AlunoValidoId is not null ? await EstadoDoCartaoHelper.PelaLeituraAsync(cartoes, cartao, ct)
            : aberto?.Motivo == MotivosDeAlerta.CartaoJaRecebido ? EstadoCartao.Duplicado
            : EstadoCartao.Erro;
        cartao.ManterEstado(estado, "O simulado não está em aplicação.");
        if (aberto is null)
        {
            alertas.Adicionar(new Alerta(cartao.TenantId, cartao.Id, MotivosDeAlerta.SimuladoForaDeAplicacao));
        }

        await unidadeDeTrabalho.SalvarAsync(ct);
        return true;
    }

    private async Task<Resolucao> ResolverManualAsync(Cartao cartao, byte[] pagina, CancellationToken ct)
    {
        var simulado = await acesso.SimuladoAsync(cartao.SimuladoId, ct)
            ?? throw new FalhaPermanenteException("Simulado não encontrado.");
        var lida = await LerComProvaAsync(await ProvaAsync(simulado.Id, ct), pagina, ct);

        return new Resolucao(
            new Identificacao(
                cartao.QrConteudo ?? lida.Leitura.QrCode,
                simulado.Id,
                lida.TemplateId,
                cartao.AlunoId,
                cartao.TurmaId,
                cartao.UnidadeId),
            lida);
    }

    private async Task<Resolucao> ResolverPeloQrAsync(Cartao cartao, byte[] pagina, CancellationToken ct)
    {
        var lote = await lotes.ObterPorIdAsync(cartao.LoteId, ct)
            ?? throw new FalhaPermanenteException("Lote não encontrado.");
        var qr = imagens.LerQr(pagina);
        LeituraFeita? lida = null;

        // Sem QR na página: o motor, já alinhado ao layout da prova do lote, ainda pode achá-lo.
        if (qr is null && await acesso.SimuladoAsync(lote.SimuladoId, ct) is { Situacao: SituacaoSimulado.EmAplicacao } doLote
            && await avaliacoes.ProvaAsync(doLote.Id, ct) is { } provaDoLote)
        {
            lida = await LerComProvaAsync(provaDoLote, pagina, ct);
            qr = lida.Leitura.QrCode;
        }

        var semAluno = new Identificacao(qr, lote.SimuladoId, lida?.TemplateId);
        Resolucao Recusar(string motivo) => new(semAluno, lida, motivo);

        if (QrDoCartao.Interpretar(qr) is not { } dados)
        {
            return Recusar(qr is null ? MotivosDeAlerta.NaoDecodificado : MotivosDeAlerta.FormatoInvalido);
        }

        if (await avaliacoes.SimuladoPorCodigoAsync(dados.Simulado, ct) is not { } simulado)
        {
            return Recusar(MotivosDeAlerta.SimuladoDesconhecido);
        }

        if (lote.SimuladoId is { } exigido && exigido != simulado.Id)
        {
            return Recusar(MotivosDeAlerta.SimuladoDiferenteDoLote);
        }

        if (simulado.Situacao != SituacaoSimulado.EmAplicacao)
        {
            return Recusar(MotivosDeAlerta.SimuladoForaDeAplicacao);
        }

        semAluno = semAluno with { SimuladoId = simulado.Id };
        if (await templates.TemplatePorCodigoQrAsync(dados.Template, ct) is not { } template)
        {
            return Recusar(MotivosDeAlerta.TemplateDesconhecido);
        }

        if (template.Tipo != TipoTemplate.Prova)
        {
            return Recusar(MotivosDeAlerta.TipoNaoSuportado);
        }

        var prova = await ProvaAsync(simulado.Id, ct);
        if (template.Id != prova.TemplateId)
        {
            return Recusar(MotivosDeAlerta.DiferenteDaProva);
        }

        lida ??= await LerComProvaAsync(prova, pagina, ct);
        semAluno = semAluno with { TemplateId = template.Id };
        if (await cadastros.AlunoPorMatriculaAsync(dados.Matricula, ct) is not { } aluno)
        {
            return new Resolucao(semAluno, lida, MotivosDeAlerta.MatriculaInexistente, dados.Matricula);
        }

        // Quem já é participante mantém a fotografia; quem não é entra com a turma do QR ou a atual.
        var turma = await cadastros.TurmaPorCodigoAsync(dados.Turma, ct)
            ?? (await cadastros.TurmasPorIdAsync([aluno.TurmaId], ct)).FirstOrDefault()
            ?? throw new FalhaPermanenteException("Turma do aluno não encontrada.");
        var participante = await participacao.GarantirParticipanteAsync(
            simulado.Id, aluno.Id, turma.Id, turma.UnidadeId, ct);

        return new Resolucao(
            semAluno with { AlunoId = aluno.Id, TurmaId = participante.TurmaId, UnidadeId = participante.UnidadeId }, lida);
    }

    private async Task<ProvaRef> ProvaAsync(long simuladoId, CancellationToken ct)
        => await avaliacoes.ProvaAsync(simuladoId, ct) ?? throw new FalhaPermanenteException("O simulado não tem prova.");

    private async Task<LeituraFeita> LerComProvaAsync(ProvaRef prova, byte[] pagina, CancellationToken ct)
    {
        var layoutId = prova.LayoutId;
        if (layoutId is null)
        {
            var publicado = (await templates.TemplatePorIdAsync(prova.TemplateId, ct))?.LayoutPublicadoId
                ?? throw new FalhaPermanenteException("O template da prova não tem layout publicado.");
            layoutId = await participacao.FixarLayoutAsync(prova.SimuladoId, publicado, ct);
        }

        var versao = await templates.LayoutAsync(layoutId.Value, ct)
            ?? throw new FalhaPermanenteException("O layout da prova não foi encontrado.");
        var calibracao = await templates.CalibracaoAtualAsync(prova.TemplateId, ct);
        var layout = layouts.Carregar(versao.Chave);
        if (layout.Questoes.Count != prova.QtdQuestoes)
        {
            throw new FalhaPermanenteException("O layout não tem a quantidade de questões da prova.");
        }

        var relogio = Stopwatch.StartNew();
        var leitura = await leitor.LerAsync(pagina, layout, CalibracaoHelper.ParaOpcoes(calibracao), ct);

        return new LeituraFeita(
            prova.TemplateId, versao, calibracao, layout, leitura, (int)relogio.ElapsedMilliseconds);
    }

    private async Task GravarAsync(Cartao cartao, byte[] pagina, Resolucao resolucao, CancellationToken ct)
    {
        var (identificacao, lida, motivo, matriculaLida) = resolucao;
        var anterior = (cartao.SimuladoId, cartao.AlunoValidoId);
        string? alinhada = null;
        if (lida?.Leitura.Alinhamento is not null)
        {
            alinhada = CartaoFactory.ChaveAlinhada((await cliente.ObterAsync(ct)).PublicId, cartao);
            await arquivos.SalvarAsync(alinhada, leitor.Alinhar(pagina, lida.Layout, lida.Leitura), ct);
        }

        var estado = await unidadeDeTrabalho.EmTransacaoAsync(
            async () =>
            {
                Cartao? valido = null;
                if (motivo is null)
                {
                    var (simulado, aluno) = (identificacao.SimuladoId!.Value, identificacao.AlunoId!.Value);
                    await cartoes.BloquearAlunoAsync(simulado, aluno, ct);
                    valido = await cartoes.ObterValidoAsync(simulado, aluno, ct);
                    valido = valido?.Id == cartao.Id ? null : valido;
                }

                var leitura = lida is null ? null : await GravarLeituraAsync(cartao, lida, ct);
                var (respostas, flags) = await AtualizarEfetivasAsync(cartao, leitura, ct);
                var novoEstado = motivo is not null ? EstadoCartao.NaoIdentificado
                    : valido is not null ? EstadoCartao.Duplicado
                    : RegrasDeLeitura.EstadoAposLeitura(
                        respostas.TemPendencia(flags),
                        RequerRevisao(lida!.Leitura),
                        cartao.Confirmado);

                cartao.ConcluirLeitura(
                    identificacao,
                    novoEstado,
                    motivo is null && valido is null ? identificacao.AlunoId : null,
                    leitura?.Leitura.Id ?? cartao.LeituraAtualId,
                    alinhada ?? cartao.ImagemAlinhada);
                await unidadeDeTrabalho.SalvarAsync(ct);

                await AtualizarAlertaAsync(
                    cartao, motivo ?? (valido is null ? null : MotivosDeAlerta.CartaoJaRecebido), matriculaLida, valido?.Id, ct);
                return novoEstado;
            },
            ct);

        await PedirCorrecaoAsync(cartao, estado, anterior, ct);
    }

    /// <summary>
    /// A regra do motor, menos o QR ausente (aqui ele já foi resolvido: sem ele o cartão vira alerta, e só
    /// chega a valer se uma pessoa o identificar), mais o quadro contraditório (RN-09).
    /// </summary>
    private static bool RequerRevisao(LeituraCartao leitura)
        => (leitura with
        {
            QrCode = leitura.QrCode ?? string.Empty,
            Avisos = [.. leitura.Avisos.Where(a => a != AvisoDeQrAusente)],
        }).RequerRevisao
            || RegrasDeLeitura.FlagsContraditorias([.. leitura.Flags.Values]);

    private async Task<LeituraCompleta> GravarLeituraAsync(Cartao cartao, LeituraFeita lida, CancellationToken ct)
    {
        var alinhamento = lida.Leitura.Alinhamento;
        var registro = new LeituraOmr(cartao.TenantId, cartao.Id, await cartoes.ProximaSequenciaAsync(cartao.Id, ct))
        {
            VersaoMotor = leitor.VersaoDoMotor,
            LayoutVersaoId = lida.Versao.Id,
            VersaoLayout = lida.Versao.Versao,
            CalibracaoId = lida.Calibracao.Id,
            VersaoCalibracao = lida.Calibracao.Versao,
            RequerRevisao = RequerRevisao(lida.Leitura),
            Confianca = LeituraFactory.Fracao(lida.Leitura.Confianca),
            ConfiancaAlinhamento = LeituraFactory.Fracao(lida.Leitura.ConfiancaRegistro),
            AlinhamentoA = alinhamento?.A ?? 1,
            AlinhamentoB = alinhamento?.B ?? 0,
            AlinhamentoTx = alinhamento?.Tx ?? 0,
            AlinhamentoC = alinhamento?.C ?? 0,
            AlinhamentoD = alinhamento?.D ?? 1,
            AlinhamentoTy = alinhamento?.Ty ?? 0,
            LidaEm = DateTime.UtcNow,
            DuracaoMs = lida.DuracaoMs,
        };

        var completa = LeituraFactory.Create(registro, lida.Leitura);
        await cartoes.AdicionarLeituraAsync(completa, ct);
        return completa;
    }

    /// <summary>Passa a leitura para as respostas efetivas, sem tocar no que uma pessoa decidiu.</summary>
    private async Task<(IReadOnlyList<CartaoResposta>, IReadOnlyList<CartaoFlag>)> AtualizarEfetivasAsync(
        Cartao cartao, LeituraCompleta? leitura, CancellationToken ct)
    {
        var respostas = (await cartoes.RespostasAsync([cartao.Id], ct)).ToDictionary(r => r.Numero);
        var flags = (await cartoes.FlagsAsync([cartao.Id], ct)).ToDictionary(f => f.Nome, StringComparer.Ordinal);
        if (leitura is null)
        {
            return ([.. respostas.Values], [.. flags.Values]);
        }

        foreach (var questao in leitura.Questoes)
        {
            if (!respostas.TryGetValue(questao.Numero, out var resposta))
            {
                respostas[questao.Numero] = resposta = new CartaoResposta(cartao.TenantId, cartao.Id, questao.Numero);
                cartoes.Adicionar(resposta);
            }

            var (valor, letra) = RegrasDeLeitura.DoMotor(
                questao.Classificacao, leitura.Marcas.Where(m => m.Numero == questao.Numero).Select(m => m.ToRegra()));
            resposta.LidaPeloMotor(valor, letra);
        }

        foreach (var lida in leitura.Flags)
        {
            if (!flags.TryGetValue(lida.Nome, out var flag))
            {
                flags[lida.Nome] = flag = new CartaoFlag(cartao.TenantId, cartao.Id, lida.Nome);
                cartoes.Adicionar(flag);
            }

            flag.LidaPeloMotor(lida.Duvidosa ? null : lida.Marcada);
        }

        // Outro layout: o que não existe nele sai.
        foreach (var numero in respostas.Keys.Except(leitura.Questoes.Select(q => q.Numero)).ToList())
        {
            cartoes.Remover(respostas[numero]);
            respostas.Remove(numero);
        }

        foreach (var nome in flags.Keys.Except(leitura.Flags.Select(f => f.Nome), StringComparer.Ordinal).ToList())
        {
            cartoes.Remover(flags[nome]);
            flags.Remove(nome);
        }

        return ([.. respostas.Values], [.. flags.Values]);
    }

    private async Task AtualizarAlertaAsync(
        Cartao cartao, string? motivo, string? matriculaLida, long? cartaoValidoId, CancellationToken ct)
    {
        var aberto = await alertas.AbertoDoCartaoAsync(cartao.Id, ct);
        if (aberto is not null)
        {
            if (aberto.Motivo == motivo && aberto.MatriculaLida == matriculaLida && aberto.CartaoValidoId == cartaoValidoId)
            {
                return;
            }

            // Fecha antes de abrir outro: só um alerta aberto por cartão.
            aberto.Resolver(acesso.Usuario, DateTime.UtcNow);
            await unidadeDeTrabalho.SalvarAsync(ct);
        }

        if (motivo is not null)
        {
            alertas.Adicionar(new Alerta(cartao.TenantId, cartao.Id, motivo, matriculaLida, cartaoValidoId));
            await unidadeDeTrabalho.SalvarAsync(ct);
        }
    }

    private async Task PedirCorrecaoAsync(
        Cartao cartao, EstadoCartao estado, (long? Simulado, long? Aluno) anterior, CancellationToken ct)
    {
        var alvos = new HashSet<(long, long)>();
        // Em revisão também vale: o resultado passa a Pendente, em vez de o aluno parecer sem cartão.
        if (estado is EstadoCartao.Lido or EstadoCartao.Revisado or EstadoCartao.RequerRevisao)
        {
            alvos.Add((cartao.SimuladoId!.Value, cartao.AlunoId!.Value));
        }

        // Valia antes: a nota dele pode ter mudado.
        if (anterior is { Simulado: { } simulado, Aluno: { } aluno })
        {
            alvos.Add((simulado, aluno));
        }

        foreach (var (simuladoId, alunoId) in alvos)
        {
            await correcao.SolicitarAsync(simuladoId, alunoId, ct);
        }
    }

    private sealed record LeituraFeita(
        long TemplateId,
        LayoutRef Versao,
        CalibracaoRef Calibracao,
        TemplateLayout Layout,
        LeituraCartao Leitura,
        int DuracaoMs);

    /// <param name="Identificacao">O que se sabe do cartão.</param>
    /// <param name="Leitura">Nula quando não houve como escolher o layout.</param>
    /// <param name="Motivo">Alerta que deixa o cartão sem identificação.</param>
    /// <param name="MatriculaLida">Só quando a matrícula do QR não existe.</param>
    private sealed record Resolucao(
        Identificacao Identificacao, LeituraFeita? Leitura, string? Motivo = null, string? MatriculaLida = null);
}
