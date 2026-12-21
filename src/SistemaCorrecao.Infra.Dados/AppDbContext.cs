using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Infra.Dados;

/// <summary>Banco único. Toda entidade <see cref="IDeTenant"/> recebe o filtro global por tenant.</summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, ITenantAtual tenant) : DbContext(options)
{
    /// <summary>Colação para nomes únicos: ignora caixa, mas distingue acentos.</summary>
    public const string ColacaoNome = "utf8mb4_0900_as_ci";

    /// <summary>Colação para busca: ignora caixa e acentos.</summary>
    public const string ColacaoBusca = "utf8mb4_0900_ai_ci";

    /// <summary>Lido a cada consulta; nulo não casa com nenhuma linha.</summary>
    public long? TenantIdAtual => tenant.TenantId;

    public DbSet<Empresa> Empresas => Set<Empresa>();

    public DbSet<Cliente> Clientes => Set<Cliente>();

    public DbSet<Unidade> Unidades => Set<Unidade>();

    public DbSet<Usuario> Usuarios => Set<Usuario>();

    public DbSet<VinculoUsuarioCliente> Vinculos => Set<VinculoUsuarioCliente>();

    public DbSet<PerfilCatalogo> Perfis => Set<PerfilCatalogo>();

    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<TentativaLogin> TentativasLogin => Set<TentativaLogin>();

    public DbSet<AuditoriaEvento> Auditoria => Set<AuditoriaEvento>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<ConversorUtc>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasCharSet("utf8mb4").UseCollation(ColacaoBusca);

        modelBuilder.Entity<Empresa>(b =>
        {
            b.ToTable("empresa");
            ConfigurarMarca(b);
            b.Property(e => e.EmailRemetente).HasMaxLength(RegrasTenancy.EmailMaximo);
            b.HasIndex(e => e.Nome).IsUnique();
            b.HasIndex(e => e.Slug).IsUnique();
            b.HasIndex(e => e.Dominio).IsUnique();
        });

        modelBuilder.Entity<Cliente>(b =>
        {
            b.ToTable("cliente");
            ConfigurarMarca(b);
            b.HasOne(c => c.Empresa).WithMany().HasForeignKey(c => c.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(c => new { c.EmpresaId, c.Nome }).IsUnique();
            b.HasIndex(c => new { c.EmpresaId, c.Slug }).IsUnique();
            b.HasIndex(c => c.Dominio).IsUnique();
        });

        modelBuilder.Entity<Unidade>(b =>
        {
            b.ToTable("unidade");
            ConfigurarPublicId(b);
            b.Property(u => u.Nome).HasMaxLength(RegrasTenancy.NomeMaximo).UseCollation(ColacaoNome);
            b.Property(u => u.CodigoInep).HasMaxLength(8).IsFixedLength();
            b.Property(u => u.Distrito).HasMaxLength(RegrasTenancy.DistritoMaximo);
            b.HasOne<Cliente>().WithMany().HasForeignKey(u => u.TenantId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(u => new { u.TenantId, u.Nome }).IsUnique();
            b.HasIndex(u => new { u.TenantId, u.CodigoInep }).IsUnique();
            b.HasIndex(u => new { u.TenantId, u.Distrito });
            // Referenciado pela FK composta (tenant_id, unidade_id) do vínculo.
            b.HasIndex(u => new { u.TenantId, u.Id }).IsUnique();
        });

        modelBuilder.Entity<Usuario>(b =>
        {
            b.ToTable("usuario");
            ConfigurarPublicId(b);
            b.Property(u => u.Nome).HasMaxLength(Usuario.NomeMaximo);
            b.Property(u => u.Email).HasMaxLength(Usuario.EmailMaximo);
            b.Property(u => u.Perfil).HasConversion<string>().HasMaxLength(20);
            b.Property(u => u.SenhaHash).HasMaxLength(256);
            b.HasIndex(u => u.Email).IsUnique();
            b.HasOne<Empresa>().WithMany().HasForeignKey(u => u.EmpresaId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<PerfilCatalogo>().WithMany().HasForeignKey(u => u.Perfil).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<VinculoUsuarioCliente>(b =>
        {
            b.ToTable("vinculo_usuario_cliente");
            ConfigurarPublicId(b);
            b.HasOne<Usuario>().WithMany().HasForeignKey(v => v.UsuarioId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne<Cliente>().WithMany().HasForeignKey(v => v.ClienteId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(v => new { v.UsuarioId, v.ClienteId }).IsUnique();
            b.HasIndex(v => new { v.ClienteId, v.UnidadeId });
        });

        modelBuilder.Entity<PerfilCatalogo>(b =>
        {
            b.ToTable("perfil");
            b.HasKey(p => p.Codigo);
            b.Property(p => p.Codigo).HasConversion<string>().HasMaxLength(20);
            b.Property(p => p.Nome).HasMaxLength(60);
            b.Property(p => p.Nivel).HasConversion<string>().HasMaxLength(20);
            b.HasData(PerfilCatalogo.Todos);
        });

        modelBuilder.Entity<RefreshToken>(b =>
        {
            b.ToTable("refresh_token");
            b.Property(t => t.TokenHash).HasMaxLength(64).IsFixedLength();
            b.Property(t => t.Jti).HasMaxLength(36);
            b.Property(t => t.SubstituidoPor).HasMaxLength(64).IsFixedLength();
            b.HasIndex(t => t.TokenHash).IsUnique();
            b.HasIndex(t => t.Jti);
            b.HasIndex(t => t.SessaoId);
            b.HasOne<Usuario>().WithMany().HasForeignKey(t => t.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TentativaLogin>(b =>
        {
            b.ToTable("tentativa_login");
            b.HasKey(t => t.Email);
            b.Property(t => t.Email).HasMaxLength(Usuario.EmailMaximo);
        });

        modelBuilder.Entity<AuditoriaEvento>(b =>
        {
            b.ToTable("auditoria_evento");
            b.Property(a => a.Tipo).HasMaxLength(40);
            b.Property(a => a.Email).HasMaxLength(Usuario.EmailMaximo);
            b.Property(a => a.Detalhe).HasMaxLength(500);
            b.HasIndex(a => a.CriadoEm);
            b.HasIndex(a => new { a.ClienteId, a.CriadoEm });
        });

        AplicarFiltroDeTenant(modelBuilder);
    }

    private static void ConfigurarPublicId<T>(EntityTypeBuilder<T> b)
        where T : Entidade
    {
        b.HasIndex(e => e.PublicId).IsUnique();
    }

    private static void ConfigurarMarca<T>(EntityTypeBuilder<T> b)
        where T : Marca
    {
        ConfigurarPublicId(b);
        b.Ignore(m => m.Tema);
        b.Property(m => m.Nome).HasMaxLength(RegrasTenancy.NomeMaximo).UseCollation(ColacaoNome);
        b.Property(m => m.Slug).HasMaxLength(RegrasTenancy.SlugMaximo);
        b.Property(m => m.Dominio).HasMaxLength(RegrasTenancy.DominioMaximo);
        b.Property(m => m.CorPrimaria).HasMaxLength(7);
        b.Property(m => m.CorSecundaria).HasMaxLength(7);
        b.Property(m => m.LogoTipo).HasMaxLength(20);
        b.Property(m => m.LogoHash).HasMaxLength(64).IsFixedLength();
    }

    private void AplicarFiltroDeTenant(ModelBuilder modelBuilder)
    {
        var aplicar = typeof(AppDbContext).GetMethod(
            nameof(FiltrarPorTenant),
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;

        foreach (var tipo in modelBuilder.Model.GetEntityTypes().Select(e => e.ClrType).ToList())
        {
            if (typeof(IDeTenant).IsAssignableFrom(tipo))
            {
                aplicar.MakeGenericMethod(tipo).Invoke(this, [modelBuilder]);
            }
        }
    }

    private void FiltrarPorTenant<T>(ModelBuilder modelBuilder)
        where T : class, IDeTenant
        => modelBuilder.Entity<T>().HasQueryFilter(e => e.TenantId == TenantIdAtual);

    private sealed class ConversorUtc() : ValueConverter<DateTime, DateTime>(
        valor => valor,
        valor => DateTime.SpecifyKind(valor, DateTimeKind.Utc));
}
