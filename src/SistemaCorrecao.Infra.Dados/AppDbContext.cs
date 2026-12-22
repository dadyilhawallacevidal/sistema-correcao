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
    /// <summary>
    /// Colação ICU dos nomes: ignora caixa, mas distingue acentos (inclusive nos índices únicos) e ordena
    /// como se espera em português. A busca sem acento usa <c>unaccent</c> (ver <c>BuscaHelper</c>).
    /// </summary>
    public const string ColacaoNome = "sc_nome";

    /// <summary>Nome do filtro global de tenant; filtros próprios de módulo precisam de outro nome.</summary>
    public const string FiltroDeTenant = "tenant";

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
        modelBuilder.HasPostgresExtension("unaccent");
        modelBuilder.HasCollation(ColacaoNome, locale: "und-u-ks-level2", provider: "icu", deterministic: false);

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
            b.Property(u => u.CodigoInep).HasMaxLength(8);
            b.Property(u => u.Distrito).HasMaxLength(RegrasTenancy.DistritoMaximo).UseCollation(ColacaoNome);
            b.HasIndex(u => new { u.TenantId, u.Codigo }).IsUnique();
            b.HasOne<Cliente>().WithMany().HasForeignKey(u => u.TenantId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(u => new { u.TenantId, u.Nome }).IsUnique();
            b.HasIndex(u => new { u.TenantId, u.CodigoInep }).IsUnique();
            b.HasIndex(u => new { u.TenantId, u.Distrito });
            // Principal das FKs compostas (tenant_id, unidade_id): vínculo e cadastros.
            b.HasAlternateKey(u => new { u.TenantId, u.Id });
        });

        modelBuilder.Entity<Usuario>(b =>
        {
            b.ToTable("usuario");
            ConfigurarPublicId(b);
            b.Property(u => u.Nome).HasMaxLength(Usuario.NomeMaximo).UseCollation(ColacaoNome);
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
            // Composta de propósito: o vínculo nunca aponta para unidade de outro cliente.
            b.HasOne<Unidade>()
                .WithMany()
                .HasForeignKey(v => new { v.ClienteId, v.UnidadeId })
                .HasPrincipalKey(u => new { u.TenantId, u.Id })
                .HasConstraintName("fk_vinculo_unidade_do_mesmo_cliente")
                .OnDelete(DeleteBehavior.Restrict);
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
            b.Property(t => t.TokenHash).HasMaxLength(64);
            b.Property(t => t.Jti).HasMaxLength(36);
            b.Property(t => t.SubstituidoPor).HasMaxLength(64);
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

        modelBuilder.Entity<SequenciaDeTenant>(b =>
        {
            b.ToTable("sequencia_tenant");
            b.HasKey(s => new { s.TenantId, s.Nome });
            b.Property(s => s.Nome).HasMaxLength(30);
            b.HasOne<Cliente>().WithMany().HasForeignKey(s => s.TenantId).OnDelete(DeleteBehavior.Restrict);
        });

        // Configurações dos módulos (ver ModulosDeDados); antes do filtro, que vale para todas as IDeTenant.
        foreach (var assembly in ModulosDeDados.Carregar())
        {
            modelBuilder.ApplyConfigurationsFromAssembly(assembly);
        }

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
        b.Property(m => m.LogoHash).HasMaxLength(64);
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
        => modelBuilder.Entity<T>().HasQueryFilter(FiltroDeTenant, e => e.TenantId == TenantIdAtual);

    /// <summary><c>timestamptz</c> só aceita UTC; o sistema só produz UTC (ou local, que é convertido).</summary>
    private sealed class ConversorUtc() : ValueConverter<DateTime, DateTime>(
        valor => valor.Kind == DateTimeKind.Local ? valor.ToUniversalTime() : DateTime.SpecifyKind(valor, DateTimeKind.Utc),
        valor => DateTime.SpecifyKind(valor, DateTimeKind.Utc));
}
