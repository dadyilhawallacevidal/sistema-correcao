using System.IO.Compression;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using SistemaCorrecao.Avaliacoes.Contracts;
using SistemaCorrecao.Compartilhado.Arquivos;

namespace SistemaCorrecao.Avaliacoes.Infra.Controllers;

/// <summary>ZIP gravado direto na resposta, um arquivo por vez, sem montar em memória nem em disco.</summary>
internal sealed class ZipEmFluxo(ZipDeDocumentos zip, IArmazenamentoArquivos armazenamento) : IActionResult
{
    public async Task ExecuteResultAsync(ActionContext context)
    {
        var resposta = context.HttpContext.Response;
        var ct = context.HttpContext.RequestAborted;
        resposta.ContentType = "application/zip";
        resposta.Headers.CacheControl = "private, no-store";
        var disposicao = new ContentDispositionHeaderValue("attachment");
        disposicao.SetHttpFileName(zip.Nome);
        resposta.Headers.ContentDisposition = disposicao.ToString();

        await using var arquivoZip = await ZipArchive.CreateAsync(
            resposta.Body, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, ct);
        foreach (var item in zip.Itens)
        {
            await using var origem = await armazenamento.AbrirAsync(item.Chave, ct);
            if (origem is null)
            {
                continue;
            }

            // PDF já é comprimido por dentro: o nível rápido basta.
            var entrada = arquivoZip.CreateEntry(item.Caminho, CompressionLevel.Fastest);
            await using var destino = await entrada.OpenAsync(ct);
            await origem.Conteudo.CopyToAsync(destino, ct);
        }
    }
}
