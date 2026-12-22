using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaCorrecao.Infra.Dados.Migracoes.Cadastros
{
    /// <inheritdoc />
    public partial class Cadastros_Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "importacao_alunos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    nome_arquivo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ano_letivo = table.Column<int>(type: "integer", nullable: false),
                    unidade_id = table.Column<long>(type: "bigint", nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    atualizar_existentes = table.Column<bool>(type: "boolean", nullable: false),
                    total_linhas = table.Column<int>(type: "integer", nullable: false),
                    prontas = table.Column<int>(type: "integer", nullable: false),
                    avisos = table.Column<int>(type: "integer", nullable: false),
                    erros = table.Column<int>(type: "integer", nullable: false),
                    importadas = table.Column<int>(type: "integer", nullable: false),
                    job_id = table.Column<Guid>(type: "uuid", nullable: true),
                    finalizada_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    conteudo_apagado = table.Column<bool>(type: "boolean", nullable: false),
                    versao = table.Column<int>(type: "integer", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_importacao_alunos", x => x.id);
                    table.UniqueConstraint("ak_importacao_alunos_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_importacao_alunos_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_importacao_alunos_unidade_tenant_id_unidade_id",
                        columns: x => new { x.tenant_id, x.unidade_id },
                        principalTable: "unidade",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "turma",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    codigo = table.Column<int>(type: "integer", nullable: false),
                    unidade_id = table.Column<long>(type: "bigint", nullable: false),
                    ano_letivo = table.Column<int>(type: "integer", nullable: false),
                    serie = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false, collation: "sc_nome"),
                    nome = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, collation: "sc_nome"),
                    turno = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_turma", x => x.id);
                    table.UniqueConstraint("ak_turma_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_turma_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_turma_unidade_tenant_id_unidade_id",
                        columns: x => new { x.tenant_id, x.unidade_id },
                        principalTable: "unidade",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "importacao_coluna",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    importacao_id = table.Column<long>(type: "bigint", nullable: false),
                    posicao = table.Column<int>(type: "integer", nullable: false),
                    nome = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    amostra1 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    amostra2 = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_importacao_coluna", x => x.id);
                    table.UniqueConstraint("ak_importacao_coluna_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_importacao_coluna_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_importacao_coluna_importacao_alunos_tenant_id_importacao_id",
                        columns: x => new { x.tenant_id, x.importacao_id },
                        principalTable: "importacao_alunos",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "importacao_mapeamento",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    importacao_id = table.Column<long>(type: "bigint", nullable: false),
                    campo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    coluna = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_importacao_mapeamento", x => x.id);
                    table.UniqueConstraint("ak_importacao_mapeamento_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_importacao_mapeamento_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_importacao_mapeamento_importacao_alunos_tenant_id_importaca",
                        columns: x => new { x.tenant_id, x.importacao_id },
                        principalTable: "importacao_alunos",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "aluno",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    matricula = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, collation: "sc_nome"),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "sc_nome"),
                    data_nascimento = table.Column<DateOnly>(type: "date", nullable: true),
                    turma_id = table.Column<long>(type: "bigint", nullable: false),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_aluno", x => x.id);
                    table.UniqueConstraint("ak_aluno_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_aluno_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_aluno_turma_tenant_id_turma_id",
                        columns: x => new { x.tenant_id, x.turma_id },
                        principalTable: "turma",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "importacao_linha",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    importacao_id = table.Column<long>(type: "bigint", nullable: false),
                    linha = table.Column<int>(type: "integer", nullable: false),
                    matricula = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    data_nascimento = table.Column<DateOnly>(type: "date", nullable: true),
                    unidade_texto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    turma_texto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    serie_texto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    turno_texto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    situacao_texto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    resultado = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    acao = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    aluno_id = table.Column<long>(type: "bigint", nullable: true),
                    turma_id = table.Column<long>(type: "bigint", nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_importacao_linha", x => x.id);
                    table.UniqueConstraint("ak_importacao_linha_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_importacao_linha_aluno_tenant_id_aluno_id",
                        columns: x => new { x.tenant_id, x.aluno_id },
                        principalTable: "aluno",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_importacao_linha_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_importacao_linha_importacao_alunos_tenant_id_importacao_id",
                        columns: x => new { x.tenant_id, x.importacao_id },
                        principalTable: "importacao_alunos",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_importacao_linha_turma_tenant_id_turma_id",
                        columns: x => new { x.tenant_id, x.turma_id },
                        principalTable: "turma",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "importacao_mensagem",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    linha_id = table.Column<long>(type: "bigint", nullable: false),
                    campo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    texto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_importacao_mensagem", x => x.id);
                    table.UniqueConstraint("ak_importacao_mensagem_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_importacao_mensagem_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_importacao_mensagem_importacao_linha_tenant_id_linha_id",
                        columns: x => new { x.tenant_id, x.linha_id },
                        principalTable: "importacao_linha",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_aluno_public_id",
                table: "aluno",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_aluno_tenant_id_matricula",
                table: "aluno",
                columns: new[] { "tenant_id", "matricula" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_aluno_tenant_id_nome",
                table: "aluno",
                columns: new[] { "tenant_id", "nome" });

            migrationBuilder.CreateIndex(
                name: "ix_aluno_tenant_id_turma_id",
                table: "aluno",
                columns: new[] { "tenant_id", "turma_id" });

            migrationBuilder.CreateIndex(
                name: "ix_importacao_alunos_finalizada_em",
                table: "importacao_alunos",
                column: "finalizada_em");

            migrationBuilder.CreateIndex(
                name: "ix_importacao_alunos_public_id",
                table: "importacao_alunos",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacao_alunos_tenant_id_unidade_id",
                table: "importacao_alunos",
                columns: new[] { "tenant_id", "unidade_id" });

            migrationBuilder.CreateIndex(
                name: "ix_importacao_coluna_importacao_id_posicao",
                table: "importacao_coluna",
                columns: new[] { "importacao_id", "posicao" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacao_coluna_public_id",
                table: "importacao_coluna",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacao_coluna_tenant_id_importacao_id",
                table: "importacao_coluna",
                columns: new[] { "tenant_id", "importacao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_importacao_linha_importacao_id_linha",
                table: "importacao_linha",
                columns: new[] { "importacao_id", "linha" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacao_linha_public_id",
                table: "importacao_linha",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacao_linha_tenant_id_aluno_id",
                table: "importacao_linha",
                columns: new[] { "tenant_id", "aluno_id" });

            migrationBuilder.CreateIndex(
                name: "ix_importacao_linha_tenant_id_importacao_id",
                table: "importacao_linha",
                columns: new[] { "tenant_id", "importacao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_importacao_linha_tenant_id_turma_id",
                table: "importacao_linha",
                columns: new[] { "tenant_id", "turma_id" });

            migrationBuilder.CreateIndex(
                name: "ix_importacao_mapeamento_importacao_id_campo",
                table: "importacao_mapeamento",
                columns: new[] { "importacao_id", "campo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacao_mapeamento_public_id",
                table: "importacao_mapeamento",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacao_mapeamento_tenant_id_importacao_id",
                table: "importacao_mapeamento",
                columns: new[] { "tenant_id", "importacao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_importacao_mensagem_public_id",
                table: "importacao_mensagem",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_importacao_mensagem_tenant_id_linha_id",
                table: "importacao_mensagem",
                columns: new[] { "tenant_id", "linha_id" });

            migrationBuilder.CreateIndex(
                name: "ix_turma_public_id",
                table: "turma",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_turma_tenant_id_codigo",
                table: "turma",
                columns: new[] { "tenant_id", "codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_turma_tenant_id_unidade_id_ano_letivo_serie_nome_turno",
                table: "turma",
                columns: new[] { "tenant_id", "unidade_id", "ano_letivo", "serie", "nome", "turno" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "importacao_coluna");

            migrationBuilder.DropTable(
                name: "importacao_mapeamento");

            migrationBuilder.DropTable(
                name: "importacao_mensagem");

            migrationBuilder.DropTable(
                name: "importacao_linha");

            migrationBuilder.DropTable(
                name: "aluno");

            migrationBuilder.DropTable(
                name: "importacao_alunos");

            migrationBuilder.DropTable(
                name: "turma");
        }
    }
}
