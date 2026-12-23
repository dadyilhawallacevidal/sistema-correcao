using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Templates.Domain.Desenho;

/// <summary>O rascunho editável do desenho de um template (<c>template_desenho</c>), um por template.</summary>
public sealed class DesenhoLayout : EntidadeDeTenant
{
    private DesenhoLayout()
    {
    }

    /// <summary>Desenho ainda não gravado (revisão 0); a primeira gravação o leva à revisão 1.</summary>
    public DesenhoLayout(long templateId) => TemplateId = templateId;

    public long TemplateId { get; private set; }

    public DocumentoDesenho Documento { get; private set; } = DocumentoDesenho.Vazio();

    public int VersaoEsquema { get; private set; } = DocumentoDesenho.VersaoAtual;

    /// <summary>Conta as gravações; é o que detecta a edição concorrente.</summary>
    public int Revisao { get; private set; }

    /// <summary>O documento veio da conversão de um layout existente (a cópia herda o valor da origem).</summary>
    public bool Importado { get; private set; }

    /// <summary>Template de onde veio a cópia ou a conversão.</summary>
    public long? ImportadoDeTemplateId { get; private set; }

    /// <summary>Grava a edição do usuário; a marca de importado fica.</summary>
    public void Salvar(DocumentoDesenho documento, int revisaoEsperada)
    {
        ExigirRevisao(revisaoEsperada);
        Gravar(documento);
    }

    /// <summary>Troca o desenho pelo copiado ou convertido de outro template (ou do próprio).</summary>
    public void Substituir(DocumentoDesenho documento, bool importado, long? importadoDeTemplateId, int revisaoEsperada)
    {
        ExigirRevisao(revisaoEsperada);
        Importado = importado;
        ImportadoDeTemplateId = importadoDeTemplateId;
        Gravar(documento);
    }

    private void Gravar(DocumentoDesenho documento)
    {
        // A gravação é sempre na versão atual, venha o documento de onde vier.
        Documento = documento with { VersaoEsquema = DocumentoDesenho.VersaoAtual };
        VersaoEsquema = Documento.VersaoEsquema;
        Revisao++;
    }

    /// <summary>409 <c>conflito</c> quando o desenho mudou desde a leitura (0 = ainda não há desenho).</summary>
    public void ExigirRevisao(int revisaoEsperada)
    {
        if (revisaoEsperada != Revisao)
        {
            throw Erro.Conflito("Outra pessoa gravou o desenho depois que você o abriu. Recarregue antes de salvar.");
        }
    }
}
