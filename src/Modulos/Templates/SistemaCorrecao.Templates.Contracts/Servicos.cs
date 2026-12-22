using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Paginacao;

namespace SistemaCorrecao.Templates.Contracts;

/// <summary>Cadastro e ciclo de vida do template. Tudo no cliente ativo; a escrita exige acesso sem unidade.</summary>
public interface ITemplateService
{
    Task<ResultadoPaginado<TemplateResumoResponse>> ListarAsync(FiltroTemplatesRequest filtro, CancellationToken ct);

    Task<TemplateResponse> ObterAsync(Guid id, CancellationToken ct);

    Task<TemplateResponse> CriarAsync(SalvarTemplateRequest request, CancellationToken ct);

    Task<TemplateResponse> AtualizarAsync(Guid id, SalvarTemplateRequest request, CancellationToken ct);

    /// <param name="conteudo">PNG do master (o tipo é conferido pelo conteúdo).</param>
    Task<MasterResponse> EnviarMasterAsync(Guid id, Stream conteudo, CancellationToken ct);

    Task<ArquivoAberto> AbrirMasterAsync(Guid id, CancellationToken ct);

    Task<SituacaoTemplateResponse> AtivarAsync(Guid id, CancellationToken ct);

    Task<SituacaoTemplateResponse> ArquivarAsync(Guid id, CancellationToken ct);
}

public interface ILayoutService
{
    Task<ExtracaoAceitaResponse> ExtrairAsync(Guid templateId, ExtrairLayoutRequest request, CancellationToken ct);

    Task<IReadOnlyList<LayoutResumoResponse>> ListarAsync(Guid templateId, CancellationToken ct);

    Task<LayoutResponse> ObterAsync(Guid templateId, int versao, CancellationToken ct);

    Task<ArquivoAberto> PreviaAsync(Guid templateId, int versao, CancellationToken ct);

    Task<PublicacaoResponse> PublicarAsync(Guid templateId, int versao, CancellationToken ct);

    Task<ArquivamentoLayoutResponse> ArquivarAsync(Guid templateId, int versao, CancellationToken ct);
}

public interface ICalibracaoService
{
    Task<CalibracaoResponse> ObterAsync(Guid templateId, CancellationToken ct);

    Task<CalibracaoResponse> SalvarAsync(Guid templateId, SalvarCalibracaoRequest request, CancellationToken ct);
}

public interface IPosicaoService
{
    Task<PosicoesResponse> SalvarAsync(Guid templateId, SalvarPosicoesRequest request, CancellationToken ct);
}

public interface ICargaInicialService
{
    Task<CargaInicialResponse> ImportarAsync(CargaInicialRequest request, CancellationToken ct);
}
