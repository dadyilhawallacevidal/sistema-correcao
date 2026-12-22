using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Cadastros;

public class AnaliseDeImportacaoTestes
{
    private const long Monte = 1;
    private const long Rio = 2;

    private static readonly DateOnly Hoje = new(2026, 12, 21);

    private static ContextoDaAnalise Contexto(
        bool atualizar = false,
        long? escopo = null,
        Dictionary<string, AlunoExistente>? existentes = null)
        => new(
            [new(Monte, "E.M. Monte Alegre", "13045600"), new(Rio, "E.M. Rio Negro", "13045702")],
            [
                new(10, Monte, "5º ano", "B", Turno.Matutino),
                new(11, Monte, "5º ano", "A", Turno.Vespertino),
                new(20, Rio, "5º ano", "B", Turno.Matutino),
            ],
            new Dictionary<string, AlunoExistente>(existentes ?? [], StringComparer.OrdinalIgnoreCase),
            atualizar,
            escopo,
            Hoje);

    private static DadosDaLinha Linha(
        int numero = 2,
        string? matricula = "2027000001",
        string? nome = "Daniel Exemplo",
        string? nascimento = "12/03/2016",
        string? unidade = "13045600",
        string? turma = "B",
        string? serie = "5º ano",
        string? turno = "Matutino",
        string? situacao = "Ativo")
        => new(numero, matricula, nome, nascimento, unidade, turma, serie, turno, situacao);

    private static LinhaAnalisada Uma(DadosDaLinha linha, ContextoDaAnalise? contexto = null)
        => AnaliseDeImportacao.Analisar([linha], contexto ?? Contexto()).Single();

    [Fact]
    public void Analisar_LinhaCompleta_DeveFicarProntaParaIncluir()
    {
        var linha = Uma(Linha());

        Assert.Equal((ResultadoLinha.Pronta, AcaoLinhaImportacao.Incluir), (linha.Resultado, linha.Acao));
        Assert.Equal((10L, (long?)null, new DateOnly(2016, 3, 12)), (linha.TurmaId, linha.AlunoId, linha.DataNascimento));
        Assert.Empty(linha.Mensagens);
    }

    [Theory]
    [InlineData("e.m. monte alegre", "b", "5º ANO", "matutino")]
    [InlineData("E.M. MONTE ALEGRE", "B", "5º ano", "MATUTINO")]
    public void Analisar_UnidadePeloNome_DeveCasarSemDiferenciarCaixaNemAcento(string unidade, string turma, string serie, string turno)
        => Assert.Equal(10L, Uma(Linha(unidade: unidade, turma: turma, serie: serie, turno: turno)).TurmaId);

    [Theory]
    [InlineData(null, "matricula", "Matrícula vazia.")]
    [InlineData("12;3", "matricula", "Matrícula inválida.")]
    public void Analisar_MatriculaRuim_DeveSerErro(string? matricula, string campo, string texto)
    {
        var linha = Uma(Linha(matricula: matricula));

        Assert.Equal((ResultadoLinha.Erro, AcaoLinhaImportacao.Ignorar), (linha.Resultado, linha.Acao));
        Assert.Equal(new MensagemDaLinha(campo, texto), Assert.Single(linha.Mensagens));
    }

    [Fact]
    public void Analisar_NomeInvalido_DeveSerErro()
        => Assert.Equal("nome", Assert.Single(Uma(Linha(nome: "Li")).Mensagens).Campo);

    [Fact]
    public void Analisar_MatriculaRepetidaNoArquivo_DeveErrarSoAsOcorrenciasSeguintes()
    {
        var linhas = AnaliseDeImportacao.Analisar(
            [Linha(2, "AB1"), Linha(3, "ab1"), Linha(4, "AB1")], Contexto());

        Assert.Equal(
            [ResultadoLinha.Pronta, ResultadoLinha.Erro, ResultadoLinha.Erro],
            linhas.Select(l => l.Resultado));
    }

    [Theory]
    [InlineData("13099999", "B", "unidade", "Unidade inexistente ou fora do seu acesso.")]
    [InlineData("13045600", "C", "turma", "Turma não cadastrada.")]
    public void Analisar_UnidadeOuTurmaInexistente_DeveSerErro(string unidade, string turma, string campo, string texto)
        => Assert.Equal(
            new MensagemDaLinha(campo, texto), Assert.Single(Uma(Linha(unidade: unidade, turma: turma)).Mensagens));

    [Fact]
    public void Analisar_TurnoDiferenteDaTurma_DeveDizerTurmaNaoCadastrada()
        => Assert.Equal("turma", Assert.Single(Uma(Linha(turno: "Noturno")).Mensagens).Campo);

    [Fact]
    public void Analisar_MatriculaJaCadastradaSemAtualizar_DeveSerErro()
    {
        var existentes = new Dictionary<string, AlunoExistente> { ["2027000001"] = new(99, Monte) };

        var linha = Uma(Linha(), Contexto(existentes: existentes));

        Assert.Equal(ResultadoLinha.Erro, linha.Resultado);
        Assert.Equal("Matrícula já cadastrada.", Assert.Single(linha.Mensagens).Texto);
    }

    [Fact]
    public void Analisar_MatriculaJaCadastradaComAtualizar_DeveSerAvisoDeAtualizacao()
    {
        var existentes = new Dictionary<string, AlunoExistente> { ["2027000001"] = new(99, Rio) };

        var linha = Uma(Linha(), Contexto(atualizar: true, existentes: existentes));

        Assert.Equal((ResultadoLinha.Aviso, AcaoLinhaImportacao.Atualizar, (long?)99), (linha.Resultado, linha.Acao, linha.AlunoId));
    }

    [Fact]
    public void Analisar_AlunoExistenteDeOutraUnidadeComEscopo_DeveSerErro()
    {
        var existentes = new Dictionary<string, AlunoExistente> { ["2027000001"] = new(99, Rio) };

        var linha = Uma(Linha(), Contexto(atualizar: true, escopo: Monte, existentes: existentes));

        Assert.Equal(ResultadoLinha.Erro, linha.Resultado);
        Assert.Equal("Matrícula de aluno de outra unidade.", Assert.Single(linha.Mensagens).Texto);
    }

    [Theory]
    [InlineData("31/02/2016")]
    [InlineData("12/03/1899")]
    [InlineData("12/03/2030")]
    [InlineData("ontem")]
    public void Analisar_DataInvalida_DeveAvisarEIgnorarAData(string data)
    {
        var linha = Uma(Linha(nascimento: data));

        Assert.Equal((ResultadoLinha.Aviso, (DateOnly?)null), (linha.Resultado, linha.DataNascimento));
        Assert.Equal("dataNascimento", Assert.Single(linha.Mensagens).Campo);
    }

    [Theory]
    [InlineData("2016-03-12")]
    [InlineData("12/3/2016")]
    public void Analisar_DataIsoOuBrasileira_DeveSerAceita(string data)
        => Assert.Equal(new DateOnly(2016, 3, 12), Uma(Linha(nascimento: data)).DataNascimento);

    [Fact]
    public void Analisar_SituacaoDesconhecida_DeveAvisar()
    {
        var linha = Uma(Linha(situacao: "Licença"));

        Assert.Equal(ResultadoLinha.Aviso, linha.Resultado);
        Assert.Equal("situacao", Assert.Single(linha.Mensagens).Campo);
    }

    [Fact]
    public void Analisar_ComErroEAviso_DeveListarSoOsErros()
    {
        var linha = Uma(Linha(nome: "Li", situacao: "Licença"));

        Assert.Equal(ResultadoLinha.Erro, linha.Resultado);
        Assert.Equal("nome", Assert.Single(linha.Mensagens).Campo);
    }
}
