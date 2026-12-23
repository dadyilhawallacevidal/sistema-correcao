using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Domain;

namespace SistemaCorrecao.Templates.Application.Helpers;

/// <summary>O que os serviços do desenho exigem do template.</summary>
public static class RegrasDoDesenhoHelper
{
    /// <summary>Só prova com versão do txt de 1.0 a 1.4 tem desenho (409 <c>estado-invalido</c>).</summary>
    public static void ExigirDesenhavel(Template template)
    {
        if (template.Tipo != TipoTemplate.Prova || !RegrasTemplate.VersoesComPerfil.Contains(template.VersaoTxtEfetiva))
        {
            throw Erro.EstadoInvalido(RegrasTemplate.MensagemDoDesenho);
        }
    }
}
