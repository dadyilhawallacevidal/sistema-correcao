using System.Text.Json;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Templates.Application.Validators;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class ValidadoresDoDesenhoTestes
{
    private static SalvarTemplateRequest Template(
        TipoTemplate tipo = TipoTemplate.Prova, string? versao = null, string? origem = null, int? flags = null,
        int? codigo = null)
        => new(tipo, 10, "Cartão", 20, 4, versao, origem, flags, codigo);

    private static string[] Campos(SalvarTemplateRequest request)
        => [.. new SalvarTemplateRequestValidator().Validate(request).Errors.Select(e => e.PropertyName).Distinct()];

    /// <summary>Quantidades omitidas com origem Desenho são aceitas (o template nasce sem código).</summary>
    [Theory]
    [InlineData(null, null, null, null)]
    [InlineData("Arquivo", null, null, null)]
    [InlineData("Desenho", null, null, null)]
    [InlineData("Desenho", "1.0", 0, 0)]
    [InlineData("Desenho", "1.3", 8, 12)]
    [InlineData("Arquivo", "1.2", 2, 5)]
    public void Aceita_os_campos_novos_validos(string? origem, string? versao, int? flags, int? codigo)
        => Assert.Empty(Campos(Template(versao: versao, origem: origem, flags: flags, codigo: codigo)));

    [Theory]
    [InlineData(TipoTemplate.Prova, null, "desenho", null, null, "OrigemMaster")]
    [InlineData(TipoTemplate.Qse, null, "Desenho", null, null, "OrigemMaster")]
    [InlineData(TipoTemplate.Discursivo, "discursivo-1.0", "Desenho", null, null, "OrigemMaster")]
    [InlineData(TipoTemplate.Prova, null, null, -1, null, "QtdFlags")]
    [InlineData(TipoTemplate.Prova, null, null, 9, null, "QtdFlags")]
    [InlineData(TipoTemplate.Prova, null, null, null, 13, "QtdCodigoDeficiencia")]
    [InlineData(TipoTemplate.Prova, null, null, null, 7, "QtdCodigoDeficiencia")]
    [InlineData(TipoTemplate.Prova, "1.3", null, null, 10, "QtdCodigoDeficiencia")]
    [InlineData(TipoTemplate.Discursivo, "discursivo-1.0", null, 2, null, "QtdFlags")]
    [InlineData(TipoTemplate.Qse, "questionario-1.0", null, null, 0, "QtdCodigoDeficiencia")]
    public void Recusa_os_campos_novos_invalidos(
        TipoTemplate tipo, string? versao, string? origem, int? flags, int? codigo, string campo)
        => Assert.Equal([campo], Campos(Template(tipo, versao, origem, flags, codigo)));

    [Fact]
    public void Salvar_desenho_exige_revisao_e_documento()
    {
        var erros = new SalvarDesenhoRequestValidator().Validate(new SalvarDesenhoRequest(null, null)).Errors;

        Assert.Equal(["Revisao", "documento"], erros.Select(e => e.PropertyName));
    }

    [Fact]
    public void Salvar_desenho_devolve_o_esquema_por_caminho()
    {
        using var documento = JsonDocument.Parse("""
            {"versaoEsquema":1,"pagina":{"largura":2480,"altura":3508},
             "elementos":[{"id":"g","tipo":"GradeDeQuestoes","x":10,"y":10,"colunas":1,"questoesPorColuna":5,
                           "primeiraQuestao":1,"alternativas":11,"passoAlternativa":80,"passoQuestao":80,"passoColuna":0}]}
            """);

        var erros = new SalvarDesenhoRequestValidator()
            .Validate(new SalvarDesenhoRequest(0, documento.RootElement.Clone())).Errors;

        Assert.Equal("documento.elementos[0].alternativas", Assert.Single(erros).PropertyName);
    }

    [Fact]
    public void Salvar_desenho_aceita_o_documento_do_contrato()
    {
        using var documento = JsonDocument.Parse(EsquemaDoDesenho.Serializar(DesenhosDeTeste.Padrao()));

        Assert.True(new SalvarDesenhoRequestValidator()
            .Validate(new SalvarDesenhoRequest(3, documento.RootElement.Clone())).IsValid);
    }

    [Theory]
    [InlineData(1, "Cartão novo", true)]
    [InlineData(0, "abc", true)]
    [InlineData(1, "ab", false)]
    [InlineData(1, null, false)]
    [InlineData(-1, "Cartão", false)]
    [InlineData(null, "Cartão", false)]
    public void Renderizar_exige_revisao_e_motivo(int? revisao, string? motivo, bool valido)
        => Assert.Equal(
            valido, new RenderizarDesenhoRequestValidator().Validate(new RenderizarDesenhoRequest(revisao, motivo)).IsValid);

    [Theory]
    [InlineData(0, true)]
    [InlineData(null, false)]
    [InlineData(-1, false)]
    public void Importar_exige_revisao(int? revisao, bool valido)
        => Assert.Equal(
            valido, new ImportarDesenhoRequestValidator().Validate(new ImportarDesenhoRequest(revisao)).IsValid);
}
