using FluentValidation.Results;
using SistemaCorrecao.Avaliacoes.Application.Services;
using SistemaCorrecao.Avaliacoes.Application.Validators;
using SistemaCorrecao.Avaliacoes.Contracts;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Avaliacoes;

public sealed class ValidadoresTestes
{
    private static string[] Campos(ValidationResult resultado)
        => [.. resultado.Errors.Select(e => e.PropertyName).Distinct().Order(StringComparer.Ordinal)];

    private static SalvarProvaRequest Prova(params QuestaoRequest[] questoes) => new(Guid.NewGuid(), 4, questoes.Length, questoes);

    private static QuestaoRequest Questao(
        int? numero, string? gabarito = "A", string? disciplina = "Matemática", decimal? peso = null)
        => new(numero, gabarito, disciplina, null, peso, false);

    [Fact]
    public void Simulado_aponta_cada_campo_obrigatorio()
    {
        var resultado = new SalvarSimuladoRequestValidator().Validate(new SalvarSimuladoRequest("ab", 1999, null, null, []));

        Assert.Equal(["AnoLetivo", "Nome", "PeriodoFim", "PeriodoInicio", "TurmaIds"], Campos(resultado));
    }

    [Fact]
    public void Simulado_nao_aceita_fim_antes_do_inicio()
    {
        var request = new SalvarSimuladoRequest(
            "Prova", 2027, new DateOnly(2027, 3, 10), new DateOnly(2027, 3, 9), [Guid.NewGuid()]);

        Assert.Equal(["PeriodoFim"], Campos(new SalvarSimuladoRequestValidator().Validate(request)));
        Assert.True(new SalvarSimuladoRequestValidator().Validate(request with { PeriodoFim = request.PeriodoInicio }).IsValid);
    }

    [Fact]
    public void Prova_aponta_o_erro_na_linha_e_no_campo()
    {
        var resultado = new SalvarProvaRequestValidator().Validate(Prova(
            Questao(1, gabarito: "E"),
            Questao(1),
            Questao(3, disciplina: " "),
            Questao(4, peso: 101)));

        Assert.Equal(
            [
                "Questoes[0].Gabarito", "Questoes[0].Peso", "Questoes[1].Numero", "Questoes[1].Peso",
                "Questoes[2].Disciplina", "Questoes[2].Peso", "Questoes[3].Peso",
            ],
            Campos(resultado));
    }

    [Fact]
    public void Prova_aceita_gabarito_vazio_e_recusa_linhas_a_menos()
    {
        var validador = new SalvarProvaRequestValidator();

        Assert.True(validador.Validate(Prova(Questao(1, gabarito: null), Questao(2))).IsValid);
        Assert.Equal(["Questoes"], Campos(validador.Validate(Prova(Questao(1)) with { QtdQuestoes = 2 })));
        Assert.Equal(["QtdAlternativas", "Questoes", "TemplateId"], Campos(validador.Validate(new SalvarProvaRequest(null, 6, 1, null))));
    }

    [Fact]
    public void Questao_valida_so_o_que_foi_enviado()
    {
        var validador = new AtualizarQuestaoRequestValidator();

        Assert.True(validador.Validate(new AtualizarQuestaoRequest { Anulada = true }).IsValid);
        Assert.Equal(
            ["Disciplina", "Motivo", "Peso"],
            Campos(validador.Validate(new AtualizarQuestaoRequest { Disciplina = null, Peso = 1.2345m, Motivo = "ab" })));
    }

    [Theory]
    [InlineData("Cartoes", true)]
    [InlineData("ListaPresenca", true)]
    [InlineData("cartoes", false)]
    [InlineData("1", false)]
    [InlineData(null, false)]
    public void Documentos_so_dos_dois_tipos(string? tipo, bool valido)
        => Assert.Equal(valido, new GerarDocumentosRequestValidator().Validate(new GerarDocumentosRequest(tipo!, null)).IsValid);

    [Fact]
    public void Listagem_so_ordena_pelos_campos_previstos()
    {
        var validador = new FiltroSimuladosRequestValidator();

        Assert.True(validador.Validate(new FiltroSimuladosRequest { Ordenar = "-periodoInicio" }).IsValid);
        Assert.False(validador.Validate(new FiltroSimuladosRequest { Ordenar = "codigo" }).IsValid);
    }

    [Theory]
    [InlineData("5º ano A", "5o-ano-A")]
    [InlineData("Escola São José / Anexo", "Escola-Sao-Jose-Anexo")]
    [InlineData("../..", "sem-nome")]
    public void Nome_de_arquivo_nao_leva_acento_nem_caminho(string texto, string esperado)
        => Assert.Equal(esperado, DocumentoService.NomeDeArquivo(texto));
}
