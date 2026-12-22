using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Contracts;
using SistemaCorrecao.Resultados.Application.Factories;
using SistemaCorrecao.Resultados.Domain;
using SistemaCorrecao.Templates.Contracts;

namespace SistemaCorrecao.Resultados.Application.Services;

/// <param name="Total">Cartões que valem no alvo.</param>
/// <param name="Falhas">Cartões sem participante no simulado, que ficaram sem resultado.</param>
public sealed record Apuracao(int Total, int Falhas);

public interface IApuracaoDeResultados
{
    /// <summary>Substitui os resultados do simulado, ou só o do aluno, pelo cálculo com os dados atuais.</summary>
    Task<Apuracao> ApurarAsync(long simuladoId, long? alunoId, CancellationToken ct);
}

/// <summary>
/// Recálculo (contrato, 5.6). Não aplica escopo de unidade: roda para quem quer que tenha pedido. Idempotente:
/// apaga e grava na mesma transação, com o simulado travado.
/// </summary>
public sealed class ApuracaoService(
    IConsultaAvaliacoes avaliacoes,
    IConsultaLeitura leitura,
    IConsultaTemplates templates,
    IResultadoRepositorio resultados,
    IPedidoDeCorrecaoRepositorio pedidos,
    IUnidadeDeTrabalho unidadeDeTrabalho,
    IContextoAtual contexto,
    TimeProvider relogio) : IApuracaoDeResultados
{
    public Task<Apuracao> ApurarAsync(long simuladoId, long? alunoId, CancellationToken ct)
        => unidadeDeTrabalho.EmTransacaoAsync(() => ApurarTravadoAsync(simuladoId, alunoId, ct), ct);

    private async Task<Apuracao> ApurarTravadoAsync(long simuladoId, long? alunoId, CancellationToken ct)
    {
        var tenant = contexto.TenantId ?? throw Erro.ClienteAtivoObrigatorio();

        // Travar antes de ler: quem esperar por aqui lê o que o anterior já viu, ou mais novo.
        await resultados.BloquearSimuladoAsync(simuladoId, ct);
        var lidos = await pedidos.LerAsync(simuladoId, alunoId, ct);

        var prova = await avaliacoes.ProvaAsync(simuladoId, ct)
            ?? throw new FalhaPermanenteException("O simulado não tem prova.");
        var template = await templates.TemplatePorIdAsync(prova.TemplateId, ct)
            ?? throw new FalhaPermanenteException("O template da prova não foi encontrado.");
        var cartoes = await leitura.CartoesValidosAsync(simuladoId, alunoId, ct);
        var participantes = (await avaliacoes.ParticipantesAsync(simuladoId, ct)).ToDictionary(p => p.AlunoId);
        var versao = CorretorDeCartao.VersaoDoGabarito(prova);
        var agora = relogio.GetUtcNow().UtcDateTime;

        await resultados.RemoverAsync(simuladoId, alunoId, ct);

        var validos = cartoes
            .Where(c => c.Estado is not (EstadoCartao.Descartado or EstadoCartao.Duplicado or EstadoCartao.NaoIdentificado))
            .DistinctBy(c => c.AlunoId)
            .ToList();
        var falhas = 0;
        foreach (var cartao in validos)
        {
            if (!participantes.TryGetValue(cartao.AlunoId, out var participante))
            {
                falhas++;
                continue;
            }

            var correcao = CorretorDeCartao.Corrigir(prova, cartao, template.VersaoTxt);
            resultados.Adicionar(ResultadoFactory.Create(tenant, simuladoId, participante, cartao, correcao, versao, agora));
        }

        await pedidos.MarcarAtendidosAsync(lidos, ct);
        await unidadeDeTrabalho.SalvarAsync(ct);

        return new Apuracao(validos.Count, falhas);
    }
}
