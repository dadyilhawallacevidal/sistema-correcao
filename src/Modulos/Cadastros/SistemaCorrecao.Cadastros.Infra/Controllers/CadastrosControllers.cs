using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SistemaCorrecao.Cadastros.Contracts;
using SistemaCorrecao.Compartilhado.Csv;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Compartilhado.Paginacao;
using SistemaCorrecao.Compartilhado.Web;

namespace SistemaCorrecao.Cadastros.Infra.Controllers;

[ApiController]
[Authorize(Policy = Politicas.Leitor)]
[ExigeClienteAtivo]
[Route("api/v1/turmas")]
public sealed class TurmasController(ITurmaService turmas) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<TurmaResponse>> Listar([FromQuery] FiltroTurmasRequest filtro, CancellationToken ct)
        => turmas.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    public Task<TurmaResponse> Obter(Guid id, CancellationToken ct) => turmas.ObterAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Politicas.Operador)]
    public async Task<ActionResult<TurmaResponse>> Criar(SalvarTurmaRequest request, CancellationToken ct)
    {
        var criada = await turmas.CriarAsync(request, ct);
        return Created($"/api/v1/turmas/{criada.Id}", criada);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = Politicas.Operador)]
    public Task<TurmaResponse> Atualizar(Guid id, SalvarTurmaRequest request, CancellationToken ct)
        => turmas.AtualizarAsync(id, request, ct);

    [HttpDelete("{id}")]
    [Authorize(Policy = Politicas.Operador)]
    public async Task<IActionResult> Desativar(Guid id, CancellationToken ct)
    {
        await turmas.DesativarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Authorize(Policy = Politicas.Leitor)]
[ExigeClienteAtivo]
[Route("api/v1/alunos")]
public sealed class AlunosController(IAlunoService alunos) : ControllerBase
{
    [HttpGet]
    public Task<ResultadoPaginado<AlunoResponse>> Listar([FromQuery] FiltroAlunosRequest filtro, CancellationToken ct)
        => alunos.ListarAsync(filtro, ct);

    [HttpGet("{id}")]
    public Task<AlunoResponse> Obter(Guid id, CancellationToken ct) => alunos.ObterAsync(id, ct);

    [HttpPost]
    [Authorize(Policy = Politicas.Operador)]
    public async Task<ActionResult<AlunoResponse>> Criar(SalvarAlunoRequest request, CancellationToken ct)
    {
        var criado = await alunos.CriarAsync(request, ct);
        return Created($"/api/v1/alunos/{criado.Id}", criado);
    }

    [HttpPut("{id}")]
    [Authorize(Policy = Politicas.Operador)]
    public Task<AlunoResponse> Atualizar(Guid id, SalvarAlunoRequest request, CancellationToken ct)
        => alunos.AtualizarAsync(id, request, ct);

    [HttpDelete("{id}")]
    [Authorize(Policy = Politicas.Operador)]
    public async Task<IActionResult> Desativar(Guid id, CancellationToken ct)
    {
        await alunos.DesativarAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Authorize(Policy = Politicas.Operador)]
[ExigeClienteAtivo]
[Route("api/v1/importacoes-alunos")]
public sealed class ImportacoesAlunosController(IImportacaoService importacoes) : ControllerBase
{
    private const long TamanhoMaximoDoArquivo = 20 * 1024 * 1024;

    private static readonly LimitesDeUpload Limites = new("arquivo", TamanhoMaximoDoArquivo, TamanhoMaximoDoArquivo);

    [HttpPost]
    [SemBindingDeFormulario]
    // Folga para os cabeçalhos do multipart e o campo anoLetivo.
    [RequestSizeLimit(TamanhoMaximoDoArquivo + (64 * 1024))]
    public async Task<ActionResult<ImportacaoEnviadaResponse>> Enviar(CancellationToken ct)
    {
        await using var formulario = await LeitorDeFormulario.LerAsync(Request, Limites, ct);
        if (formulario.Arquivos is not [var arquivo])
        {
            throw Erro.Validacao("arquivo", "Envie a planilha no campo arquivo.");
        }

        await using var conteudo = arquivo.Abrir();
        var criada = await importacoes.EnviarAsync(arquivo.Nome, conteudo, formulario.Campo("anoLetivo"), ct);
        return Created($"/api/v1/importacoes-alunos/{criada.Id}", criada);
    }

    [HttpGet("{id}")]
    public Task<ImportacaoResponse> Obter(Guid id, CancellationToken ct) => importacoes.ObterAsync(id, ct);

    [HttpPut("{id}/mapeamento")]
    public async Task<IActionResult> Mapear(Guid id, SalvarMapeamentoRequest request, CancellationToken ct)
        => this.JobAceito(await importacoes.MapearAsync(id, request, ct));

    [HttpGet("{id}/linhas")]
    public Task<ResultadoPaginado<LinhaImportacaoResponse>> Linhas(
        Guid id, [FromQuery] FiltroLinhasRequest filtro, CancellationToken ct)
        => importacoes.ListarLinhasAsync(id, filtro, ct);

    [HttpGet("{id}/relatorio.csv")]
    public async Task<IActionResult> Relatorio(Guid id, CancellationToken ct)
        => this.ArquivoPrivado(
            await importacoes.RelatorioAsync(id, ct), CsvEscritor.TipoConteudo, "importacao-relatorio.csv");

    [HttpPost("{id}/confirmar")]
    public async Task<IActionResult> Confirmar(Guid id, ConfirmarImportacaoRequest request, CancellationToken ct)
        => this.JobAceito(await importacoes.ConfirmarAsync(id, request, ct));

    [HttpDelete("{id}")]
    public async Task<IActionResult> Cancelar(Guid id, CancellationToken ct)
    {
        await importacoes.CancelarAsync(id, ct);
        return NoContent();
    }
}
