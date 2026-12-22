namespace SistemaCorrecao.Cadastros.Application.Portas;

/// <summary>Limites da planilha de alunos (contrato do piloto, item 11).</summary>
/// <param name="MaximoDeLinhas">Linhas de aluno, sem contar o cabeçalho.</param>
/// <param name="MaximoDeColunas">Colunas com título.</param>
/// <param name="MaximoDescompactado">Bytes do XLSX depois de descompactado (proteção contra bomba de zip).</param>
public sealed record LimitesDePlanilha(
    int MaximoDeLinhas = 50_000,
    int MaximoDeColunas = 200,
    long MaximoDescompactado = 100L * 1024 * 1024);

/// <param name="Numero">Linha na planilha (o cabeçalho é a 1).</param>
/// <param name="Valores">Um por coluna, na ordem delas; célula vazia é nulo.</param>
public sealed record LinhaDePlanilha(int Numero, IReadOnlyList<string?> Valores);

public sealed record Planilha(IReadOnlyList<string> Colunas, IReadOnlyList<LinhaDePlanilha> Linhas);

public interface ILeitorDePlanilha
{
    /// <summary>
    /// Primeira aba, cabeçalho na linha 1. O tipo é conferido pelo conteúdo: 415 se não for XLSX,
    /// 413 se grande demais descompactado, 400 sem cabeçalho, sem linhas ou acima do limite.
    /// </summary>
    Planilha Ler(Stream conteudo);
}
