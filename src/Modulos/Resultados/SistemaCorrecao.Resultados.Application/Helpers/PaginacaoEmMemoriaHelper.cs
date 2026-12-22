using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Resultados.Application.Helpers;

public static class PaginacaoEmMemoriaHelper
{
    public static ResultadoPaginado<TResposta> Paginar<TItem, TResposta>(
        IReadOnlyCollection<TItem> ordenados, ParametrosListagem parametros, Func<TItem, TResposta> mapear)
    {
        var consulta = ConsultaHelper.Interpretar(parametros);
        return new ResultadoPaginado<TResposta>(
            [.. ordenados.Skip(consulta.Pular).Take(consulta.Pegar).Select(mapear)],
            ordenados.Count,
            parametros.Pagina,
            parametros.Tamanho);
    }

    /// <summary>Ordena pelo valor, com os vazios sempre no fim, e desempata como o chamador pedir.</summary>
    public static IOrderedEnumerable<T> OrdenarPorValor<T>(IEnumerable<T> itens, Func<T, decimal?> valor, bool decrescente)
    {
        var comValorPrimeiro = itens.OrderBy(i => valor(i) is null);
        return decrescente ? comValorPrimeiro.ThenByDescending(valor) : comValorPrimeiro.ThenBy(valor);
    }
}
