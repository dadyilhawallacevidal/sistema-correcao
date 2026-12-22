namespace SistemaCorrecao.Testes.Integracao.Cadastros;

public sealed class RotasCadastros : CoberturaDeRotas
{
    public override IReadOnlyList<string> Rotas =>
    [
        "GET turmas",
        "GET turmas/{id}",
        "POST turmas",
        "PUT turmas/{id}",
        "DELETE turmas/{id}",
        "GET alunos",
        "GET alunos/{id}",
        "POST alunos",
        "PUT alunos/{id}",
        "DELETE alunos/{id}",
        "POST importacoes-alunos",
        "GET importacoes-alunos/{id}",
        "PUT importacoes-alunos/{id}/mapeamento",
        "GET importacoes-alunos/{id}/linhas",
        "GET importacoes-alunos/{id}/relatorio.csv",
        "POST importacoes-alunos/{id}/confirmar",
        "DELETE importacoes-alunos/{id}",
    ];
}
