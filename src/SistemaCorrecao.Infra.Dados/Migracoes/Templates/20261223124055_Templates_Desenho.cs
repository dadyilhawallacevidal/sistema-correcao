using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaCorrecao.Infra.Dados.Migracoes.Templates
{
    /// <inheritdoc />
    public partial class Templates_Desenho : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "avisos",
                table: "template_layout",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            migrationBuilder.AddColumn<int>(
                name: "desenho_revisao",
                table: "template_layout",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "importado",
                table: "template_layout",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "origem_master",
                table: "template",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Arquivo");

            migrationBuilder.AddColumn<int>(
                name: "qtd_codigo_deficiencia",
                table: "template",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "qtd_flags",
                table: "template",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "template_desenho",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    documento = table.Column<string>(type: "jsonb", nullable: false),
                    versao_esquema = table.Column<int>(type: "integer", nullable: false),
                    revisao = table.Column<int>(type: "integer", nullable: false),
                    importado = table.Column<bool>(type: "boolean", nullable: false),
                    importado_de_template_id = table.Column<long>(type: "bigint", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_template_desenho", x => x.id);
                    table.UniqueConstraint("ak_template_desenho_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_template_desenho_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_template_desenho_template_tenant_id_importado_de_template_id",
                        columns: x => new { x.tenant_id, x.importado_de_template_id },
                        principalTable: "template",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_template_desenho_template_tenant_id_template_id",
                        columns: x => new { x.tenant_id, x.template_id },
                        principalTable: "template",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_template_desenho_public_id",
                table: "template_desenho",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_desenho_template_id",
                table: "template_desenho",
                column: "template_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_desenho_tenant_id_importado_de_template_id",
                table: "template_desenho",
                columns: new[] { "tenant_id", "importado_de_template_id" });

            migrationBuilder.CreateIndex(
                name: "ix_template_desenho_tenant_id_template_id",
                table: "template_desenho",
                columns: new[] { "tenant_id", "template_id" });

            // Único trecho escrito à mão (constituição V, revisão 1): as quantidades do perfil da versão nas linhas
            // que já existem (data-model.md, seção "template").
            migrationBuilder.Sql(
                """
                UPDATE template SET
                  qtd_flags = CASE COALESCE(versao_txt, '1.2') WHEN '1.1' THEN 2 ELSE 4 END,
                  qtd_codigo_deficiencia = CASE COALESCE(versao_txt, '1.2') WHEN '1.2' THEN 10 WHEN '1.3' THEN 12 ELSE 0 END
                WHERE COALESCE(versao_txt, '1.2') IN ('1.0', '1.1', '1.2', '1.3', '1.4');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "template_desenho");

            migrationBuilder.DropColumn(
                name: "avisos",
                table: "template_layout");

            migrationBuilder.DropColumn(
                name: "desenho_revisao",
                table: "template_layout");

            migrationBuilder.DropColumn(
                name: "importado",
                table: "template_layout");

            migrationBuilder.DropColumn(
                name: "origem_master",
                table: "template");

            migrationBuilder.DropColumn(
                name: "qtd_codigo_deficiencia",
                table: "template");

            migrationBuilder.DropColumn(
                name: "qtd_flags",
                table: "template");
        }
    }
}
