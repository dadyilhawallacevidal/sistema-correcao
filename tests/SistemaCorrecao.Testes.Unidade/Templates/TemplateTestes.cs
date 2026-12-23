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

    private static Template Desenhado(string? versao = null, int? flags = null, int? codigo = null)
    {
        var template = new Template(TipoTemplate.Prova, 7, "Prova", 40, 4, versao);
        template.ConfigurarCartao(OrigemDoMaster.Desenho, flags, codigo, emUso: false);
        return template;
    }

    private static void Validacao(Action acao, string campo)
    {
        var erro = Assert.Throws<ErroAplicacaoException>(acao);
        Assert.Equal("validacao", erro.Codigo);
        Assert.Contains(campo, erro.Errors!.Keys);
    }

    [Fact]
    public void Nasce_com_origem_arquivo_e_sem_quantidades()
    {
        var template = ModeloDeTeste.Template();

        Assert.Equal(OrigemDoMaster.Arquivo, template.OrigemMaster);
        Assert.Null(template.QtdFlags);
        Assert.Null(template.QtdCodigoDeficiencia);
        Assert.Equal(4, template.PerfilEfetivo().Flags.Count);
        template.ExigirOrigem(OrigemDoMaster.Arquivo);
        EstadoInvalido(() => template.ExigirOrigem(OrigemDoMaster.Desenho));
    }

    [Fact]
    public void Desenhado_nasce_sem_codigo_e_com_as_flags_da_versao()
    {
        var template = Desenhado();

        Assert.Equal((null, 0), (template.QtdFlags, template.QtdCodigoDeficiencia));
        Assert.Equal(string.Empty, template.PerfilEfetivo().LetrasCodigo);
        Assert.Equal(4, template.PerfilEfetivo().Flags.Count);
        template.ExigirOrigem(OrigemDoMaster.Desenho);
        EstadoInvalido(() => template.ExigirOrigem(OrigemDoMaster.Arquivo));
    }

    [Fact]
    public void Antes_de_publicar_o_pedido_substitui_as_quantidades()
    {
        var template = Desenhado(flags: 2, codigo: 10);
        Assert.Equal((2, 10), (template.QtdFlags, template.QtdCodigoDeficiencia));

        template.ConfigurarCartao(OrigemDoMaster.Arquivo, null, null, emUso: false);

        Assert.Equal((null, null), (template.QtdFlags, template.QtdCodigoDeficiencia));
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Publicado_ou_em_uso_mantem_as_quantidades_omitidas_e_recusa_mudanca(bool publicado, bool emUso)
    {
        var template = ModeloDeTeste.Template();
        template.ConfigurarCartao(OrigemDoMaster.Arquivo, 2, 5, emUso: false);
        if (publicado)
        {
            template.RegistrarPublicacao(Agora);
        }

        template.ConfigurarCartao(OrigemDoMaster.Arquivo, null, null, emUso);
        template.ConfigurarCartao(OrigemDoMaster.Arquivo, 2, 5, emUso);

        Assert.Equal((2, 5), (template.QtdFlags, template.QtdCodigoDeficiencia));
        EstadoInvalido(() => template.ConfigurarCartao(OrigemDoMaster.Arquivo, 4, null, emUso));
        EstadoInvalido(() => template.ConfigurarCartao(OrigemDoMaster.Arquivo, null, 10, emUso));
    }

    [Fact]
    public void Publicado_compara_pelo_valor_efetivo()
    {
        var template = ModeloDeTeste.Template();
        template.RegistrarPublicacao(Agora);

        // 1.2 sem valor gravado equivale a 4 flags e 10 letras.
        template.ConfigurarCartao(OrigemDoMaster.Arquivo, 4, 10, emUso: false);

        Assert.Equal((null, null), (template.QtdFlags, template.QtdCodigoDeficiencia));
    }

    [Fact]
    public void Publicado_pode_mudar_a_origem_mantendo_as_quantidades()
    {
        var template = ModeloDeTeste.Template();
        template.RegistrarPublicacao(Agora);

        template.ConfigurarCartao(OrigemDoMaster.Desenho, null, null, emUso: false);

        Assert.Equal(OrigemDoMaster.Desenho, template.OrigemMaster);
        Assert.Null(template.QtdCodigoDeficiencia);
        Assert.Equal(10, template.PerfilEfetivo().LetrasCodigo.Length);
    }

    [Fact]
    public void Em_uso_nao_troca_a_origem()
    {
        var template = ModeloDeTeste.Template();

        EstadoInvalido(() => template.ConfigurarCartao(OrigemDoMaster.Desenho, null, null, emUso: true));
        Assert.Equal(OrigemDoMaster.Arquivo, template.OrigemMaster);
    }

    [Theory]
    [InlineData(TipoTemplate.Qse, "1.2")]
    [InlineData(TipoTemplate.Discursivo, "1.2")]
    [InlineData(TipoTemplate.Prova, "discursivo-1.0")]
    [InlineData(TipoTemplate.Prova, "questionario-1.0")]
    public void Desenho_so_vale_para_prova_com_versao_de_1_0_a_1_4(TipoTemplate tipo, string versao)
    {
        var template = new Template(tipo, 7, "Prova", 40, 4, versao);

        Validacao(() => template.ConfigurarCartao(OrigemDoMaster.Desenho, null, null, emUso: false), "origemMaster");
    }

    [Fact]
    public void Mudar_tipo_ou_versao_de_um_desenhado_para_um_nao_desenhavel_e_recusado()
    {
        var template = Desenhado();
        template.Atualizar(TipoTemplate.Qse, 7, "Prova", 40, 4, null, emUso: false);

        Validacao(() => template.ConfigurarCartao(OrigemDoMaster.Desenho, null, null, emUso: false), "origemMaster");
    }

    [Theory]
    [InlineData("1.2", -1, null, "qtdFlags")]
    [InlineData("1.2", 9, null, "qtdFlags")]
    [InlineData("1.2", null, 13, "qtdCodigoDeficiencia")]
    [InlineData("1.2", null, -1, "qtdCodigoDeficiencia")]
    [InlineData("1.2", null, 7, "qtdCodigoDeficiencia")]
    [InlineData("1.3", null, 10, "qtdCodigoDeficiencia")]
    [InlineData("discursivo-1.0", 4, null, "qtdFlags")]
    [InlineData("questionario-1.0", null, 0, "qtdCodigoDeficiencia")]
    public void Quantidades_fora_das_faixas_sao_recusadas(string versao, int? flags, int? codigo, string campo)
    {
        var template = new Template(TipoTemplate.Prova, 7, "Prova", 40, 4, versao);

        Validacao(() => template.ConfigurarCartao(OrigemDoMaster.Arquivo, flags, codigo, emUso: false), campo);
    }
}
