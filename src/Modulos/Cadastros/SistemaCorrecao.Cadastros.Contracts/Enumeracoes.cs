namespace SistemaCorrecao.Cadastros.Contracts;

/// <summary>Estados da importação de alunos (contrato do piloto, 2.6).</summary>
public enum EstadoImportacao
{
    Enviada,
    Validando,
    Validada,
    Importando,
    Concluida,
    Falhou,
    Cancelada,
}

/// <summary>Campos que o operador liga a uma coluna da planilha.</summary>
public enum CampoImportacao
{
    Matricula,
    Nome,
    DataNascimento,
    Unidade,
    Turma,
    Serie,
    Turno,
    Situacao,
}

public enum ResultadoLinha
{
    Pronta,
    Aviso,
    Erro,
}

public enum AcaoLinhaImportacao
{
    Incluir,
    Atualizar,
    Ignorar,
}
