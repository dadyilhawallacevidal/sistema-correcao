namespace SistemaCorrecao.Leitura.Domain;

/// <summary>Até onde o processamento do lote chegou (gravado). O estado exibido sai daqui e dos cartões.</summary>
public enum FaseLote
{
    Recebido,
    Dividindo,
    Lendo,
    Falhou,
}

/// <summary>Estado do lote (contrato, 2.3).</summary>
public enum EstadoLote
{
    Recebido,
    Dividindo,
    Lendo,
    Concluido,
    ConcluidoComPendencias,
    Falhou,
}

public enum TipoAlerta
{
    QrIlegivel,
    AlunoDesconhecido,
    Duplicado,
    TemplateIncompativel,
}

public enum SituacaoAlerta
{
    Aberto,
    Resolvido,
    Descartado,
}

/// <summary>Classificação da questão como o motor a entregou.</summary>
public enum ClassificacaoLida
{
    Unica,
    Branco,
    Multipla,
    Duvidosa,
}

public enum OrigemDaResposta
{
    Motor,
    Revisao,
}

/// <summary>Decisão do revisor sobre uma questão (contrato, item 59).</summary>
public enum AcaoDecisao
{
    Aceitar,
    Branco,
    Multipla,
    Corrigir,
}

/// <summary>O que entra no histórico (<c>revisao</c>, só inserção).</summary>
public enum AcaoRevisao
{
    Aceitar,
    Branco,
    Multipla,
    Corrigir,
    Flag,
    Confirmar,
    Identificar,
    Descartar,
    TornarValido,
    Reprocessar,
}
