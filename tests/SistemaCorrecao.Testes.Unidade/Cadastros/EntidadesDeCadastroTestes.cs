using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Cadastros;

public class EntidadesDeCadastroTestes
{
    private static readonly DateTime Agora = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    private static Turma NovaTurma() => new(1, 7, 3, 2027, " 5º ano ", " B ", Turno.Matutino);

    private static ImportacaoAlunos NovaImportacao() => new(1, "alunos.xlsx", 2027, null, 10);

    [Fact]
    public void Turma_AoNascer_DeveApararTextosEFicarAtiva()
    {
        var turma = NovaTurma();

        Assert.Equal(("5º ano", "B", true, 7), (turma.Serie, turma.Nome, turma.Ativo, turma.Codigo));
        Assert.Equal("5º ano B", turma.Rotulo);
    }

    [Theory]
    [InlineData(1999, "5º ano", "B", "anoLetivo")]
    [InlineData(2101, "5º ano", "B", "anoLetivo")]
    [InlineData(2027, "  ", "B", "serie")]
    [InlineData(2027, "5º ano", "", "nome")]
    [InlineData(2027, "5º ano", "1234567890123456789012345678901", "nome")]
    public void Turma_ComCampoForaDaRegra_DeveRecusarNoCampo(int ano, string serie, string nome, string campo)
    {
        var erro = Assert.Throws<ErroAplicacaoException>(() => new Turma(1, 1, 3, ano, serie, nome, Turno.Matutino));

        Assert.Contains(campo, erro.Errors!.Keys);
    }

    [Fact]
    public void Desativar_TurmaComAlunoAtivo_DeveResponderTurmaComAlunos()
    {
        var turma = NovaTurma();

        var erro = Assert.Throws<ErroAplicacaoException>(() => turma.Desativar(temAlunoAtivo: true));

        Assert.Equal((409, "turma-com-alunos"), (erro.Status, erro.Codigo));
        Assert.True(turma.Ativo);
        turma.Desativar(temAlunoAtivo: false);
        Assert.False(turma.Ativo);
    }

    [Theory]
    [InlineData("2019004471", true)]
    [InlineData("AB.12/3-x", true)]
    [InlineData("", false)]
    [InlineData("123 456", false)]
    [InlineData("12;34", false)]
    [InlineData("123456789012345678901", false)]
    [InlineData("123\n", false)]
    public void MatriculaValida_ComDiferentesTextos_DeveSeguirAExpressaoDoContrato(string matricula, bool valida)
        => Assert.Equal(valida, RegrasCadastros.MatriculaValida(matricula));

    [Theory]
    [InlineData("Li", false)]
    [InlineData("Ana", true)]
    public void NomeDeAlunoValido_ComDiferentesTamanhos_DeveExigirDeTresACentoECinquenta(string nome, bool valido)
        => Assert.Equal(valido, RegrasCadastros.NomeDeAlunoValido(nome));

    [Fact]
    public void DataNascimentoValida_ForaDe1900AteHoje_NaoDeveSerAceita()
    {
        var hoje = new DateOnly(2026, 12, 21);

        Assert.True(RegrasCadastros.DataNascimentoValida(hoje, hoje));
        Assert.True(RegrasCadastros.DataNascimentoValida(new DateOnly(1900, 1, 1), hoje));
        Assert.False(RegrasCadastros.DataNascimentoValida(hoje.AddDays(1), hoje));
        Assert.False(RegrasCadastros.DataNascimentoValida(new DateOnly(1899, 12, 31), hoje));
    }

    [Fact]
    public void Aluno_ComMatriculaInvalida_DeveRecusarNoCampo()
    {
        var erro = Assert.Throws<ErroAplicacaoException>(
            () => new Aluno(1, "12;34", "Ana Exemplo", null, 5, SituacaoAluno.Ativo));

        Assert.Contains("matricula", erro.Errors!.Keys);
    }

    [Fact]
    public void Importacao_NoCaminhoFeliz_DeveSeguirEnviadaValidandoValidadaImportandoConcluida()
    {
        var importacao = NovaImportacao();
        Assert.Equal(EstadoImportacao.Enviada, importacao.Estado);

        importacao.Mapear(atualizarExistentes: true);
        Assert.Equal((EstadoImportacao.Validando, true), (importacao.Estado, importacao.AtualizarExistentes));
        importacao.ConcluirValidacao(prontas: 6, avisos: 1, erros: 3);
        Assert.Equal((EstadoImportacao.Validada, 6, 1, 3),
            (importacao.Estado, importacao.Prontas, importacao.Avisos, importacao.Erros));

        // Remapear zera a conferência anterior.
        importacao.Mapear(atualizarExistentes: false);
        Assert.Equal((0, 0, 0), (importacao.Prontas, importacao.Avisos, importacao.Erros));
        importacao.ConcluirValidacao(7, 0, 3);

        importacao.Confirmar();
        Assert.Equal(EstadoImportacao.Importando, importacao.Estado);
        importacao.ConcluirImportacao(7, Agora);
        Assert.Equal((EstadoImportacao.Concluida, 7, Agora), (importacao.Estado, importacao.Importadas, importacao.FinalizadaEm));
    }

    [Theory]
    [InlineData(EstadoImportacao.Validando)]
    [InlineData(EstadoImportacao.Importando)]
    [InlineData(EstadoImportacao.Concluida)]
    [InlineData(EstadoImportacao.Cancelada)]
    public void Cancelar_ForaDeEnviadaValidadaOuFalhou_DeveResponderEstadoInvalido(EstadoImportacao estado)
    {
        var importacao = NoEstado(estado);

        var erro = Assert.Throws<ErroAplicacaoException>(() => importacao.Cancelar(Agora));

        Assert.Equal("estado-invalido", erro.Codigo);
    }

    [Theory]
    [InlineData(EstadoImportacao.Enviada)]
    [InlineData(EstadoImportacao.Validada)]
    [InlineData(EstadoImportacao.Falhou)]
    public void Cancelar_EmEstadoPermitido_DeveCancelarEFinalizar(EstadoImportacao estado)
    {
        var importacao = NoEstado(estado);

        importacao.Cancelar(Agora);

        Assert.Equal((EstadoImportacao.Cancelada, Agora), (importacao.Estado, importacao.FinalizadaEm));
    }

    [Theory]
    [InlineData(EstadoImportacao.Validando)]
    [InlineData(EstadoImportacao.Importando)]
    [InlineData(EstadoImportacao.Concluida)]
    [InlineData(EstadoImportacao.Falhou)]
    [InlineData(EstadoImportacao.Cancelada)]
    public void Mapear_ForaDeEnviadaOuValidada_DeveResponderEstadoInvalido(EstadoImportacao estado)
        => Assert.Equal("estado-invalido", Assert.Throws<ErroAplicacaoException>(() => NoEstado(estado).Mapear(false)).Codigo);

    [Fact]
    public void Retomar_JobReprocessado_DeveVoltarSoDeFalhou()
    {
        var importacao = NoEstado(EstadoImportacao.Falhou);

        importacao.Retomar(EstadoImportacao.Importando);

        Assert.Equal((EstadoImportacao.Importando, (DateTime?)null), (importacao.Estado, importacao.FinalizadaEm));
        Assert.Throws<ErroAplicacaoException>(() => NoEstado(EstadoImportacao.Validada).Retomar(EstadoImportacao.Validando));
    }

    [Fact]
    public void CadaTransicao_DeveIncrementarAVersaoDeConcorrencia()
    {
        var importacao = NovaImportacao();
        var antes = importacao.Versao;

        importacao.Mapear(false);

        Assert.Equal(antes + 1, importacao.Versao);
    }

    private static ImportacaoAlunos NoEstado(EstadoImportacao estado)
    {
        var importacao = NovaImportacao();
        if (estado == EstadoImportacao.Enviada)
        {
            return importacao;
        }

        if (estado == EstadoImportacao.Cancelada)
        {
            importacao.Cancelar(Agora);
            return importacao;
        }

        importacao.Mapear(false);
        if (estado == EstadoImportacao.Validando)
        {
            return importacao;
        }

        if (estado == EstadoImportacao.Falhou)
        {
            importacao.Falhar(Agora);
            return importacao;
        }

        importacao.ConcluirValidacao(1, 0, 0);
        if (estado == EstadoImportacao.Validada)
        {
            return importacao;
        }

        importacao.Confirmar();
        if (estado == EstadoImportacao.Concluida)
        {
            importacao.ConcluirImportacao(1, Agora);
        }

        return importacao;
    }
}
