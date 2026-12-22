using SistemaCorrecao.Compartilhado.Dominio;

namespace SistemaCorrecao.Avaliacoes.Domain;

public enum TipoDocumento
{
    Cartoes,
    ListaPresenca,
}

/// <summary>PDF gerado de uma turma (um por simulado, tipo e turma).</summary>
public sealed class Documento : EntidadeDeTenant
{
    private Documento()
    {
    }

    public Documento(long tenantId, long simuladoId, TipoDocumento tipo, long turmaId, long unidadeId)
        : base(tenantId)
    {
        SimuladoId = simuladoId;
        Tipo = tipo;
        TurmaId = turmaId;
        UnidadeId = unidadeId;
    }

    public long SimuladoId { get; private set; }

    public TipoDocumento Tipo { get; private set; }

    public long TurmaId { get; private set; }

    public long UnidadeId { get; private set; }

    public int Paginas { get; private set; }

    /// <summary>Alunos impressos; muda o número, o documento fica desatualizado.</summary>
    public int QuantidadeAlunos { get; private set; }

    public long TamanhoBytes { get; private set; }

    public string Arquivo { get; private set; } = string.Empty;

    public DateTime GeradoEm { get; private set; }

    /// <summary>Versão de layout usada (só nos cartões).</summary>
    public long? LayoutVersaoId { get; private set; }

    public bool Desatualizado { get; private set; }

    public void RegistrarGeracao(
        int paginas, int quantidadeAlunos, long tamanhoBytes, string arquivo, DateTime geradoEm, long? layoutVersaoId)
    {
        Paginas = paginas;
        QuantidadeAlunos = quantidadeAlunos;
        TamanhoBytes = tamanhoBytes;
        Arquivo = arquivo;
        GeradoEm = geradoEm;
        LayoutVersaoId = layoutVersaoId;
        Desatualizado = false;
    }

    public void MarcarDesatualizado() => Desatualizado = true;
}
