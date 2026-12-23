using SistemaCorrecao.Templates.Application.Factories;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Helpers;

public static class PosicoesHelper
{
    /// <summary>
    /// As posições informadas substituem as gravadas do template: campo que ficou de fora é removido. Não salva.
    /// </summary>
    public static async Task SubstituirAsync(
        IPosicaoRepositorio posicoes, long templateId, IEnumerable<Posicao> informadas, CancellationToken ct)
    {
        var gravadas = (await posicoes.ListarAsync(templateId, ct)).ToDictionary(p => p.Campo);
        foreach (var posicao in informadas)
        {
            if (gravadas.Remove(posicao.Campo, out var existente))
            {
                existente.Definir(posicao);
            }
            else
            {
                posicoes.Adicionar(PosicaoTemplateFactory.Create(templateId, posicao));
            }
        }

        foreach (var sobra in gravadas.Values)
        {
            posicoes.Remover(sobra);
        }
    }
}
