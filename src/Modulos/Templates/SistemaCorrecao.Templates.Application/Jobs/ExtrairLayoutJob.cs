using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Helpers;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Templates.Application.Helpers;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;
using System.Text;

namespace SistemaCorrecao.Templates.Application.Jobs;

public sealed record ExtrairLayoutParametros(Guid LayoutId, int MinimoAlternativas, int MinimoLinhasPorColuna);

/// <summary>
/// Extrai o layout do master (contrato, 6.4): grava <c>layout.json</c>, <c>ref.png</c>, <c>previa.png</c> e o
/// resumo. Falha do motor deixa a versão <c>Falhou</c> com a mensagem; repetir é seguro.
/// </summary>
public sealed class ExtrairLayoutJob(
    ITemplateRepositorio templates,
    IVersaoLayoutRepositorio layouts,
    IClienteAtual clientes,
    IArmazenamentoArquivos armazenamento,
    IMotorDeLayout motor,
    IUnidadeDeTrabalho unidadeDeTrabalho) : IJobComFalha<ExtrairLayoutParametros>
{
    private const int Passos = 3;

    public async Task ExecutarAsync(ExtrairLayoutParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var layout = await layouts.ObterPorPublicIdAsync(parametros.LayoutId, ct)
            ?? throw new FalhaPermanenteException("A versão de layout não existe mais.");
        if (layout.Situacao is not (SituacaoLayout.Extraindo or SituacaoLayout.Falhou))
        {
            return;
        }

        if (layout.Situacao == SituacaoLayout.Falhou)
        {
            layout.ReiniciarExtracao();
            await unidadeDeTrabalho.SalvarAsync(ct);
        }

        var template = await templates.ObterPorIdAsync(layout.TemplateId, ct)
            ?? throw new FalhaPermanenteException("O template não existe mais.");
        await contexto.DefinirTotalAsync(Passos, ct);
        var master = template.ArquivoMaster is { } chave ? await armazenamento.LerBytesAsync(chave, ct) : null;

        LayoutGerado gerado;
        try
        {
            gerado = motor.Extrair(
                master ?? throw new FalhaPermanenteException("O master não foi encontrado."),
                new PedidoDeExtracao(
                    template.CodigoQr.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    template.VersaoTxtEfetiva,
                    template.QtdAlternativas,
                    layout.Qr,
                    parametros.MinimoAlternativas,
                    parametros.MinimoLinhasPorColuna,
                    template.QtdFlags,
                    template.QtdCodigoDeficiencia));
        }
        catch (FalhaPermanenteException erro)
        {
            layout.Falhar(erro.Message);
            await unidadeDeTrabalho.SalvarAsync(ct);
            throw;
        }

        await contexto.AvancarAsync(1, 0, ct);

        var cliente = (await clientes.ObterAsync(ct)).PublicId;
        var json = await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Layout(cliente, template.PublicId, layout.Versao), Encoding.UTF8.GetBytes(gerado.Json), ct);
        var referencia = await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Referencia(cliente, template.PublicId, layout.Versao), gerado.Referencia, ct);
        await contexto.AvancarAsync(1, 0, ct);

        await armazenamento.SalvarAsync(
            ChavesDeTemplateHelper.Previa(cliente, template.PublicId, layout.Versao), motor.Previa(master, gerado.Json), ct);
        // O hash é o dos bytes lidos: se o master mudar no meio, a versão nasce impublicável.
        layout.ConcluirExtracao(
            gerado.Resumo,
            new ArquivosDoLayout(json.Chave, referencia.Chave, json.Sha256, TextoHelper.Sha256Hex(master)),
            template);
        await unidadeDeTrabalho.SalvarAsync(ct);
        await contexto.AvancarAsync(1, 0, ct);
    }

    public async Task AoFalharAsync(ExtrairLayoutParametros parametros, IContextoJob contexto, CancellationToken ct)
    {
        var layout = await layouts.ObterPorPublicIdAsync(parametros.LayoutId, ct);
        if (layout?.Situacao == SituacaoLayout.Extraindo)
        {
            layout.Falhar("A extração falhou.");
            await unidadeDeTrabalho.SalvarAsync(ct);
        }
    }
}
