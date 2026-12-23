using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Domain.Desenho;
using SistemaCorrecao.Tenancy.Contracts;

namespace SistemaCorrecao.Templates.Infra.Desenho;

/// <summary>Os logos do cadastro de empresas e clientes, pelos contratos públicos do Tenancy.</summary>
public sealed class LogosDoCliente(IClienteAtual clienteAtual, IClienteService clientes, ILogoService logos) : ILogosDoCliente
{
    public async Task<ImagemDeLogo?> ObterAsync(DonoDoLogo dono, CancellationToken ct)
    {
        var cliente = (await clienteAtual.ObterAsync(ct)).PublicId;
        var (donoDaLogo, id) = dono == DonoDoLogo.Cliente
            ? (DonoDaLogo.Cliente, cliente)
            : (DonoDaLogo.Empresa, (await clientes.ObterAsync(cliente, ct)).EmpresaId);
        try
        {
            var logo = await logos.ObterAsync(donoDaLogo, id, ct);
            // SVG é aceito no cadastro, mas não é desenhado no servidor; imagem ilegível ou grande demais também não.
            return logo.TipoConteudo is "image/png" or "image/jpeg" && LogoHelper.Dimensoes(logo.Conteudo) is not null
                ? new ImagemDeLogo(logo.Conteudo, logo.TipoConteudo)
                : null;
        }
        catch (ErroAplicacaoException erro) when (erro.Status == 404)
        {
            return null;
        }
    }
}
