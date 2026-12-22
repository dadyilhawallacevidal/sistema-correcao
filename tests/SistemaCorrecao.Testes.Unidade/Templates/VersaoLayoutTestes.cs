using Xunit;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Testes.Unidade.Templates;

public sealed class VersaoLayoutTestes
{
    private static readonly DateTime Agora = new(2026, 12, 22, 12, 0, 0, DateTimeKind.Utc);

    private static void EstadoInvalido(Action acao)
        => Assert.Equal("estado-invalido", Assert.Throws<ErroAplicacaoException>(acao).Codigo);

    [Fact]
    public void Extracao_comeca_extraindo_e_sem_geometria()
    {
        var layout = VersaoLayout.Extracao(1, 2, " motivo ", new Area(1, 2, 3, 4));

        Assert.Equal(SituacaoLayout.Extraindo, layout.Situacao);
        Assert.Equal("motivo", layout.Motivo);
        Assert.False(layout.TemGeometria);
        Assert.False(layout.Consistente);
        Assert.Empty(layout.Divergencias(ModeloDeTeste.Template()));
        EstadoInvalido(layout.Arquivar);
    }

    [Fact]
    public void Extracao_concluida_que_confere_fica_consistente_e_publica()
    {
        var template = ModeloDeTeste.Template();
        var layout = ModeloDeTeste.Rascunho(template);

        Assert.Equal(SituacaoLayout.Rascunho, layout.Situacao);
        Assert.True(layout.Consistente);
        layout.Publicar(template, Agora, 7);

        Assert.Equal((SituacaoLayout.Publicada, Agora, 7L), (layout.Situacao, layout.PublicadoEm, layout.PublicadoPor));
        EstadoInvalido(() => layout.Publicar(template, Agora, 7));
    }

    [Fact]
    public void Divergencia_com_o_cadastro_impede_publicar()
    {
        var template = ModeloDeTeste.Template(questoes: 20, alternativas: 5);
        var layout = ModeloDeTeste.Rascunho(template, questoes: 19, alternativas: 4);

        Assert.False(layout.Consistente);
        Assert.Equal(
            ["Cadastro tem 20 questões; o layout tem 19.", "Cadastro tem 5 alternativas; o layout tem 4."],
            layout.Divergencias(template));
        EstadoInvalido(() => layout.Publicar(template, Agora, 1));
    }

    [Fact]
    public void Mudar_o_cadastro_reavalia_a_consistencia()
    {
        var template = ModeloDeTeste.Template();
        var layout = ModeloDeTeste.Rascunho(template);

        template.Atualizar(template.Tipo, template.CodigoQr, template.Nome, 30, 4, template.VersaoTxt, emUso: false);
        layout.Reavaliar(template);

        Assert.False(layout.Consistente);
    }

    [Fact]
    public void Falha_guarda_o_motivo_truncado_e_permite_refazer()
    {
        var template = ModeloDeTeste.Template();
        var layout = VersaoLayout.Extracao(1, 1, "motivo", new Area(0, 0, 1, 1));
        EstadoInvalido(layout.ReiniciarExtracao);

        layout.Falhar(new string('x', 400));

        Assert.Equal(SituacaoLayout.Falhou, layout.Situacao);
        Assert.Equal(300, layout.Divergencias(template).Single().Length);
        EstadoInvalido(() => layout.Falhar("de novo"));
        layout.ReiniciarExtracao();
        Assert.Equal(SituacaoLayout.Extraindo, layout.Situacao);
        Assert.Null(layout.MensagemDeErro);
    }

    [Fact]
    public void Arquivar_vale_para_rascunho_e_publicada_uma_vez()
    {
        var template = ModeloDeTeste.Template();
        var layout = ModeloDeTeste.Rascunho(template);

        layout.Arquivar();

        Assert.Equal(SituacaoLayout.Arquivada, layout.Situacao);
        Assert.True(layout.TemGeometria);
        EstadoInvalido(layout.Arquivar);
        EstadoInvalido(() => layout.Publicar(template, Agora, 1));
    }

    [Fact]
    public void Master_trocado_depois_da_extracao_impede_publicar()
    {
        var template = ModeloDeTeste.Template();
        template.DefinirMaster("master.png", 2480, 3508, "hash-a");
        var layout = VersaoLayout.Extracao(1, 1, "motivo", new Area(100, 100, 540, 540));
        layout.ConcluirExtracao(ModeloDeTeste.Resumo(), ModeloDeTeste.Arquivos with { HashDoMaster = "hash-a" }, template);
        Assert.False(layout.SuperadoPeloMaster(template));

        template.DefinirMaster("master.png", 2480, 3508, "hash-b");

        Assert.True(layout.SuperadoPeloMaster(template));
        var erro = Assert.Throws<ErroAplicacaoException>(() => layout.Publicar(template, Agora, 1));
        Assert.Equal(("estado-invalido", "O master mudou depois desta extração."), (erro.Codigo, erro.Titulo));
        Assert.Equal(SituacaoLayout.Rascunho, layout.Situacao);
    }

    [Fact]
    public void Carga_inicial_nasce_publicada()
    {
        var layout = VersaoLayout.CargaInicial(ModeloDeTeste.Template(), ModeloDeTeste.Resumo(), ModeloDeTeste.Arquivos, Agora, 3);

        Assert.Equal((1, SituacaoLayout.Publicada, OrigemLayout.CargaInicial), (layout.Versao, layout.Situacao, layout.Origem));
        Assert.True(layout.Consistente);
    }
}
