using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Testes.Unidade.Templates;

internal static class ModeloDeTeste
{
    public static Template Template(int questoes = 20, int alternativas = 4)
        => new(TipoTemplate.Prova, 50, "Objetiva 20", questoes, alternativas, "1.2");

    public static ResumoLayout Resumo(int questoes = 20, int alternativas = 4)
        => new(2480, 3508, questoes, alternativas, 4, 10, 2, new Area(100, 100, 540, 540));

    public static ArquivosDoLayout Arquivos { get; } = new("clientes/a/templates/b/layouts/v1/layout.json", "x/ref.png", "abc", null);

    public static VersaoLayout Rascunho(Template template, int questoes = 20, int alternativas = 4)
    {
        var layout = VersaoLayout.Extracao(1, 1, "Primeira extração", new Area(100, 100, 540, 540));
        layout.ConcluirExtracao(Resumo(questoes, alternativas), Arquivos, template);
        return layout;
    }
}
