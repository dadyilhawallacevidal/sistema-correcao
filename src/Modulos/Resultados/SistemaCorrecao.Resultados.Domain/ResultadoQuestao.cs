using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Resultados.Contracts;

namespace SistemaCorrecao.Resultados.Domain;

/// <summary>Uma linha por questão e por aluno (RF-69).</summary>
public sealed class ResultadoQuestao : IDeTenant, IAuditavel
{
    public const int DisciplinaMaximo = 60;
    public const int AssuntoMaximo = 150;

    internal ResultadoQuestao(QuestaoCorrigida questao)
    {
        Numero = questao.Numero;
        Disciplina = questao.Disciplina;
        Assunto = questao.Assunto;
        Tipo = questao.Tipo;
        Resposta = questao.Resposta;
        Gabarito = questao.Gabarito;
        Peso = questao.Peso;
        Classe = questao.Classe;
        Pontos = questao.Pontos;
        Revisada = questao.Revisada;
    }

    private ResultadoQuestao()
    {
    }

    public long Id { get; private set; }

    public long TenantId { get; private set; }

    public long ResultadoId { get; private set; }

    public int Numero { get; private set; }

    public string Disciplina { get; private set; } = string.Empty;

    public string? Assunto { get; private set; }

    public TipoResposta Tipo { get; private set; }

    public char? Resposta { get; private set; }

    public char? Gabarito { get; private set; }

    public decimal? Peso { get; private set; }

    public ClasseQuestao Classe { get; private set; }

    public decimal Pontos { get; private set; }

    public bool Revisada { get; private set; }

    public DateTime CriadoEm { get; private set; }

    public DateTime AtualizadoEm { get; private set; }
}

public sealed class ResultadoDisciplina : IDeTenant, IAuditavel
{
    internal ResultadoDisciplina(DisciplinaCorrigida disciplina)
    {
        Disciplina = disciplina.Disciplina;
        Acertos = disciplina.Acertos;
        Erros = disciplina.Erros;
        Brancos = disciplina.Brancos;
        Rasuras = disciplina.Rasuras;
        Anuladas = disciplina.Anuladas;
        Pontos = disciplina.Pontos;
        PontosPossiveis = disciplina.PontosPossiveis;
        Nota = disciplina.Nota;
    }

    private ResultadoDisciplina()
    {
    }

    public long Id { get; private set; }

    public long TenantId { get; private set; }

    public long ResultadoId { get; private set; }

    public string Disciplina { get; private set; } = string.Empty;

    public int Acertos { get; private set; }

    public int Erros { get; private set; }

    public int Brancos { get; private set; }

    public int Rasuras { get; private set; }

    public int Anuladas { get; private set; }

    public decimal Pontos { get; private set; }

    public decimal PontosPossiveis { get; private set; }

    public decimal Nota { get; private set; }

    public DateTime CriadoEm { get; private set; }

    public DateTime AtualizadoEm { get; private set; }
}
