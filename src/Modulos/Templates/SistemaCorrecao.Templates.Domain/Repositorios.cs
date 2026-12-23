using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Domain;

public sealed record FiltroDeTemplates(TipoTemplate? Tipo, SituacaoTemplate? Situacao, int? QtdAlternativas, int? QtdQuestoes);

public sealed record TemplateNaLista(Template Template, int? VersaoPublicada);

public interface ITemplateRepositorio
{
    Task<Template?> ObterAsync(Guid publicId, CancellationToken ct);

    Task<Template?> ObterPorIdAsync(long id, CancellationToken ct);

    Task<Template?> ObterPorCodigoQrAsync(int codigoQr, CancellationToken ct);

    Task<bool> ExisteCodigoQrAsync(int codigoQr, long? ignorarId, CancellationToken ct);

    Task<IReadOnlySet<int>> CodigosQrAsync(CancellationToken ct);

    Task<Pagina<TemplateNaLista>> ListarAsync(Consulta consulta, FiltroDeTemplates filtro, CancellationToken ct);

    void Adicionar(Template template);
}

public interface IVersaoLayoutRepositorio
{
    Task<VersaoLayout?> ObterAsync(long templateId, int versao, CancellationToken ct);

    Task<VersaoLayout?> ObterPorIdAsync(long id, CancellationToken ct);

    Task<VersaoLayout?> ObterPorPublicIdAsync(Guid publicId, CancellationToken ct);

    Task<VersaoLayout?> PublicadaAsync(long templateId, CancellationToken ct);

    /// <summary>
    /// A publicada ou, sem ela, o rascunho mais novo: a geometria usada para conferir posições. Com o master enviado
    /// como arquivo, o rascunho desenhado não vale: ele é de outro cartão.
    /// </summary>
    Task<VersaoLayout?> DeReferenciaAsync(long templateId, OrigemDoMaster origemDoMaster, CancellationToken ct);

    /// <summary>Versão decrescente.</summary>
    Task<IReadOnlyList<VersaoLayout>> ListarAsync(long templateId, CancellationToken ct);

    Task<int> UltimaVersaoAsync(long templateId, CancellationToken ct);

    Task<bool> ExtracaoEmAndamentoAsync(long templateId, CancellationToken ct);

    void Adicionar(VersaoLayout layout);
}

public interface IDesenhoLayoutRepositorio
{
    /// <summary>O desenho do template; nulo quando nunca foi gravado.</summary>
    Task<DesenhoLayout?> ObterAsync(long templateId, CancellationToken ct);

    /// <summary>Quais dos templates informados têm desenho.</summary>
    Task<IReadOnlySet<long>> ComDesenhoAsync(IReadOnlyCollection<long> templateIds, CancellationToken ct);

    void Adicionar(DesenhoLayout desenho);
}

public interface IImagemDeTemplateRepositorio
{
    /// <summary>As imagens do template, na ordem de chegada.</summary>
    Task<IReadOnlyList<ImagemDeTemplate>> ListarAsync(long templateId, CancellationToken ct);

    Task<ImagemDeTemplate?> ObterAsync(long templateId, Guid imagemId, CancellationToken ct);

    void Adicionar(ImagemDeTemplate imagem);

    void Remover(ImagemDeTemplate imagem);
}

public interface ICalibracaoRepositorio
{
    Task<CalibracaoTemplate?> AtualAsync(long templateId, CancellationToken ct);

    void Adicionar(CalibracaoTemplate calibracao);
}

public interface IPosicaoRepositorio
{
    Task<IReadOnlyList<PosicaoTemplate>> ListarAsync(long templateId, CancellationToken ct);

    void Adicionar(PosicaoTemplate posicao);

    void Remover(PosicaoTemplate posicao);
}
