using SistemaCorrecao.Leitura.Contracts;
using Xunit;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Resultados.Application.Services;
using SistemaCorrecao.Resultados.Contracts;
using SistemaCorrecao.Resultados.Domain;

namespace SistemaCorrecao.Testes.Unidade.Resultados;

public sealed class CorretorDeCartaoTestes
{
    private static Correcao Corrigir(ProvaRef prova, string respostas, string versao = "1.2")
        => CorretorDeCartao.Corrigir(prova, Provas.Cartao(respostas), versao);

    [Fact]
    public void Exemplo_A_do_contrato_com_pesos_e_anulada()
    {
        var correcao = Corrigir(Provas.De("ABCDA", 2, 5), "ABC-E");

        Assert.Equal(SituacaoResultado.Corrigido, correcao.Situacao);
        Assert.Null(correcao.Motivo);
        Assert.Equal(8.00m, correcao.Nota);
        Assert.Equal(10m, correcao.NotaMaxima);
        Assert.Equal((3, 0, 1, 0, 1), (correcao.Acertos, correcao.Erros, correcao.Brancos, correcao.Rasuras, correcao.Anuladas));
        Assert.Equal(
            [ClasseQuestao.Acerto, ClasseQuestao.Acerto, ClasseQuestao.Acerto, ClasseQuestao.Branco, ClasseQuestao.Anulada],
            correcao.Questoes.Select(q => q.Classe));
        Assert.Equal([2m, 2m, 2m, 0m, 2m], correcao.Questoes.Select(q => q.Pontos));
    }

    [Theory]
    [InlineData("ABC-E", 4, 10.00)]
    [InlineData("ABC-E", 5, 6.00)]
    public void Exemplo_E_o_gabarito_alterado_muda_a_nota(string respostas, int anuladaNova, double nota)
    {
        // Anular a 4 (além da 5) ou desanular a 5 (só a 4 sai da lista).
        var anuladas = anuladaNova == 4 ? new[] { 4, 5 } : [];
        var correcao = Corrigir(Provas.De("ABCDA", 2, anuladas), respostas);

        Assert.Equal((decimal)nota, correcao.Nota);
    }

    [Theory]
    [InlineData(44, 29, 1, 6.82)]
    [InlineData(16, 1, 0, 0.63)]
    [InlineData(8, 1, 0, 1.25)]
    [InlineData(3, 1, 0, 3.33)]
    [InlineData(3, 2, 0, 6.67)]
    [InlineData(1, 1, 0, 10.00)]
    [InlineData(200, 1, 0, 0.05)]
    [InlineData(16, 3, 0, 1.88)]
    public void Sem_pesos_a_nota_e_dez_vezes_pontuadas_sobre_total(int total, int acertos, int anuladas, double nota)
    {
        var gabarito = new string('A', total);
        var respostas = new string('A', acertos) + new string('B', total - acertos);
        var prova = Provas.De(gabarito, null, [.. Enumerable.Range(total - anuladas + 1, anuladas)]);

        var correcao = Corrigir(prova, respostas);

        Assert.Equal((decimal)nota, correcao.Nota);
        Assert.Equal(10m, correcao.NotaMaxima);
        Assert.Equal(acertos, correcao.Acertos);
        Assert.Equal(anuladas, correcao.Anuladas);
    }

    [Fact]
    public void Com_pesos_a_nota_e_a_soma_e_nao_e_normalizada_para_dez()
    {
        var prova = Provas.Com(
            Provas.Questao(1, 'A', "Matemática", 7.5m),
            Provas.Questao(2, 'B', "Matemática", 12.5m),
            Provas.Questao(3, 'C', "Matemática", 30m));

        var correcao = Corrigir(prova, "ABD");

        Assert.Equal(20m, correcao.Nota);
        Assert.Equal(50m, correcao.NotaMaxima);
    }

    [Theory]
    [InlineData("1.005", "1.01")]
    [InlineData("1.004", "1.00")]
    [InlineData("2.675", "2.68")]
    public void Com_pesos_arredonda_so_no_fim_meio_para_cima(string soma, string esperado)
    {
        var parcela = decimal.Parse(soma, System.Globalization.CultureInfo.InvariantCulture) / 5;
        var prova = Provas.De("AAAAA", parcela);

        var correcao = Corrigir(prova, "AAAAA");

        Assert.Equal(decimal.Parse(esperado, System.Globalization.CultureInfo.InvariantCulture), correcao.Nota);
    }

    [Theory]
    [InlineData("A", ClasseQuestao.Acerto, TipoResposta.Letra, 'A')]
    [InlineData("B", ClasseQuestao.Erro, TipoResposta.Letra, 'B')]
    [InlineData("-", ClasseQuestao.Branco, TipoResposta.Branco, null)]
    [InlineData("*", ClasseQuestao.Rasura, TipoResposta.Multipla, null)]
    public void Classifica_cada_tipo_de_resposta(string marca, ClasseQuestao classe, TipoResposta tipo, char? letra)
    {
        var questao = Assert.Single(Corrigir(Provas.De("A"), marca).Questoes);

        Assert.Equal((classe, tipo, letra), (questao.Classe, questao.Tipo, questao.Resposta));
        Assert.Equal(classe == ClasseQuestao.Acerto ? 1m : 0m, questao.Pontos);
        Assert.False(questao.Revisada);
    }

    [Fact]
    public void Marca_como_revisada_so_a_resposta_decidida_por_uma_pessoa()
    {
        var cartao = Provas.Cartao("AB");
        cartao = cartao with { Respostas = [cartao.Respostas[0], cartao.Respostas[1] with { Origem = OrigemRef.Revisada }] };

        var questoes = CorretorDeCartao.Corrigir(Provas.De("AB"), cartao, "1.2").Questoes;

        Assert.Equal([false, true], questoes.Select(q => q.Revisada));
    }

    [Theory]
    [InlineData("A")]
    [InlineData("B")]
    [InlineData("-")]
    [InlineData("*")]
    public void Anulada_vence_qualquer_marcacao_e_soma_o_peso(string marca)
    {
        var correcao = Corrigir(Provas.De("A", 4, 1), marca);

        var questao = Assert.Single(correcao.Questoes);
        Assert.Equal(ClasseQuestao.Anulada, questao.Classe);
        Assert.Equal(4m, questao.Pontos);
        Assert.Equal(4m, correcao.Nota);
        Assert.Equal((0, 0, 0, 0, 1), (correcao.Acertos, correcao.Erros, correcao.Brancos, correcao.Rasuras, correcao.Anuladas));
    }

    [Fact]
    public void Anulada_sem_gabarito_ainda_pontua()
    {
        var prova = Provas.Com(Provas.Questao(1, null, "Matemática", anulada: true));

        Assert.Equal(10m, Corrigir(prova, "A").Nota);
    }

    [Fact]
    public void Exemplo_C_do_contrato_separa_as_disciplinas()
    {
        var prova = Provas.Com(
            Provas.Questao(1, 'A', "LP", 2.5m),
            Provas.Questao(2, 'B', "LP", 2.5m),
            Provas.Questao(3, 'C', "MA", 3m, anulada: true),
            Provas.Questao(4, 'D', "MA", 2m));

        var correcao = Corrigir(prova, "A*-D");

        Assert.Equal(7.50m, correcao.Nota);
        Assert.Equal(
            [
                new DisciplinaCorrigida("LP", 1, 0, 0, 1, 0, 2.5m, 5m, 5.00m),
                new DisciplinaCorrigida("MA", 1, 0, 0, 0, 1, 5m, 5m, 10.00m),
            ],
            correcao.Disciplinas);
    }

    [Fact]
    public void Disciplina_sem_pesos_vale_um_ponto_por_questao_e_segue_a_ordem_das_questoes()
    {
        var prova = Provas.Com(
            Provas.Questao(2, 'A', "MA"),
            Provas.Questao(1, 'A', "LP"),
            Provas.Questao(3, 'A', "LP"),
            Provas.Questao(4, 'A', "LP"));

        var correcao = CorretorDeCartao.Corrigir(prova, Provas.Cartao("AABB"), "1.2");

        Assert.Equal(["LP", "MA"], correcao.Disciplinas.Select(d => d.Disciplina));
        Assert.Equal([1, 2, 3, 4], correcao.Questoes.Select(q => q.Numero));
        var lp = correcao.Disciplinas[0];
        Assert.Equal((1m, 3m, 3.33m), (lp.Pontos, lp.PontosPossiveis, lp.Nota));
    }

    [Fact]
    public void Disciplina_com_peso_zero_tem_nota_zero()
    {
        var prova = Provas.Com(Provas.Questao(1, 'A', "LP", 0m), Provas.Questao(2, 'A', "MA", 2m));

        var correcao = Corrigir(prova, "AA");

        Assert.Equal(0m, correcao.Disciplinas[0].Nota);
        Assert.Equal(2m, correcao.Nota);
    }

    [Theory]
    [InlineData("1.0", "ausente")]
    [InlineData("1.0", "presenteNaoRespondeu")]
    [InlineData("1.1", "ausente")]
    [InlineData("1.1", "presenteNaoRespondeu")]
    [InlineData("1.2", "ausente")]
    [InlineData("1.2", "deficiente")]
    [InlineData("1.2", "abandono")]
    [InlineData("1.2", "transferido")]
    [InlineData("1.3", "deficiente")]
    [InlineData("1.4", "ausente")]
    [InlineData("1.4", "laudadoNaoRealizou")]
    [InlineData("1.4", "transferido")]
    [InlineData("", "transferido")]
    [InlineData(null, "abandono")]
    public void Flag_que_impede_a_correcao_vale_antes_de_tudo(string? versao, string flag)
    {
        var correcao = CorretorDeCartao.Corrigir(Provas.De("AAA"), Provas.Cartao("A?A", marcadas: [flag]), versao);

        Assert.Equal(SituacaoResultado.NaoCorrigido, correcao.Situacao);
        Assert.Equal(flag, correcao.Motivo);
        Assert.Null(correcao.Nota);
        Assert.Null(correcao.NotaMaxima);
        Assert.Null(correcao.Acertos);
        Assert.Null(correcao.Anuladas);
        Assert.Empty(correcao.Questoes);
        Assert.Empty(correcao.Disciplinas);
    }

    [Theory]
    [InlineData("1.0", "transferido")]
    [InlineData("1.1", "deficiente")]
    [InlineData("1.2", "presenteNaoRespondeu")]
    [InlineData("1.4", "deficiente")]
    [InlineData("1.4", "abandono")]
    [InlineData("1.4", "laudadoRealizou")]
    public void Flag_de_outra_versao_nao_impede(string versao, string flag)
    {
        var correcao = CorretorDeCartao.Corrigir(Provas.De("A"), Provas.Cartao("A", marcadas: [flag]), versao);

        Assert.Equal(SituacaoResultado.Corrigido, correcao.Situacao);
    }

    [Fact]
    public void Varias_flags_entram_no_motivo_separadas_por_virgula_sem_diferenciar_caixa()
    {
        var correcao = CorretorDeCartao.Corrigir(
            Provas.De("A"), Provas.Cartao("A", marcadas: ["TRANSFERIDO", "ausente"]), "1.2");

        Assert.Equal("ausente, transferido", correcao.Motivo);
    }

    [Fact]
    public void Flag_que_impede_ainda_pendente_deixa_o_resultado_pendente()
    {
        var correcao = CorretorDeCartao.Corrigir(Provas.De("A"), Provas.Cartao("A", pendentes: ["ausente"]), "1.2");

        Assert.Equal(SituacaoResultado.Pendente, correcao.Situacao);
        Assert.Null(correcao.Nota);
    }

    [Fact]
    public void Flag_que_nao_impede_pendente_nao_segura_a_nota()
    {
        var correcao = CorretorDeCartao.Corrigir(Provas.De("A"), Provas.Cartao("A", pendentes: ["laudadoRealizou"]), "1.4");

        Assert.Equal(SituacaoResultado.Corrigido, correcao.Situacao);
    }

    [Theory]
    [InlineData(EstadoCartao.Recebido)]
    [InlineData(EstadoCartao.Processando)]
    [InlineData(EstadoCartao.RequerRevisao)]
    public void Cartao_ainda_nao_resolvido_fica_pendente_mesmo_com_flag(EstadoCartao estado)
    {
        var correcao = CorretorDeCartao.Corrigir(
            Provas.De("A"), Provas.Cartao("A", estado, marcadas: ["ausente"]), "1.2");

        Assert.Equal(SituacaoResultado.Pendente, correcao.Situacao);
        Assert.Null(correcao.Motivo);
        Assert.Null(correcao.Nota);
    }

    [Theory]
    [InlineData(EstadoCartao.Revisado, SituacaoResultado.Corrigido)]
    [InlineData(EstadoCartao.Erro, SituacaoResultado.Erro)]
    public void Estado_do_cartao_define_a_situacao(EstadoCartao estado, SituacaoResultado esperada)
    {
        var correcao = CorretorDeCartao.Corrigir(Provas.De("A"), Provas.Cartao("A", estado), "1.2");

        Assert.Equal(esperada, correcao.Situacao);
        Assert.Equal(estado == EstadoCartao.Erro ? "erroDeLeitura" : null, correcao.Motivo);
    }

    [Fact]
    public void Resposta_pendente_exclui_o_cartao_da_nota()
    {
        var correcao = Corrigir(Provas.De("AAA"), "A?A");

        Assert.Equal(SituacaoResultado.Pendente, correcao.Situacao);
        Assert.Null(correcao.Nota);
        Assert.Empty(correcao.Questoes);
    }

    [Theory]
    [InlineData("AA")]
    [InlineData("AAAA")]
    [InlineData("")]
    public void Quantidade_de_respostas_diferente_do_gabarito_e_erro_e_nunca_nota_zero(string respostas)
    {
        var correcao = Corrigir(Provas.De("AAA"), respostas);

        Assert.Equal(SituacaoResultado.Erro, correcao.Situacao);
        Assert.Equal("gabaritoDivergente", correcao.Motivo);
        Assert.Null(correcao.Nota);
    }

    [Fact]
    public void Numeros_de_questao_diferentes_dos_do_gabarito_tambem_sao_divergencia()
    {
        var cartao = Provas.Cartao("AA") with { Respostas = [Provas.Resposta(1, 'A'), Provas.Resposta(3, 'A')] };

        Assert.Equal(SituacaoResultado.Erro, CorretorDeCartao.Corrigir(Provas.De("AA"), cartao, "1.2").Situacao);
    }

    [Fact]
    public void Gabarito_incompleto_e_erro()
    {
        var prova = Provas.Com(Provas.Questao(1, 'A', "MA"), Provas.Questao(2, null, "MA"));

        var correcao = Corrigir(prova, "AA");

        Assert.Equal(SituacaoResultado.Erro, correcao.Situacao);
        Assert.Equal("gabaritoIncompleto", correcao.Motivo);
    }

    [Fact]
    public void Recalcular_o_mesmo_cartao_da_o_mesmo_resultado_em_qualquer_ordem()
    {
        var prova = Provas.De("ABCD", 2.5m, 4);
        var cartao = Provas.Cartao("AB*-");
        var embaralhado = cartao with { Respostas = [.. cartao.Respostas.Reverse()] };

        var primeira = CorretorDeCartao.Corrigir(prova, cartao, "1.2");
        var segunda = CorretorDeCartao.Corrigir(prova, embaralhado, "1.2");

        Assert.Equal(primeira.Questoes, segunda.Questoes);
        Assert.Equal(primeira.Disciplinas, segunda.Disciplinas);
        Assert.Equal((primeira.Nota, primeira.Acertos, primeira.Situacao), (segunda.Nota, segunda.Acertos, segunda.Situacao));
    }

    [Theory]
    [InlineData(null, 3, 10)]
    [InlineData(2.5, 3, 7.5)]
    public void Nota_maxima_da_prova(double? peso, int questoes, double esperada)
    {
        var prova = Provas.De(new string('A', questoes), (decimal?)peso);

        Assert.Equal((decimal)esperada, CorretorDeCartao.NotaMaxima(prova));
    }

    [Fact]
    public void Versao_do_gabarito_muda_com_o_que_entra_na_nota_e_nao_com_a_ordem()
    {
        var prova = Provas.De("ABC", 2);

        var mesma = Provas.Com([.. prova.Questoes.Reverse()]);
        var outraLetra = Provas.De("ABD", 2);
        var outroPeso = Provas.De("ABC", 3);
        var anulada = Provas.De("ABC", 2, 1);

        var versao = CorretorDeCartao.VersaoDoGabarito(prova);
        Assert.Equal(64, versao.Length);
        Assert.Equal(versao, CorretorDeCartao.VersaoDoGabarito(mesma));
        Assert.Equal(versao, CorretorDeCartao.VersaoDoGabarito(Provas.De("ABC", 2.000m)));
        Assert.NotEqual(versao, CorretorDeCartao.VersaoDoGabarito(outraLetra));
        Assert.NotEqual(versao, CorretorDeCartao.VersaoDoGabarito(outroPeso));
        Assert.NotEqual(versao, CorretorDeCartao.VersaoDoGabarito(anulada));
    }
}
