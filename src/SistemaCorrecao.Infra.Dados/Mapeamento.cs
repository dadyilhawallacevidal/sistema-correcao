using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Infra.Dados;

/// <summary>Convenções de mapeamento para as <c>IEntityTypeConfiguration</c> dos módulos.</summary>
public static class Mapeamento
{
    /// <summary>
    /// Tabela de dado de cliente: <c>public_id</c> único, chave alternativa <c>(tenant_id, id)</c> para as
    /// FKs compostas e FK do tenant para <c>cliente</c>.
    /// </summary>
    public static EntityTypeBuilder<T> EhDeTenant<T>(this EntityTypeBuilder<T> b, string tabela)
        where T : EntidadeDeTenant
    {
        b.ToTable(tabela);
        b.HasIndex(e => e.PublicId).IsUnique();
        b.HasAlternateKey(e => new { e.TenantId, e.Id });
        b.HasOne<Cliente>().WithMany().HasForeignKey(e => e.TenantId).OnDelete(DeleteBehavior.Restrict);
        return b;
    }

    /// <summary>
    /// FK composta <c>(tenant_id, chave)</c> → <c>(tenant_id, id)</c> do principal (RN-30): o banco recusa
    /// referência a linha de outro cliente. Sem navegação; para com navegação, repita o padrão.
    /// </summary>
    public static ReferenceCollectionBuilder<TPrincipal, T> ReferenciaNoTenant<T, TPrincipal>(
        this EntityTypeBuilder<T> b, string chaveEstrangeira)
        where T : class, IDeTenant
        where TPrincipal : class, IDeTenant
        => b.HasOne<TPrincipal>()
            .WithMany()
            .HasForeignKey(nameof(IDeTenant.TenantId), chaveEstrangeira)
            .HasPrincipalKey(nameof(IDeTenant.TenantId), nameof(Entidade.Id))
            .OnDelete(DeleteBehavior.Restrict);

    /// <summary>
    /// Concorrência otimista pela coluna de sistema <c>xmin</c>: gravar sobre uma linha que outra operação mudou
    /// depois da leitura vira 409 <c>conflito</c>. Vale só para a própria linha: quem muda apenas filhas precisa
    /// mudar a raiz também.
    /// </summary>
    public static EntityTypeBuilder<T> ComTokenDeConcorrencia<T>(this EntityTypeBuilder<T> b)
        where T : class
    {
        b.Property<uint>("xmin").HasColumnName("xmin").HasColumnType("xid").IsRowVersion();
        return b;
    }

    /// <summary>Nomes: ignora caixa (distingue acentos) e ordena como texto em português.</summary>
    public static PropertyBuilder<TProperty> UsarColacaoDeNome<TProperty>(this PropertyBuilder<TProperty> propriedade)
        => propriedade.UseCollation(AppDbContext.ColacaoNome);
}
