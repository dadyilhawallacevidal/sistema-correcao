using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Application.Extensions.DomainExtensions;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Leitura.Application.Helpers;

public static class EstadoDoCartaoHelper
{
    /// <summary>O estado que o cartão tem pela leitura atual e pelas decisões, se for o que vale para o aluno.</summary>
    public static async Task<EstadoCartao> PelaLeituraAsync(ICartaoRepositorio cartoes, Cartao cartao, CancellationToken ct)
    {
        var respostas = await cartoes.RespostasAsync([cartao.Id], ct);
        var flags = await cartoes.FlagsAsync([cartao.Id], ct);
        var leitura = cartao.LeituraAtualId is { } id ? await cartoes.LeituraAsync(id, ct) : null;

        return RegrasDeLeitura.EstadoAposLeitura(
            respostas.TemPendencia(flags), leitura?.Leitura.RequerRevisao ?? true, cartao.Confirmado);
    }
}
