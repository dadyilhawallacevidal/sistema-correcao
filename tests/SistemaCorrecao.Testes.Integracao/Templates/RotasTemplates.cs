namespace SistemaCorrecao.Testes.Integracao.Templates;

public sealed class RotasTemplates : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas =>
    [
        "GET templates",
        "POST templates",
        "GET templates/{id}",
        "PUT templates/{id}",
        "PUT templates/{id}/master",
        "GET templates/{id}/master",
        "POST templates/{id}/layouts",
        "GET templates/{id}/layouts",
        "GET templates/{id}/layouts/{versao:int}",
        "GET templates/{id}/layouts/{versao:int}/previa",
        "POST templates/{id}/layouts/{versao:int}/publicar",
        "POST templates/{id}/layouts/{versao:int}/arquivar",
        "GET templates/{id}/calibracao",
        "PUT templates/{id}/calibracao",
        "PUT templates/{id}/posicoes",
        "POST templates/{id}/ativar",
        "POST templates/{id}/arquivar",
        "POST templates/carga-inicial",
        "GET templates/{id}/desenho",
        "PUT templates/{id}/desenho",
        "GET templates/{id}/desenho/previa",
        "POST templates/{id}/desenho/renderizar",
        "POST templates/{id}/desenho/importar-de/{origemTemplateId}",
        "POST templates/{id}/desenho/importar-de-arquivo",
        "GET templates/{id}/desenho/imagens",
        "POST templates/{id}/desenho/imagens",
        "GET templates/{id}/desenho/imagens/{imagemId:guid}",
        "DELETE templates/{id}/desenho/imagens/{imagemId:guid}",
    ];
}
