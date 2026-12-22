using System.Reflection;

namespace SistemaCorrecao.Infra.Dados;

/// <summary>
/// Lista central dos assemblies de módulo com <c>IEntityTypeConfiguration</c>. Carregados por nome porque
/// os módulos referenciam este projeto (e não o contrário): quem usa o <see cref="AppDbContext"/> precisa
/// tê-los na saída, o que a Api garante (por isso o <c>dotnet ef</c> usa <c>--startup-project</c> na Api).
/// </summary>
public static class ModulosDeDados
{
    private static readonly string[] Nomes =
    [
        "SistemaCorrecao.Jobs.Infra",
        "SistemaCorrecao.Cadastros.Infra",
        "SistemaCorrecao.Templates.Infra",
        "SistemaCorrecao.Avaliacoes.Infra",
        "SistemaCorrecao.Leitura.Infra",
        "SistemaCorrecao.Resultados.Infra",
    ];

    public static IEnumerable<Assembly> Carregar() => Nomes.Select(nome => Assembly.Load(new AssemblyName(nome)));
}
