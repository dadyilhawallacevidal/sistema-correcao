using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace SistemaCorrecao.Infra.Dados.Migracoes
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("Npgsql:CollationDefinition:sc_nome", "und-u-ks-level2,und-u-ks-level2,icu,False")
                .Annotation("Npgsql:PostgresExtension:unaccent", ",,");

            migrationBuilder.CreateTable(
                name: "auditoria_evento",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    usuario_id = table.Column<long>(type: "bigint", nullable: true),
                    empresa_id = table.Column<long>(type: "bigint", nullable: true),
                    cliente_id = table.Column<long>(type: "bigint", nullable: true),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    detalhe = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auditoria_evento", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "empresa",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    email_remetente = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "sc_nome"),
                    slug = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    dominio = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: true),
                    cor_primaria = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    cor_secundaria = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    logo_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    logo_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    logo_tamanho = table.Column<int>(type: "integer", nullable: true),
                    ativo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_empresa", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "perfil",
                columns: table => new
                {
                    codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    nivel = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ordem = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_perfil", x => x.codigo);
                });

            migrationBuilder.CreateTable(
                name: "tentativa_login",
                columns: table => new
                {
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    falhas = table.Column<int>(type: "integer", nullable: false),
                    bloqueado_ate = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_tentativa_login", x => x.email);
                });

            migrationBuilder.CreateTable(
                name: "cliente",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    empresa_id = table.Column<long>(type: "bigint", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "sc_nome"),
                    slug = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    dominio = table.Column<string>(type: "character varying(253)", maxLength: 253, nullable: true),
                    cor_primaria = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    cor_secundaria = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: true),
                    logo_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    logo_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    logo_tamanho = table.Column<int>(type: "integer", nullable: true),
                    ativo = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cliente", x => x.id);
                    table.ForeignKey(
                        name: "fk_cliente_empresa_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "usuario",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    empresa_id = table.Column<long>(type: "bigint", nullable: true),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "sc_nome"),
                    email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    perfil = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    senha_hash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    troca_senha_obrigatoria = table.Column<bool>(type: "boolean", nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    ultimo_acesso_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_usuario", x => x.id);
                    table.ForeignKey(
                        name: "fk_usuario_empresa_empresa_id",
                        column: x => x.empresa_id,
                        principalTable: "empresa",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_usuario_perfil_perfil",
                        column: x => x.perfil,
                        principalTable: "perfil",
                        principalColumn: "codigo",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "job",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    referencia_tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    parametros = table.Column<string>(type: "text", nullable: false),
                    total = table.Column<int>(type: "integer", nullable: false),
                    processados = table.Column<int>(type: "integer", nullable: false),
                    falhas = table.Column<int>(type: "integer", nullable: false),
                    erro = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    tentativas = table.Column<int>(type: "integer", nullable: false),
                    criado_por = table.Column<long>(type: "bigint", nullable: true),
                    unidade_id = table.Column<long>(type: "bigint", nullable: true),
                    pai_id = table.Column<long>(type: "bigint", nullable: true),
                    contado_no_pai = table.Column<bool>(type: "boolean", nullable: false),
                    iniciado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    concluido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    hangfire_id = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_job", x => x.id);
                    table.UniqueConstraint("ak_job_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_job_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "sequencia_tenant",
                columns: table => new
                {
                    tenant_id = table.Column<long>(type: "bigint", nullable: false),
                    nome = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    proximo = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sequencia_tenant", x => new { x.tenant_id, x.nome });
                    table.ForeignKey(
                        name: "fk_sequencia_tenant_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "unidade",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false),
                    codigo = table.Column<int>(type: "integer", nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "sc_nome"),
                    codigo_inep = table.Column<string>(type: "character varying(8)", maxLength: 8, nullable: true),
                    distrito = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true, collation: "sc_nome"),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_unidade", x => x.id);
                    table.UniqueConstraint("ak_unidade_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_unidade_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "refresh_token",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    sessao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    token_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    jti = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    cliente_ativo_id = table.Column<long>(type: "bigint", nullable: true),
                    unidade_id = table.Column<long>(type: "bigint", nullable: true),
                    persistente = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expira_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    revogado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    substituido_por = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_refresh_token", x => x.id);
                    table.ForeignKey(
                        name: "fk_refresh_token_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "vinculo_usuario_cliente",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    cliente_id = table.Column<long>(type: "bigint", nullable: false),
                    unidade_id = table.Column<long>(type: "bigint", nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_vinculo_usuario_cliente", x => x.id);
                    table.ForeignKey(
                        name: "fk_vinculo_unidade_do_mesmo_cliente",
                        columns: x => new { x.cliente_id, x.unidade_id },
                        principalTable: "unidade",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vinculo_usuario_cliente_cliente_cliente_id",
                        column: x => x.cliente_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_vinculo_usuario_cliente_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "perfil",
                columns: new[] { "codigo", "nivel", "nome", "ordem" },
                values: new object[,]
                {
                    { "AdminCliente", "Cliente", "Administrador do cliente", 2 },
                    { "AdminEmpresa", "Empresa", "Administrador da empresa", 3 },
                    { "AdminGeral", "Plataforma", "Administrador geral", 4 },
                    { "Leitor", "Cliente", "Leitor", 0 },
                    { "Operador", "Cliente", "Operador", 1 }
                });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_evento_cliente_id_criado_em",
                table: "auditoria_evento",
                columns: new[] { "cliente_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_evento_criado_em",
                table: "auditoria_evento",
                column: "criado_em");

            migrationBuilder.CreateIndex(
                name: "ix_cliente_dominio",
                table: "cliente",
                column: "dominio",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cliente_empresa_id_nome",
                table: "cliente",
                columns: new[] { "empresa_id", "nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cliente_empresa_id_slug",
                table: "cliente",
                columns: new[] { "empresa_id", "slug" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cliente_public_id",
                table: "cliente",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_empresa_dominio",
                table: "empresa",
                column: "dominio",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_empresa_nome",
                table: "empresa",
                column: "nome",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_empresa_public_id",
                table: "empresa",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_empresa_slug",
                table: "empresa",
                column: "slug",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_job_public_id",
                table: "job",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_job_tenant_id_criado_em",
                table: "job",
                columns: new[] { "tenant_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ix_job_tenant_id_estado",
                table: "job",
                columns: new[] { "tenant_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_job_tenant_id_referencia_id",
                table: "job",
                columns: new[] { "tenant_id", "referencia_id" });

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_jti",
                table: "refresh_token",
                column: "jti");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_sessao_id",
                table: "refresh_token",
                column: "sessao_id");

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_token_hash",
                table: "refresh_token",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_refresh_token_usuario_id",
                table: "refresh_token",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_unidade_public_id",
                table: "unidade",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_unidade_tenant_id_codigo",
                table: "unidade",
                columns: new[] { "tenant_id", "codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_unidade_tenant_id_codigo_inep",
                table: "unidade",
                columns: new[] { "tenant_id", "codigo_inep" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_unidade_tenant_id_distrito",
                table: "unidade",
                columns: new[] { "tenant_id", "distrito" });

            migrationBuilder.CreateIndex(
                name: "ix_unidade_tenant_id_nome",
                table: "unidade",
                columns: new[] { "tenant_id", "nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_usuario_email",
                table: "usuario",
                column: "email",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_usuario_empresa_id",
                table: "usuario",
                column: "empresa_id");

            migrationBuilder.CreateIndex(
                name: "ix_usuario_perfil",
                table: "usuario",
                column: "perfil");

            migrationBuilder.CreateIndex(
                name: "ix_usuario_public_id",
                table: "usuario",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vinculo_usuario_cliente_cliente_id_unidade_id",
                table: "vinculo_usuario_cliente",
                columns: new[] { "cliente_id", "unidade_id" });

            migrationBuilder.CreateIndex(
                name: "ix_vinculo_usuario_cliente_public_id",
                table: "vinculo_usuario_cliente",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_vinculo_usuario_cliente_usuario_id_cliente_id",
                table: "vinculo_usuario_cliente",
                columns: new[] { "usuario_id", "cliente_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria_evento");

            migrationBuilder.DropTable(
                name: "job");

            migrationBuilder.DropTable(
                name: "refresh_token");

            migrationBuilder.DropTable(
                name: "sequencia_tenant");

            migrationBuilder.DropTable(
                name: "tentativa_login");

            migrationBuilder.DropTable(
                name: "vinculo_usuario_cliente");

            migrationBuilder.DropTable(
                name: "unidade");

            migrationBuilder.DropTable(
                name: "usuario");

            migrationBuilder.DropTable(
                name: "cliente");

            migrationBuilder.DropTable(
                name: "perfil");

            migrationBuilder.DropTable(
                name: "empresa");
        }
    }
}
