using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Avaliacoes.Domain;

/// <summary>Quem recebe cartão e entra na lista de presença (contrato, 1.1).</summary>
public static class Elegibilidade
{
    public static bool RecebeCartao(bool ativo, SituacaoAluno situacao)
        => ativo && situacao is not (SituacaoAluno.Transferido or SituacaoAluno.Abandono);
}
