using System.Reflection;
using System.Text.RegularExpressions;

namespace SistemaCorrecao.Testes.Integracao;

/// <summary>Toda regex do sistema vê entrada de usuário: nenhuma pode rodar sem limite de tempo.</summary>
public sealed class RegexTestes
{
    [Fact]
    public void Toda_regex_do_sistema_tem_limite_de_tempo()
    {
        var regexes = Assemblies(typeof(Program).Assembly)
            .SelectMany(a => a.GetTypes())
            .SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttribute<GeneratedRegexAttribute>() is not null)
            .ToList();

        Assert.NotEmpty(regexes);
        var semLimite = regexes
            .Where(m => ((Regex)m.Invoke(null, null)!).MatchTimeout == Regex.InfiniteMatchTimeout)
            .Select(m => $"{m.DeclaringType!.Name}.{m.Name}")
            .ToList();
        Assert.Empty(semLimite);
    }

    private static IEnumerable<Assembly> Assemblies(Assembly raiz)
    {
        var vistos = new Dictionary<string, Assembly> { [raiz.GetName().Name!] = raiz };
        var fila = new Queue<Assembly>([raiz]);
        while (fila.TryDequeue(out var atual))
        {
            foreach (var nome in atual.GetReferencedAssemblies())
            {
                if (nome.Name!.StartsWith("SistemaCorrecao.", StringComparison.Ordinal) && !vistos.ContainsKey(nome.Name))
                {
                    fila.Enqueue(vistos[nome.Name] = Assembly.Load(nome));
                }
            }
        }

        return vistos.Values;
    }
}
