using System.Text;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>A página contra a qual as posições são conferidas.</summary>
public static class GeometriaDaPaginaHelper
{
    /// <summary>Sem layout, vale a página do master (ou A4), sem bolhas nem região do QR.</summary>
    public static async Task<GeometriaDaPagina> LerAsync(
        IArmazenamentoArquivos armazenamento, IMotorDeLayout motor, Template template, VersaoLayout? layout,
        CancellationToken ct)
    {
        if (layout is null)
        {
            var altura = template.MasterAltura ?? RegrasTemplate.AlturaPadrao;
            return new GeometriaDaPagina(new Area(0, 0, RegrasTemplate.LarguraNormalizada, altura), null, []);
        }

        var json = await armazenamento.LerBytesAsync(layout.ArquivoLayout!, ct) ?? throw Erro.NaoEncontrado();
        return new GeometriaDaPagina(
            new Area(0, 0, layout.Largura, layout.Altura), layout.Qr, motor.Bolhas(Encoding.UTF8.GetString(json)));
    }
}
