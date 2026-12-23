using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.FileProviders.Physical;
using Microsoft.Extensions.Primitives;
using SistemaCorrecao.Comum.Fontes;

namespace SistemaCorrecao.Api.Inicializacao;

/// <summary>
/// <c>GET /fontes/{arquivo}.ttf</c>: os arquivos que o desenhista usa, para o editor desenhar com a mesma fonte. São
/// estáticos, anônimos e fora de <c>/api/v1</c> (desvio registrado na feature 002); só os 24 nomes da lista existem.
/// </summary>
public static class FontesDoCartao
{
    /// <summary>Antes do roteamento, como os arquivos da SPA.</summary>
    public static void UsarFontesDoCartao(this IApplicationBuilder app)
        => app.UseStaticFiles(new StaticFileOptions
        {
            RequestPath = "/fontes",
            FileProvider = new ArquivosDasFontes(),
            ContentTypeProvider = new FileExtensionContentTypeProvider(
                new Dictionary<string, string> { [".ttf"] = "font/ttf" }),
            OnPrepareResponse = contexto => contexto.Context.Response.Headers.CacheControl = "public, max-age=86400",
        });

    private sealed class ArquivosDasFontes : IFileProvider
    {
        public IFileInfo GetFileInfo(string subpath)
        {
            var nome = subpath.TrimStart('/');
            if (FontesDejaVu.Localizar(nome) is not { } caminho)
            {
                return new NotFoundFileInfo(nome);
            }

            // Um link simbólico teria o tamanho do próprio link.
            var arquivo = new FileInfo(caminho);
            return new PhysicalFileInfo((FileInfo?)arquivo.ResolveLinkTarget(returnFinalTarget: true) ?? arquivo);
        }

        public IDirectoryContents GetDirectoryContents(string subpath) => NotFoundDirectoryContents.Singleton;

        public IChangeToken Watch(string filter) => NullChangeToken.Singleton;
    }
}
