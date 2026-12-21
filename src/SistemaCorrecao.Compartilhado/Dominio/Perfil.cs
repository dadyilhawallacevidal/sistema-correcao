namespace SistemaCorrecao.Compartilhado.Dominio;

/// <summary>Catálogo fixo. O valor numérico é a <c>ordem</c> do contrato (hierarquia).</summary>
public enum Perfil
{
    Leitor = 0,
    Operador = 1,
    AdminCliente = 2,
    AdminEmpresa = 3,
    AdminGeral = 4,
}

public enum NivelPerfil
{
    Plataforma,
    Empresa,
    Cliente,
}

public static class RegrasPerfil
{
    public static bool PodeConceder(Perfil concedente, Perfil concedido) => concedido <= concedente;

    public static bool AceitaVinculo(Perfil perfil) => perfil <= Perfil.AdminCliente;

    /// <summary>Converte apenas o código exato; números e outras grafias não valem.</summary>
    public static bool TentarConverter(string? codigo, out Perfil perfil)
    {
        foreach (var valor in Enum.GetValues<Perfil>())
        {
            if (string.Equals(valor.ToString(), codigo, StringComparison.Ordinal))
            {
                perfil = valor;
                return true;
            }
        }

        perfil = default;
        return false;
    }
}
