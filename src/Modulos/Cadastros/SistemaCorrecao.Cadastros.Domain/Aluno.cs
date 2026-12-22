using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Cadastros.Domain;

/// <summary>A unidade e o ano letivo do aluno são os da turma atual.</summary>
public sealed class Aluno : EntidadeDeTenant
{
    public Aluno(long tenantId, string matricula, string nome, DateOnly? dataNascimento, long turmaId, SituacaoAluno situacao)
        : base(tenantId)
        => Atualizar(matricula, nome, dataNascimento, turmaId, situacao);

    private Aluno()
    {
    }

    public string Matricula { get; private set; } = string.Empty;

    public string Nome { get; private set; } = string.Empty;

    public DateOnly? DataNascimento { get; private set; }

    public long TurmaId { get; private set; }

    public SituacaoAluno Situacao { get; private set; }

    public bool Ativo { get; private set; } = true;

    public void Atualizar(string matricula, string nome, DateOnly? dataNascimento, long turmaId, SituacaoAluno situacao)
    {
        var matriculaAceita = RegrasCadastros.Exigir(
            matricula, RegrasCadastros.MatriculaValida, "matricula", RegrasCadastros.MensagemMatricula);
        var nomeAceito = RegrasCadastros.Exigir(
            nome, RegrasCadastros.NomeDeAlunoValido, "nome", RegrasCadastros.MensagemNomeDeAluno);
        Matricula = matriculaAceita;
        Nome = nomeAceito;
        DataNascimento = dataNascimento;
        TurmaId = turmaId;
        Situacao = situacao;
    }

    public void Ativar() => Ativo = true;

    public void Desativar() => Ativo = false;
}
