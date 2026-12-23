namespace SistemaCorrecao.Templates.Domain;

/// <summary>Estado de uma versão de layout (contrato, 2.5).</summary>
public enum SituacaoLayout
{
    Extraindo,
    Rascunho,
    Publicada,
    Arquivada,
    Falhou,
}

public enum OrigemLayout
{
    Extracao,
    CargaInicial,
    Desenho,
}

/// <summary>De onde vem o master do template: arquivo enviado ou desenho feito no sistema.</summary>
public enum OrigemDoMaster
{
    Arquivo,
    Desenho,
}
