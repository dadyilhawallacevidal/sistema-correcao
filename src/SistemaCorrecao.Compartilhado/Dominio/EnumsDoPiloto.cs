namespace SistemaCorrecao.Compartilhado.Dominio;

// Enums que atravessam módulos (contrato do piloto, seções 1 e 2). Os de um módulo só ficam no Domain dele.

public enum Turno
{
    Matutino,
    Vespertino,
    Noturno,
    Integral,
}

public enum SituacaoAluno
{
    Ativo,
    Transferido,
    Abandono,
    Deficiente,
}

public enum TipoTemplate
{
    Prova,
    Qse,
    Discursivo,
}

public enum SituacaoTemplate
{
    Rascunho,
    Ativo,
    Arquivado,
}

/// <summary>Campos impressos no cartão (posições do template).</summary>
public enum CampoDoCartao
{
    Qr,
    Nome,
    Matricula,
    Turma,
    Unidade,
}

public enum SituacaoSimulado
{
    Rascunho,
    EmAplicacao,
    Encerrado,
}

public enum EstadoCartao
{
    Recebido,
    Processando,
    Lido,
    RequerRevisao,
    Revisado,
    NaoIdentificado,
    Duplicado,
    Erro,
    Descartado,
}

public enum TipoResposta
{
    Letra,
    Branco,
    Multipla,
    Pendente,
}
