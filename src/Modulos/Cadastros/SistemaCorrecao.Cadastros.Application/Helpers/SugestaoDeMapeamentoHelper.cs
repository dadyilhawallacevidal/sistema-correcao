using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Cadastros.Domain.Helpers;

namespace SistemaCorrecao.Cadastros.Application.Helpers;

public static class SugestaoDeMapeamentoHelper
{
    // Em ordem de preferência: com INEP e nome da escola na planilha, o INEP ganha.
    private static readonly (CampoImportacao Campo, string[] Titulos)[] Conhecidos =
    [
        (CampoImportacao.Matricula, ["MATRICULA", "NUMEROMATRICULA", "NUMMATRICULA", "MATRICULAALUNO", "RA", "REGISTRO"]),
        (CampoImportacao.Nome, ["NOME", "NOMEDOALUNO", "NOMEALUNO", "ALUNO", "ESTUDANTE"]),
        (CampoImportacao.DataNascimento,
            ["DATANASCIMENTO", "DATADENASCIMENTO", "DATANASC", "DTNASC", "DTNASCIMENTO", "NASCIMENTO"]),
        (CampoImportacao.Unidade, ["INEP", "CODIGOINEP", "UNIDADE", "ESCOLA", "NOMEDAESCOLA"]),
        (CampoImportacao.Turma, ["TURMA", "NOMEDATURMA"]),
        (CampoImportacao.Serie, ["SERIE", "ANOSERIE", "ETAPA", "ANOESCOLAR", "ANO"]),
        (CampoImportacao.Turno, ["TURNO", "PERIODO"]),
        (CampoImportacao.Situacao, ["SITUACAO", "SITUACAODOALUNO", "STATUS"]),
    ];

    /// <summary>Liga cada campo à coluna de título conhecido, sem diferenciar acento, caixa e pontuação.</summary>
    public static IReadOnlyDictionary<CampoImportacao, string> Sugerir(IReadOnlyList<string> colunas)
    {
        var porTitulo = colunas.ToLookup(Chave);
        var sugestao = new Dictionary<CampoImportacao, string>();
        foreach (var (campo, titulos) in Conhecidos)
        {
            var coluna = titulos.SelectMany(t => porTitulo[t]).FirstOrDefault();
            if (coluna is not null)
            {
                sugestao[campo] = coluna;
            }
        }

        return sugestao;
    }

    private static string Chave(string titulo)
        => string.Concat(TextoComparavelHelper.Chave(titulo).Where(char.IsLetterOrDigit));
}
