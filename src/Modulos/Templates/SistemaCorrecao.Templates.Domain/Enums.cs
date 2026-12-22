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
}
