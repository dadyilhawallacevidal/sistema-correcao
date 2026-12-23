using System.Text.Json;
using SistemaCorrecao.Comum.Fontes;
using SistemaCorrecao.Templates.Domain.Desenho;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

/// <summary>A lista de famílias do editor é a mesma que o servidor aceita e desenha (US1.5 da feature 002).</summary>
public sealed class FamiliasDeFonteTestes
{
    [Fact]
    public void FamiliasDoClientApp_DeveSerAsMesmasDoDominioEDasFontes()
    {
        var doCliente = JsonSerializer.Deserialize<string[]>(
            File.ReadAllText(Path.Combine(Raiz(), "ClientApp", "src", "assets", "familias-de-fonte.json")))!;

        Assert.Equal(FamiliasDeFonte.Todas, doCliente);
        Assert.Equal(FontesDejaVu.Familias, doCliente);
        Assert.Equal(FontesDejaVu.FamiliaPadrao, FamiliasDeFonte.Padrao);
    }

    private static string Raiz()
    {
        var pasta = new DirectoryInfo(AppContext.BaseDirectory);
        while (!File.Exists(Path.Combine(pasta.FullName, "SistemaCorrecao.slnx")))
        {
            pasta = pasta.Parent ?? throw new DirectoryNotFoundException("Raiz do repositório não encontrada.");
        }

        return pasta.FullName;
    }
}
