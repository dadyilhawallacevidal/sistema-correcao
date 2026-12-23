using OmrEngine.Layouts;
using OmrEngine.Remark;
using SistemaCorrecao.Templates.Domain;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates;

public sealed class PerfilDeVersaoTestes
{
    /// <summary>O domínio repete o perfil do motor: se o motor mudar o dele, este teste avisa.</summary>
    [Theory]
    [InlineData("1.0", RemarkVersao.V1_0)]
    [InlineData("1.1", RemarkVersao.V1_1)]
    [InlineData("1.2", RemarkVersao.V1_2)]
    [InlineData("1.3", RemarkVersao.V1_3)]
    [InlineData("1.4", RemarkVersao.V1_4)]
    [InlineData("discursivo-1.0", RemarkVersao.Discursivo1_0)]
    [InlineData("questionario-1.0", RemarkVersao.Questionario1_0)]
    public void Perfil_de_cada_versao_e_o_do_motor(string versao, RemarkVersao remark)
    {
        var motor = OpcoesAgrupamento.ParaVersao(remark);

        var perfil = PerfilDeVersao.Da(versao);

        Assert.Equal(motor.NomesFlags, perfil.Flags);
        Assert.Equal(motor.LetrasCodigoDeficiencia, perfil.LetrasCodigo);
        Assert.Equal(motor.BolhasDeficienciaPorLinha, perfil.PorLinha);
    }

    [Fact]
    public void Sem_quantidades_o_perfil_efetivo_e_o_da_versao()
    {
        var efetivo = PerfilDeVersao.PerfilEfetivo("1.3", null, null);

        Assert.Equal(["ausente", "deficiente", "abandono", "transferido"], efetivo.Flags);
        Assert.Equal(("ABCDEFGHIJKL", 6), (efetivo.LetrasCodigo, efetivo.PorLinha));
    }

    [Theory]
    [InlineData("1.2", 2, "ausente,deficiente")]
    [InlineData("1.2", 0, "")]
    [InlineData("1.1", 4, "ausente,presenteNaoRespondeu,flag3,flag4")]
    [InlineData("1.2", 6, "ausente,deficiente,abandono,transferido,flag5,flag6")]
    public void Flags_sao_os_primeiros_nomes_e_depois_flag_i(string versao, int quantidade, string nomes)
    {
        var efetivo = PerfilDeVersao.PerfilEfetivo(versao, quantidade, null);

        Assert.Equal(nomes.Split(',', StringSplitOptions.RemoveEmptyEntries), efetivo.Flags);
    }

    [Theory]
    [InlineData("1.2", 0, "", 5)]
    [InlineData("1.2", 5, "ABCDE", 5)]
    [InlineData("1.3", 6, "ABCDEF", 6)]
    [InlineData("1.1", 10, "ABCDEFGHIJ", 5)]
    public void Codigo_usa_as_primeiras_letras_e_o_numero_por_linha_da_versao(
        string versao, int quantidade, string letras, int porLinha)
    {
        var efetivo = PerfilDeVersao.PerfilEfetivo(versao, null, quantidade);

        Assert.Equal((letras, porLinha), (efetivo.LetrasCodigo, efetivo.PorLinha));
    }

    [Theory]
    [InlineData("1.2", 0, true)]
    [InlineData("1.2", 10, true)]
    [InlineData("1.2", 7, false)]
    [InlineData("1.3", 12, true)]
    [InlineData("1.3", 10, false)]
    public void Codigo_tem_de_completar_linhas(string versao, int quantidade, bool completa)
        => Assert.Equal(completa, PerfilDeVersao.PerfilEfetivo(versao, null, quantidade).LinhasDeCodigoCompletas);
}
