using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaCorrecao.Infra.Dados.Migracoes.Templates
{
    /// <inheritdoc />
    public partial class Templates_Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "template",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    codigo_qr = table.Column<int>(type: "integer", nullable: false),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, collation: "sc_nome"),
                    qtd_questoes = table.Column<int>(type: "integer", nullable: false),
                    qtd_alternativas = table.Column<int>(type: "integer", nullable: false),
                    versao_txt = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    arquivo_master = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    master_largura = table.Column<int>(type: "integer", nullable: true),
                    master_altura = table.Column<int>(type: "integer", nullable: true),
                    master_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    primeira_publicacao_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_template", x => x.id);
                    table.UniqueConstraint("ak_template_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_template_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "template_calibracao",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    versao = table.Column<int>(type: "integer", nullable: false),
                    valores = table.Column<string>(type: "jsonb", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_template_calibracao", x => x.id);
                    table.UniqueConstraint("ak_template_calibracao_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_template_calibracao_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_template_calibracao_template_tenant_id_template_id",
                        columns: x => new { x.tenant_id, x.template_id },
                        principalTable: "template",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "template_layout",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    versao = table.Column<int>(type: "integer", nullable: false),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    largura = table.Column<int>(type: "integer", nullable: false),
                    altura = table.Column<int>(type: "integer", nullable: false),
                    qtd_questoes = table.Column<int>(type: "integer", nullable: false),
                    qtd_alternativas = table.Column<int>(type: "integer", nullable: false),
                    qtd_flags = table.Column<int>(type: "integer", nullable: false),
                    qtd_codigo_deficiencia = table.Column<int>(type: "integer", nullable: false),
                    circulos_ignorados = table.Column<int>(type: "integer", nullable: false),
                    consistente = table.Column<bool>(type: "boolean", nullable: false),
                    qr_x = table.Column<int>(type: "integer", nullable: false),
                    qr_y = table.Column<int>(type: "integer", nullable: false),
                    qr_largura = table.Column<int>(type: "integer", nullable: false),
                    qr_altura = table.Column<int>(type: "integer", nullable: false),
                    arquivo_layout = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    arquivo_referencia = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    master_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    publicado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    publicado_por = table.Column<long>(type: "bigint", nullable: true),
                    mensagem_de_erro = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_template_layout", x => x.id);
                    table.UniqueConstraint("ak_template_layout_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_template_layout_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_template_layout_template_tenant_id_template_id",
                        columns: x => new { x.tenant_id, x.template_id },
                        principalTable: "template",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "template_posicao",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    campo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    x = table.Column<int>(type: "integer", nullable: false),
                    y = table.Column<int>(type: "integer", nullable: false),
                    largura = table.Column<int>(type: "integer", nullable: false),
                    altura = table.Column<int>(type: "integer", nullable: false),
                    tamanho_fonte = table.Column<int>(type: "integer", nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_template_posicao", x => x.id);
                    table.UniqueConstraint("ak_template_posicao_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_template_posicao_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_template_posicao_template_tenant_id_template_id",
                        columns: x => new { x.tenant_id, x.template_id },
                        principalTable: "template",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_template_public_id",
                table: "template",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_tenant_id_codigo_qr",
                table: "template",
                columns: new[] { "tenant_id", "codigo_qr" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_calibracao_public_id",
                table: "template_calibracao",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_calibracao_template_id_versao",
                table: "template_calibracao",
                columns: new[] { "template_id", "versao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_calibracao_tenant_id_template_id",
                table: "template_calibracao",
                columns: new[] { "tenant_id", "template_id" });

            migrationBuilder.CreateIndex(
                name: "ix_template_layout_extraindo",
                table: "template_layout",
                column: "template_id",
                unique: true,
                filter: "situacao = 'Extraindo'");

            migrationBuilder.CreateIndex(
                name: "ix_template_layout_public_id",
                table: "template_layout",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_layout_publicada",
                table: "template_layout",
                column: "template_id",
                unique: true,
                filter: "situacao = 'Publicada'");

            migrationBuilder.CreateIndex(
                name: "ix_template_layout_template_id_versao",
                table: "template_layout",
                columns: new[] { "template_id", "versao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_layout_tenant_id_template_id",
                table: "template_layout",
                columns: new[] { "tenant_id", "template_id" });

            migrationBuilder.CreateIndex(
                name: "ix_template_posicao_public_id",
                table: "template_posicao",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_posicao_template_id_campo",
                table: "template_posicao",
                columns: new[] { "template_id", "campo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_template_posicao_tenant_id_template_id",
                table: "template_posicao",
                columns: new[] { "tenant_id", "template_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "template_calibracao");

            migrationBuilder.DropTable(
                name: "template_layout");

            migrationBuilder.DropTable(
                name: "template_posicao");

            migrationBuilder.DropTable(
                name: "template");
        }
    }
}
