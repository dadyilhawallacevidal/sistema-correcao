namespace SistemaCorrecao.Testes.Integracao.Leitura;

public sealed class RotasLeitura : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas =>
    [
        "POST lotes",
        "GET lotes",
        "GET lotes/{id}",
        "POST lotes/{id}/reprocessar",
        "GET cartoes",
        "GET cartoes/{id}",
        "GET cartoes/{id}/imagem",
        "GET cartoes/{id}/questoes/{numero}/recorte",
        "GET revisao/proximo",
        "PUT cartoes/{id}/questoes/{numero}/decisao",
        "PUT cartoes/{id}/flags",
        "POST cartoes/{id}/confirmar",
        "POST cartoes/{id}/identificar",
        "POST cartoes/{id}/descartar",
        "POST cartoes/{id}/tornar-valido",
        "POST cartoes/{id}/reprocessar",
        "GET alertas",
        "GET alertas/resumo",
    ];
}
