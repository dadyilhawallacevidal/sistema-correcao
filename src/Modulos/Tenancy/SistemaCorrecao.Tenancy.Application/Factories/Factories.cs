using SistemaCorrecao.Tenancy.Contracts;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Tenancy.Application.Factories;

public static class TemaFactory
{
    public static Tema Create(TemaRequest? request) => new(request?.CorPrimaria, request?.CorSecundaria);
}

public static class EmpresaFactory
{
    public static Empresa Create(CriarEmpresaRequest request)
    {
        var empresa = new Empresa(
            request.Nome!, request.Slug!, request.Dominio, request.EmailRemetente, TemaFactory.Create(request.Tema));
        if (request.Ativo == false)
        {
            empresa.Desativar();
        }

        return empresa;
    }
}

public static class ClienteFactory
{
    public static Cliente Create(long empresaId, CriarClienteRequest request)
    {
        var cliente = new Cliente(empresaId, request.Nome!, request.Slug!, request.Dominio, TemaFactory.Create(request.Tema));
        if (request.Ativo == false)
        {
            cliente.Desativar();
        }

        return cliente;
    }
}

public static class UnidadeFactory
{
    public static Unidade Create(long tenantId, SalvarUnidadeRequest request)
    {
        var unidade = new Unidade(tenantId, request.Nome!, request.CodigoInep, request.Distrito);
        if (request.Ativo == false)
        {
            unidade.Desativar();
        }

        return unidade;
    }
}
