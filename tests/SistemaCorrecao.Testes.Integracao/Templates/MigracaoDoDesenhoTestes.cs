using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Infra.Dados;
using Testcontainers.PostgreSql;

namespace SistemaCorrecao.Testes.Integracao.Templates;

/// <summary>A migração <c>Templates_Desenho</c> sobre um banco que já tem templates e layouts.</summary>
[Collection(ColecaoApi.Nome)]
public sealed class MigracaoDoDesenhoTestes
{
    private const string Anterior = "Resultados_Inicial";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private sealed record Linha(int CodigoQr, string OrigemMaster, int? QtdFlags, int? QtdCodigoDeficiencia);

    private sealed record LinhaDeLayout(string Avisos, bool Importado, int? DesenhoRevisao);

    [Fact]
    public async Task Linhas_existentes_ganham_a_origem_arquivo_e_as_quantidades_da_versao()
    {
        await using var postgres = new PostgreSqlBuilder("postgres:16-alpine")
            .WithCommand("-c", "fsync=off", "-c", "synchronous_commit=off", "-c", "full_page_writes=off")
            .Build();
        await postgres.StartAsync(Ct);
        var opcoes = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(postgres.GetConnectionString(), o => o.SetPostgresVersion(new Version(16, 0)))
            .UseSnakeCaseNamingConvention()
            .Options;
        await using var banco = new AppDbContext(opcoes, new ContextoAtual());
        var migrador = banco.GetService<IMigrator>();
        await migrador.MigrateAsync(Anterior, Ct);
        await SemearAsync(banco);

        await migrador.MigrateAsync(cancellationToken: Ct);

        var templates = await banco.Database
            .SqlQuery<Linha>($"""
                SELECT codigo_qr, origem_master, qtd_flags, qtd_codigo_deficiencia FROM template ORDER BY codigo_qr
                """)
            .ToListAsync(Ct);
        Assert.Equal(
            [
                new Linha(1, "Arquivo", 2, 0),
                new Linha(2, "Arquivo", 4, 10),
                new Linha(3, "Arquivo", 4, 12),
                new Linha(4, "Arquivo", 4, 10),
                new Linha(5, "Arquivo", null, null),
            ],
            templates);
        var layout = Assert.Single(await banco.Database
            .SqlQuery<LinhaDeLayout>($"""
                SELECT avisos::text AS avisos, importado, desenho_revisao FROM template_layout
                """)
            .ToListAsync(Ct));
        Assert.Equal(new LinhaDeLayout("[]", false, null), layout);
    }

    /// <summary>Linhas como as de antes da migração, em SQL: o modelo atual já tem as colunas novas.</summary>
    private static async Task SemearAsync(AppDbContext banco)
    {
        await banco.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO empresa (public_id, criado_em, atualizado_em, nome, slug, ativo)
            VALUES (gen_random_uuid(), now(), now(), 'Empresa', 'empresa', true);
            INSERT INTO cliente (empresa_id, public_id, criado_em, atualizado_em, nome, slug, ativo)
            SELECT id, gen_random_uuid(), now(), now(), 'Cliente', 'cliente', true FROM empresa;
            INSERT INTO template (tenant_id, tipo, codigo_qr, nome, qtd_questoes, qtd_alternativas, versao_txt, situacao,
                                  public_id, criado_em, atualizado_em)
            SELECT c.id, 'Prova', v.codigo, v.nome, 20, 4, v.versao, 'Rascunho', gen_random_uuid(), now(), now()
            FROM cliente c,
                 (VALUES (1, 'Um', '1.1'), (2, 'Dois', '1.2'), (3, 'Três', '1.3'), (4, 'Quatro', NULL),
                         (5, 'Cinco', 'discursivo-1.0')) AS v (codigo, nome, versao);
            INSERT INTO template_layout (tenant_id, template_id, versao, situacao, origem, motivo, largura, altura,
                                         qtd_questoes, qtd_alternativas, qtd_flags, qtd_codigo_deficiencia,
                                         circulos_ignorados, consistente, qr_x, qr_y, qr_largura, qr_altura,
                                         public_id, criado_em, atualizado_em)
            SELECT tenant_id, id, 1, 'Rascunho', 'Extracao', 'Antes da migração', 2480, 3508, 20, 4, 4, 10, 0, true,
                   100, 100, 500, 500, gen_random_uuid(), now(), now()
            FROM template WHERE codigo_qr = 2;
            """,
            Ct);
    }
}
