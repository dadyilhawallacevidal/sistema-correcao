using Xunit;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Testes.Unidade.Templates;

public sealed class TemplateTestes
{
    private static readonly DateTime Agora = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private static void EstadoInvalido(Action acao)
        => Assert.Equal("estado-invalido", Assert.Throws<ErroAplicacaoException>(acao).Codigo);

    private static void Atualizar(Template t, int codigoQr, string nome, bool emUso = false)
        => t.Atualizar(t.Tipo, codigoQr, nome, t.QtdQuestoes, t.QtdAlternativas, t.VersaoTxt, emUso);

    [Fact]
    public void Nasce_rascunho_sem_master_e_com_a_versao_de_txt_padrao()
    {
        var template = new Template(TipoTemplate.Prova, 7, "  Prova  ", 20, 4, null);

        Assert.Equal(SituacaoTemplate.Rascunho, template.Situacao);
        Assert.Equal("Prova", template.Nome);
        Assert.False(template.TemMaster);
        Assert.Null(template.VersaoTxt);
        Assert.Equal("1.2", template.VersaoTxtEfetiva);
    }

    [Fact]
    public void Antes_de_publicar_e_sem_uso_tudo_pode_mudar()
    {
        var template = ModeloDeTeste.Template();

        Atualizar(template, 99, "Outro nome");

        Assert.Equal(99, template.CodigoQr);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Publicado_ou_em_uso_so_muda_o_nome(bool publicado, bool emUso)
    {
        var template = ModeloDeTeste.Template();
        if (publicado)
        {
            template.RegistrarPublicacao(Agora);
        }

        EstadoInvalido(() => Atualizar(template, 99, template.Nome, emUso));
        Atualizar(template, template.CodigoQr, "Só o nome", emUso);

        Assert.Equal("Só o nome", template.Nome);
    }

    [Theory]
    [InlineData(null, "1.2")]
    [InlineData("1.2", null)]
    public void Versao_de_txt_omitida_vale_a_padrao_e_nao_muda_a_estrutura(string? gravada, string? enviada)
    {
        var template = new Template(TipoTemplate.Prova, 7, "Prova", 20, 4, gravada);
        template.RegistrarPublicacao(Agora);

        template.Atualizar(template.Tipo, 7, "Só o nome", 20, 4, enviada, emUso: true);

        Assert.Equal(("Só o nome", "1.2"), (template.Nome, template.VersaoTxtEfetiva));
        EstadoInvalido(() => template.Atualizar(template.Tipo, 7, "Outra", 20, 4, "1.0", emUso: true));
    }

    [Fact]
    public void A_primeira_publicacao_fica_registrada()
    {
        var template = ModeloDeTeste.Template();

        template.RegistrarPublicacao(Agora);
        template.RegistrarPublicacao(Agora.AddDays(1));

        Assert.Equal(Agora, template.PrimeiraPublicacaoEm);
    }

    [Fact]
    public void Template_em_uso_com_master_nao_troca_de_master()
    {
        var template = ModeloDeTeste.Template();
        template.ExigirTrocaDeMaster(emUso: true);

        template.DefinirMaster("chave.png", 2480, 3508, "hash");

        template.ExigirTrocaDeMaster(emUso: false);
        EstadoInvalido(() => template.ExigirTrocaDeMaster(emUso: true));
    }

    [Fact]
    public void Ciclo_de_ativacao_e_arquivamento()
    {
        var template = ModeloDeTeste.Template();
        EstadoInvalido(() => template.Ativar(temLayoutPublicado: false));

        template.Ativar(temLayoutPublicado: true);
        EstadoInvalido(() => template.Ativar(temLayoutPublicado: true));
        template.Arquivar();
        EstadoInvalido(template.Arquivar);
        template.Ativar(temLayoutPublicado: true);

        Assert.Equal(SituacaoTemplate.Ativo, template.Situacao);
    }
}
