using Microsoft.Extensions.Logging;
using NSubstitute;
using SistemaCorrecao.Cadastros.Application.Jobs;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Tenancy.Domain;
using SistemaCorrecao.Testes.Unidade.Apoio;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Cadastros;

public class ImportacaoTestes
{
    private static readonly DateTime Agora = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);

    private readonly CenarioDeCadastros _c = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private ImportacaoAlunos Importacao(EstadoImportacao estado, long? unidade = null)
    {
        var importacao = Cenario.ComId(
            new ImportacaoAlunos(CenarioDeCadastros.Tenant, "alunos.xlsx", 2027, unidade, 2), 50);
        if (estado != EstadoImportacao.Enviada)
        {
            importacao.Mapear(true);
            if (estado != EstadoImportacao.Validando)
            {
                importacao.ConcluirValidacao(2, 0, 0);
                if (estado == EstadoImportacao.Importando)
                {
                    importacao.Confirmar();
                }
            }
        }

        _c.Importacoes.ObterAsync(importacao.PublicId, Arg.Any<CancellationToken>()).Returns(importacao);
        _c.Importacoes.ColunasAsync(50, Arg.Any<CancellationToken>()).Returns(
        [
            .. new[] { "MATRICULA", "NOME", "INEP", "TURMA", "ANO", "TURNO" }
                .Select((nome, i) => new ImportacaoColuna(CenarioDeCadastros.Tenant, 50, i, nome, null, null)),
        ]);
        _c.Turmas.ListarAtivasDoAnoAsync(2027, unidade, Arg.Any<CancellationToken>())
            .Returns([new TurmaParaImportacao(100, 1, "5º ano", "B", Turno.Matutino)]);
        return importacao;
    }

    private static ImportacaoLinha Linha(
        int numero, string matricula, AcaoLinhaImportacao acao = AcaoLinhaImportacao.Incluir, long? aluno = null,
        string? situacao = null, DateOnly? nascimento = null)
        => new(CenarioDeCadastros.Tenant, 50, new LinhaAnalisada(
            new DadosDaLinha(numero, matricula, "Nome Novo", null, "13045600", "B", "5º ano", "Matutino", situacao),
            nascimento,
            ResultadoLinha.Pronta,
            acao,
            aluno,
            100,
            []));

    private void ComLinhas(params ImportacaoLinha[] linhas)
        => _c.Importacoes.LinhasAsync(50, Arg.Any<CancellationToken>()).Returns(linhas);

    private void ComAlunos(params Aluno[] alunos)
        => _c.Alunos.ObterPorMatriculasAsync(Arg.Any<IReadOnlyCollection<string>>(), Arg.Any<CancellationToken>())
            .Returns([.. alunos.Select(a => new AlunoComUnidade(a, 1))]);

    private static SalvarMapeamentoRequest Mapeamento(params (string Campo, string? Coluna)[] ajustes)
    {
        var mapa = new Dictionary<string, string?>
        {
            ["Matricula"] = "MATRICULA", ["Nome"] = "NOME", ["Unidade"] = "INEP",
            ["Turma"] = "TURMA", ["Serie"] = "ANO", ["Turno"] = "TURNO",
        };
        foreach (var (campo, coluna) in ajustes)
        {
            mapa[campo] = coluna;
        }

        return new SalvarMapeamentoRequest(mapa, true);
    }

    private ImportarAlunosJob Importar => new(
        _c.Importacoes, _c.Alunos, _c.Verificacao, _c.Trabalho, _c.Relogio);

    [Theory]
    [InlineData("Matricula", null, "mapeamento.Matricula")]
    [InlineData("Turno", "NAO_EXISTE", "mapeamento.Turno")]
    [InlineData("Apelido", "NOME", "mapeamento.Apelido")]
    public async Task Mapear_ComCampoRuim_DeveUsarAChaveDoCampo(string campo, string? coluna, string chave)
    {
        var importacao = Importacao(EstadoImportacao.Enviada);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.ImportacaoService.MapearAsync(importacao.PublicId, Mapeamento((campo, coluna)), Ct));

        Assert.Equal([chave], erro.Errors!.Keys);
        await _c.Fila.DidNotReceiveWithAnyArgs().EnfileirarAsync(default(NovoJob<ValidarImportacaoParametros>)!, default);
    }

    [Fact]
    public async Task Mapear_Valido_DeveSalvarAntesDeEnfileirarEGuardarOJob()
    {
        var importacao = Importacao(EstadoImportacao.Enviada);
        var job = Guid.NewGuid();
        _c.Fila.EnfileirarAsync(Arg.Any<NovoJob<ValidarImportacaoParametros>>(), Arg.Any<CancellationToken>()).Returns(job);

        var devolvido = await _c.ImportacaoService.MapearAsync(importacao.PublicId, Mapeamento(), Ct);

        Assert.Equal((job, EstadoImportacao.Validando), (devolvido, importacao.Estado));
        Received.InOrder(() =>
        {
            _c.Trabalho.SalvarAsync(Arg.Any<CancellationToken>());
            _c.Fila.EnfileirarAsync(
                Arg.Is<NovoJob<ValidarImportacaoParametros>>(j => j.Tipo == TipoJob.ValidarImportacao
                    && j.ReferenciaId == importacao.PublicId && j.Parametros.ImportacaoId == importacao.PublicId),
                Arg.Any<CancellationToken>());
            _c.Importacoes.DefinirJobAsync(50, job, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Mapear_SemConseguirEnfileirar_DeveVoltarAEnviada()
    {
        var importacao = Importacao(EstadoImportacao.Validada);
        _c.Fila.EnfileirarAsync(Arg.Any<NovoJob<ValidarImportacaoParametros>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Guid>(new InvalidOperationException("fila fora do ar")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _c.ImportacaoService.MapearAsync(importacao.PublicId, Mapeamento(), Ct));

        Assert.Equal(EstadoImportacao.Enviada, importacao.Estado);
        await _c.Trabalho.Received().SalvarAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Confirmar_SemConseguirEnfileirar_DeveVoltarAValidada()
    {
        var importacao = Importacao(EstadoImportacao.Validada);
        ComLinhas(Linha(2, "M-1"));
        ComAlunos();
        _c.Fila.EnfileirarAsync(Arg.Any<NovoJob<ImportarAlunosParametros>>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<Guid>(new InvalidOperationException("fila fora do ar")));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _c.ImportacaoService.ConfirmarAsync(importacao.PublicId, new ConfirmarImportacaoRequest(false), Ct));

        Assert.Equal(EstadoImportacao.Validada, importacao.Estado);
        await _c.Trabalho.Received().SalvarAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Obter_DeOutraUnidadeComAcessoRestrito_DeveResponderNaoEncontrado()
    {
        var importacao = Importacao(EstadoImportacao.Enviada, unidade: null);
        _c.Autenticar(unidade: 1);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.ImportacaoService.ObterAsync(importacao.PublicId, Ct));

        Assert.Equal(404, erro.Status);
    }

    [Fact]
    public async Task Confirmar_ComMatriculaCadastradaDepoisDaConferencia_DeveExigirNovaConferencia()
    {
        var importacao = Importacao(EstadoImportacao.Validada);
        ComLinhas(Linha(2, "A1"));
        ComAlunos(_c.NovoAluno(5, "A1"));

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.ImportacaoService.ConfirmarAsync(importacao.PublicId, new ConfirmarImportacaoRequest(false), Ct));

        Assert.Equal((409, "estado-invalido"), (erro.Status, erro.Codigo));
        await _c.Trabalho.DidNotReceive().SalvarAsync(Arg.Any<CancellationToken>());
        await _c.Fila.DidNotReceiveWithAnyArgs().EnfileirarAsync(default(NovoJob<ImportarAlunosParametros>)!, default);
    }

    [Theory]
    [InlineData(EstadoImportacao.Enviada)]
    [InlineData(EstadoImportacao.Validando)]
    [InlineData(EstadoImportacao.Importando)]
    public async Task Confirmar_SemConferenciaConcluida_DeveResponderEstadoInvalido(EstadoImportacao estado)
    {
        var importacao = Importacao(estado);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(
            () => _c.ImportacaoService.ConfirmarAsync(importacao.PublicId, new ConfirmarImportacaoRequest(null), Ct));

        Assert.Equal("estado-invalido", erro.Codigo);
    }

    private ImportacaoAlunos ParaExpurgo(EstadoImportacao estado)
    {
        var importacao = Importacao(estado);
        _c.Clientes.ObterPorIdAsync(CenarioDeCadastros.Tenant, Arg.Any<CancellationToken>())
            .Returns(new Cliente(1, "Cliente A", "cliente-a", "a.app", Tema.Vazio));
        _c.Importacoes.ListarParaExpurgoAsync(default, default, default)
            .ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<ImportacaoAlunos>>([importacao]));
        return importacao;
    }

    private void ArquivoNaoApaga()
        => _c.Armazenamento.ApagarAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("disco cheio")));

    [Theory]
    [InlineData(EstadoImportacao.Enviada)]
    [InlineData(EstadoImportacao.Validada)]
    public async Task Expurgo_CancelaAAbandonadaEApagaOArquivoAntesDeMarcar(EstadoImportacao estado)
    {
        var importacao = ParaExpurgo(estado);

        await _c.ImportacaoService.ExecutarAsync(Ct);

        var agora = _c.Relogio.GetUtcNow().UtcDateTime;
        await _c.Importacoes.Received(1).ListarParaExpurgoAsync(agora.AddDays(-30), agora.AddDays(-7), Ct);
        Assert.Equal((EstadoImportacao.Cancelada, true), (importacao.Estado, importacao.ConteudoApagado));
        Received.InOrder(() =>
        {
            _c.Armazenamento.ApagarAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
            _c.Importacoes.ApagarConteudoAsync(50, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task Expurgo_SemConseguirApagarOArquivo_NaoMarcaERegistraOLog()
    {
        var importacao = ParaExpurgo(EstadoImportacao.Validada);
        ArquivoNaoApaga();

        await _c.ImportacaoService.ExecutarAsync(Ct);

        Assert.Equal((EstadoImportacao.Validada, false), (importacao.Estado, importacao.ConteudoApagado));
        await _c.Importacoes.DidNotReceiveWithAnyArgs().ApagarConteudoAsync(default, default);
        Assert.Equal([LogLevel.Error], _c.Log.Niveis);
    }

    [Fact]
    public async Task Cancelar_SemConseguirApagarOArquivo_CancelaSemMarcarComoExpurgada()
    {
        var importacao = ParaExpurgo(EstadoImportacao.Validada);
        ArquivoNaoApaga();

        await _c.ImportacaoService.CancelarAsync(importacao.PublicId, Ct);

        Assert.Equal((EstadoImportacao.Cancelada, false), (importacao.Estado, importacao.ConteudoApagado));
        await _c.Trabalho.Received().SalvarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportarAlunos_AoAtualizar_NaoDeveApagarOQueVeioVazio()
    {
        var importacao = Importacao(EstadoImportacao.Importando);
        var existente = _c.NovoAluno(5, "A1");
        ComLinhas(Linha(2, "A1", AcaoLinhaImportacao.Atualizar, aluno: 5), Linha(3, "A2"));
        ComAlunos(existente);
        List<Aluno> incluidos = [];
        _c.Alunos.When(a => a.Adicionar(Arg.Any<Aluno>())).Do(c => incluidos.Add(c.Arg<Aluno>()));

        await Importar.ExecutarAsync(
            new ImportarAlunosParametros(importacao.PublicId, false), Substitute.For<IContextoJob>(), Ct);

        Assert.Equal(("Nome Novo", new DateOnly(2016, 1, 2), SituacaoAluno.Transferido),
            (existente.Nome, existente.DataNascimento, existente.Situacao));
        var novo = Assert.Single(incluidos);
        Assert.Equal(("A2", 100L, SituacaoAluno.Ativo), (novo.Matricula, novo.TurmaId, novo.Situacao));
        Assert.Equal((EstadoImportacao.Concluida, 2), (importacao.Estado, importacao.Importadas));
    }

    [Fact]
    public async Task ImportarAlunos_JaConcluida_NaoDeveGravarDeNovo()
    {
        var importacao = Importacao(EstadoImportacao.Importando);
        importacao.ConcluirImportacao(1, Agora);

        await Importar.ExecutarAsync(
            new ImportarAlunosParametros(importacao.PublicId, false), Substitute.For<IContextoJob>(), Ct);

        _c.Alunos.DidNotReceive().Adicionar(Arg.Any<Aluno>());
        await _c.Trabalho.DidNotReceive().SalvarAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ImportarAlunos_ComCadastrosMudados_DeveFalharSemRepetir()
    {
        var importacao = Importacao(EstadoImportacao.Importando);
        ComLinhas(Linha(2, "A1"));
        ComAlunos(_c.NovoAluno(5, "A1"));

        await Assert.ThrowsAsync<FalhaPermanenteException>(() => Importar.ExecutarAsync(
            new ImportarAlunosParametros(importacao.PublicId, false), Substitute.For<IContextoJob>(), Ct));

        await Importar.AoFalharAsync(
            new ImportarAlunosParametros(importacao.PublicId, false), Substitute.For<IContextoJob>(), Ct);
        Assert.Equal(EstadoImportacao.Falhou, importacao.Estado);
    }
}
