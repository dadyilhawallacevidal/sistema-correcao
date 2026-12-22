namespace SistemaCorrecao.Resultados.Contracts;

/// <summary>Situação do resultado (contrato, 1.5). <c>SemCartao</c> só existe na resposta da API: não é gravado.</summary>
public enum SituacaoResultado
{
    Corrigido,
    NaoCorrigido,
    Pendente,
    Erro,
    SemCartao,
}

/// <summary>Classe da questão, na ordem de precedência do contrato, 5.2.</summary>
public enum ClasseQuestao
{
    Acerto,
    Erro,
    Branco,
    Rasura,
    Anulada,
}
