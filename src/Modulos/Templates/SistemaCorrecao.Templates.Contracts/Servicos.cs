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

/// <summary>O desenho do cartão de um template de prova (contrato <c>api-desenho</c>).</summary>
public interface IDesenhoService
{
    Task<DesenhoResponse> ObterAsync(Guid templateId, CancellationToken ct);

    Task<DesenhoResponse> SalvarAsync(Guid templateId, SalvarDesenhoRequest request, CancellationToken ct);

    /// <summary>O rascunho salvo como o servidor o desenharia, sem criar versão.</summary>
    Task<ArquivoAberto> PreviaAsync(Guid templateId, CancellationToken ct);

    Task<ExtracaoAceitaResponse> RenderizarAsync(Guid templateId, RenderizarDesenhoRequest request, CancellationToken ct);

    /// <summary>Copia o desenho do template de origem ou converte o layout publicado dele.</summary>
    Task<DesenhoResponse> ImportarAsync(
        Guid templateId, Guid origemTemplateId, ImportarDesenhoRequest request, CancellationToken ct);

    /// <summary>Leva ao editor o cartão enviado como arquivo: o template passa à origem <c>Desenho</c>.</summary>
    Task<DesenhoResponse> ImportarDeArquivoAsync(
        Guid templateId, ImportarDeArquivoRequest request, CancellationToken ct);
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
