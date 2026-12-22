using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Compartilhado.Web;

/// <summary>Limites de um upload <c>multipart/form-data</c>.</summary>
/// <param name="ParteDeArquivo">Nome da parte dos arquivos (ex.: <c>arquivo</c>, <c>arquivos</c>).</param>
/// <param name="TamanhoPorArquivo">Máximo de cada arquivo, em bytes.</param>
/// <param name="TamanhoTotal">Máximo da soma dos arquivos aceitos, em bytes.</param>
/// <param name="MaximoDeArquivos">Quantidade máxima de arquivos.</param>
/// <param name="ToleraArquivoGrande">
/// Verdadeiro: o arquivo acima do limite é marcado <see cref="ArquivoEnviado.Excedido"/> e os demais seguem;
/// falso: responde 413.
/// </param>
public sealed record LimitesDeUpload(
    string ParteDeArquivo,
    long TamanhoPorArquivo,
    long TamanhoTotal,
    int MaximoDeArquivos = 1,
    bool ToleraArquivoGrande = false);

/// <summary>Arquivo recebido, guardado em temporário apagado quando o formulário é descartado.</summary>
public sealed class ArquivoEnviado(string nome, string? tipoDeclarado, long tamanho, FileStream? conteudo)
{
    /// <summary>Nome informado pelo cliente, sem caminho, até 255 caracteres. Só para exibição.</summary>
    public string Nome { get; } = nome;

    public string? TipoDeclarado { get; } = tipoDeclarado;

    public long Tamanho { get; } = tamanho;

    public bool Excedido => conteudo is null;

    /// <summary>O mesmo stream a cada chamada, na posição zero.</summary>
    public Stream Abrir()
    {
        var aberto = conteudo ?? throw new InvalidOperationException("Arquivo acima do limite não foi guardado.");
        aberto.Position = 0;
        return aberto;
    }

    internal ValueTask DescartarAsync() => conteudo?.DisposeAsync() ?? ValueTask.CompletedTask;
}

public sealed class FormularioRecebido : IAsyncDisposable
{
    private readonly Dictionary<string, string> _campos = new(StringComparer.Ordinal);
    private readonly List<ArquivoEnviado> _arquivos = [];

    public IReadOnlyDictionary<string, string> Campos => _campos;

    public IReadOnlyList<ArquivoEnviado> Arquivos => _arquivos;

    /// <summary>Texto aparado; nulo quando ausente ou vazio.</summary>
    public string? Campo(string nome) => _campos.GetValueOrDefault(nome);

    public async ValueTask DisposeAsync()
    {
        foreach (var arquivo in _arquivos)
        {
            await arquivo.DescartarAsync();
        }
    }

    internal void Adicionar(string nome, string valor) => _campos[nome] = valor;

    internal void Adicionar(ArquivoEnviado arquivo) => _arquivos.Add(arquivo);
}

/// <summary>
/// Lê um multipart grande sem guardar em memória. Use numa action com <c>[SemBindingDeFormulario]</c>,
/// <c>[Consumes("multipart/form-data")]</c> e <c>[RequestSizeLimit]</c> (o padrão da API é 256 KB).
/// </summary>
public static class LeitorDeFormulario
{
    private const int MaximoDeCampos = 50;
    private const int TamanhoDoCampo = 4 * 1024;
    private const int Bloco = 81920;

    public static async Task<FormularioRecebido> LerAsync(HttpRequest request, LimitesDeUpload limites, CancellationToken ct)
    {
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var tipo)
            || !tipo.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase)
            || HeaderUtilities.RemoveQuotes(tipo.Boundary).Value is not { Length: > 0 and <= 100 } fronteira)
        {
            throw Erro.TipoNaoSuportado("Envie os dados como multipart/form-data.");
        }

        var formulario = new FormularioRecebido();
        try
        {
            await LerPartesAsync(new MultipartReader(fronteira, request.Body), formulario, limites, ct);
            return formulario;
        }
        catch (Exception erro) when (erro is InvalidDataException or IOException and not BadHttpRequestException)
        {
            await formulario.DisposeAsync();
            throw Erro.RequisicaoInvalida("O envio do arquivo está mal formado.");
        }
        catch
        {
            await formulario.DisposeAsync();
            throw;
        }
    }

    private static async Task LerPartesAsync(
        MultipartReader leitor, FormularioRecebido formulario, LimitesDeUpload limites, CancellationToken ct)
    {
        long total = 0;
        while (await leitor.ReadNextSectionAsync(ct) is { } secao)
        {
            if (!ContentDispositionHeaderValue.TryParse(secao.ContentDisposition, out var disposicao)
                || HeaderUtilities.RemoveQuotes(disposicao.Name).Value is not { Length: > 0 and <= 100 } nome)
            {
                continue;
            }

            var arquivo = HeaderUtilities.RemoveQuotes(
                disposicao.FileNameStar.HasValue ? disposicao.FileNameStar : disposicao.FileName).Value;
            if (arquivo is null)
            {
                await LerCampoAsync(secao.Body, nome, formulario, ct);
                continue;
            }

            if (nome != limites.ParteDeArquivo)
            {
                continue;
            }

            if (formulario.Arquivos.Count == limites.MaximoDeArquivos)
            {
                throw Erro.Validacao(nome, $"Envie no máximo {limites.MaximoDeArquivos} arquivo(s).");
            }

            var recebido = await GravarAsync(secao.Body, Limpar(arquivo), secao.ContentType, limites, ct);
            formulario.Adicionar(recebido);
            total += recebido.Tamanho;
            if (total > limites.TamanhoTotal)
            {
                throw Erro.ArquivoGrande($"A soma dos arquivos passa de {limites.TamanhoTotal / 1024 / 1024} MB.");
            }
        }
    }

    private static async Task LerCampoAsync(Stream origem, string nome, FormularioRecebido formulario, CancellationToken ct)
    {
        if (formulario.Campos.Count == MaximoDeCampos)
        {
            throw Erro.RequisicaoInvalida("O envio tem campos demais.");
        }

        var bloco = new byte[TamanhoDoCampo + 1];
        var lidos = await origem.ReadAtLeastAsync(bloco, bloco.Length, throwOnEndOfStream: false, ct);
        if (lidos > TamanhoDoCampo)
        {
            throw Erro.Validacao(nome, "Campo grande demais.");
        }

        var texto = System.Text.Encoding.UTF8.GetString(bloco, 0, lidos).Trim();
        if (texto.Length > 0)
        {
            formulario.Adicionar(nome, texto);
        }
    }

    private static async Task<ArquivoEnviado> GravarAsync(
        Stream origem, string nome, string? tipoDeclarado, LimitesDeUpload limites, CancellationToken ct)
    {
        var destino = new FileStream(
            Path.Combine(Path.GetTempPath(), $"sc-upload-{Guid.NewGuid():N}.tmp"),
            FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, Bloco,
            FileOptions.Asynchronous | FileOptions.DeleteOnClose);
        try
        {
            var bloco = new byte[Bloco];
            int lidos;
            while ((lidos = await origem.ReadAsync(bloco, ct)) > 0)
            {
                if (destino.Length + lidos > limites.TamanhoPorArquivo)
                {
                    if (!limites.ToleraArquivoGrande)
                    {
                        throw Erro.ArquivoGrande($"Arquivo acima do limite de {limites.TamanhoPorArquivo / 1024 / 1024} MB.");
                    }

                    await destino.DisposeAsync();
                    return new ArquivoEnviado(nome, tipoDeclarado, 0, null);
                }

                await destino.WriteAsync(bloco.AsMemory(0, lidos), ct);
            }

            return new ArquivoEnviado(nome, tipoDeclarado, destino.Length, destino);
        }
        catch
        {
            await destino.DisposeAsync();
            throw;
        }
    }

    private static string Limpar(string nome)
    {
        var curto = nome[(nome.LastIndexOfAny(['/', '\\']) + 1)..];
        var limpo = new string([.. curto.Where(c => !char.IsControl(c))]);
        return limpo.Length switch
        {
            0 => "arquivo",
            > 255 => limpo[..255],
            _ => limpo,
        };
    }
}
