using System.Linq.Expressions;
using System.Reflection;
using Microsoft.EntityFrameworkCore;

namespace SistemaCorrecao.Infra.Dados.Consultas;

public static class BuscaHelper
{
    public const string Escape = "\\";

    private static readonly MethodInfo ILike = typeof(NpgsqlDbFunctionsExtensions).GetMethod(
        nameof(NpgsqlDbFunctionsExtensions.ILike),
        [typeof(DbFunctions), typeof(string), typeof(string), typeof(string)])!;

    private static readonly MethodInfo Unaccent = typeof(NpgsqlFullTextSearchDbFunctionsExtensions).GetMethod(
        nameof(NpgsqlFullTextSearchDbFunctionsExtensions.Unaccent),
        [typeof(DbFunctions), typeof(string)])!;

    private static readonly MethodInfo Collate = typeof(RelationalDbFunctionsExtensions)
        .GetMethod(nameof(RelationalDbFunctionsExtensions.Collate))!
        .MakeGenericMethod(typeof(string));

    /// <summary>Padrão de LIKE "contém", com os curingas do usuário neutralizados.</summary>
    public static string Contem(string termo)
        => $"%{termo.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_")}%";

    /// <summary>
    /// Filtra por "contém o termo" em qualquer um dos campos, ignorando caixa e acentos.
    /// Uso: <c>query.Buscar(consulta.Busca, a =&gt; a.Nome, a =&gt; a.Matricula)</c>.
    /// </summary>
    public static IQueryable<T> Buscar<T>(this IQueryable<T> query, string termo, params Expression<Func<T, string?>>[] campos)
    {
        ArgumentOutOfRangeException.ThrowIfZero(campos.Length);

        var item = Expression.Parameter(typeof(T), "x");
        var funcoes = Expression.Property(null, typeof(EF), nameof(EF.Functions));
        var padrao = Contem(termo);
        // Capturado em closure para o EF enviar como parâmetro, não como literal no SQL.
        Expression<Func<string>> valor = () => padrao;
        var semAcentoNoTermo = Expression.Call(Unaccent, funcoes, valor.Body);

        Expression? filtro = null;
        foreach (var campo in campos)
        {
            var coluna = new TrocarParametro(campo.Parameters[0], item).Visit(campo.Body);
            // A colação "default" é determinística: LIKE não funciona sobre a colação dos nomes.
            var deterministica = Expression.Call(Collate, funcoes, coluna, Expression.Constant("default"));
            var parcial = Expression.Call(
                ILike,
                funcoes,
                Expression.Call(Unaccent, funcoes, deterministica),
                semAcentoNoTermo,
                Expression.Constant(Escape));
            filtro = filtro is null ? parcial : Expression.OrElse(filtro, parcial);
        }

        return query.Where(Expression.Lambda<Func<T, bool>>(filtro!, item));
    }

    private sealed class TrocarParametro(ParameterExpression de, ParameterExpression para) : ExpressionVisitor
    {
        protected override Expression VisitParameter(ParameterExpression node) => node == de ? para : node;
    }
}
