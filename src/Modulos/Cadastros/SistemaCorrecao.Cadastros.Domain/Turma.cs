using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Helpers;

namespace SistemaCorrecao.Cadastros.Domain;

public sealed class Turma : EntidadeDeTenant
{
    public Turma(long tenantId, int codigo, long unidadeId, int anoLetivo, string serie, string nome, Turno turno)
        : base(tenantId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(codigo);
        Codigo = codigo;
        UnidadeId = unidadeId;
        Atualizar(anoLetivo, serie, nome, turno);
    }

    private Turma()
    {
    }

    /// <summary>Sequencial por cliente; é o número da turma no QR.</summary>
    public int Codigo { get; private set; }

    /// <summary>Imutável: trocar de unidade é criar outra turma.</summary>
    public long UnidadeId { get; private set; }

    public int AnoLetivo { get; private set; }

    public string Serie { get; private set; } = string.Empty;

    public string Nome { get; private set; } = string.Empty;

    public Turno Turno { get; private set; }

    public bool Ativo { get; private set; } = true;

    /// <summary>Como a turma aparece ao lado do aluno (ex.: <c>5º ano B</c>).</summary>
    public string Rotulo => TurmaHelper.Rotulo(Serie, Nome);

    public void Atualizar(int anoLetivo, string serie, string nome, Turno turno)
    {
        if (!RegrasCadastros.AnoLetivoValido(anoLetivo))
        {
            throw Erro.Validacao("anoLetivo", RegrasCadastros.MensagemAnoLetivo);
        }

        var serieAceita = RegrasCadastros.Exigir(serie, RegrasCadastros.SerieValida, "serie", RegrasCadastros.MensagemSerie);
        var nomeAceito = RegrasCadastros.Exigir(
            nome, RegrasCadastros.NomeDaTurmaValido, "nome", RegrasCadastros.MensagemNomeDaTurma);
        AnoLetivo = anoLetivo;
        Serie = serieAceita;
        Nome = nomeAceito;
        Turno = turno;
    }

    public void Ativar() => Ativo = true;

    public void Desativar(bool temAlunoAtivo)
    {
        if (temAlunoAtivo)
        {
            throw Erro.TurmaComAlunos();
        }

        Ativo = false;
    }
}
