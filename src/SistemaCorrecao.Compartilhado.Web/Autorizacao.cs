using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Erros;

namespace SistemaCorrecao.Compartilhado.Web;

/// <summary>Perfil mínimo: a ordem do perfil do token deve ser maior ou igual à exigida.</summary>
public static class Politicas
{
    public const string Leitor = "perfil-minimo-leitor";
    public const string Operador = "perfil-minimo-operador";
    public const string AdminCliente = "perfil-minimo-admin-cliente";
    public const string AdminEmpresa = "perfil-minimo-admin-empresa";
    public const string AdminGeral = "perfil-minimo-admin-geral";
}

/// <summary>Endpoints de dado de cliente: exigem <c>cliente_id</c> no token.</summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public sealed class ExigeClienteAtivoAttribute : Attribute, IAsyncResourceFilter
{
    public async Task OnResourceExecutionAsync(ResourceExecutingContext context, ResourceExecutionDelegate next)
    {
        var contexto = context.HttpContext.RequestServices.GetRequiredService<IContextoAtual>();
        if (contexto.TenantId is null)
        {
            throw Erro.ClienteAtivoObrigatorio();
        }

        await next();
    }
}
