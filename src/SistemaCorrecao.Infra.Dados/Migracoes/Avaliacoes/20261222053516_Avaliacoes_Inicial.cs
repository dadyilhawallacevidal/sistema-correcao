using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaCorrecao.Infra.Dados.Migracoes.Avaliacoes
{
    /// <inheritdoc />
    public partial class Avaliacoes_Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "simulado",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    codigo = table.Column<int>(type: "integer", nullable: false),
                    nome = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false, collation: "sc_nome"),
                    ano_letivo = table.Column<int>(type: "integer", nullable: false),
                    periodo_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    periodo_fim = table.Column<DateOnly>(type: "date", nullable: false),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false),
                    revisao = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_simulado", x => x.id);
                    table.UniqueConstraint("ak_simulado_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_simulado_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "documento",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    simulado_id = table.Column<long>(type: "bigint", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    turma_id = table.Column<long>(type: "bigint", nullable: false),
                    unidade_id = table.Column<long>(type: "bigint", nullable: false),
                    paginas = table.Column<int>(type: "integer", nullable: false),
                    quantidade_alunos = table.Column<int>(type: "integer", nullable: false),
                    tamanho_bytes = table.Column<long>(type: "bigint", nullable: false),
                    arquivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    gerado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    layout_versao_id = table.Column<long>(type: "bigint", nullable: true),
                    desatualizado = table.Column<bool>(type: "boolean", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_documento", x => x.id);
                    table.UniqueConstraint("ak_documento_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_documento_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documento_simulado_tenant_id_simulado_id",
                        columns: x => new { x.tenant_id, x.simulado_id },
                        principalTable: "simulado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documento_template_layout_tenant_id_layout_versao_id",
                        columns: x => new { x.tenant_id, x.layout_versao_id },
                        principalTable: "template_layout",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documento_turma_tenant_id_turma_id",
                        columns: x => new { x.tenant_id, x.turma_id },
                        principalTable: "turma",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_documento_unidade_tenant_id_unidade_id",
                        columns: x => new { x.tenant_id, x.unidade_id },
                        principalTable: "unidade",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "prova",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    simulado_id = table.Column<long>(type: "bigint", nullable: false),
                    template_id = table.Column<long>(type: "bigint", nullable: false),
                    qtd_questoes = table.Column<int>(type: "integer", nullable: false),
                    qtd_alternativas = table.Column<int>(type: "integer", nullable: false),
                    layout_versao_id = table.Column<long>(type: "bigint", nullable: true),
                    recalculo_pendente = table.Column<bool>(type: "boolean", nullable: false),
                    revisao = table.Column<int>(type: "integer", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prova", x => x.id);
                    table.UniqueConstraint("ak_prova_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_prova_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prova_simulado_tenant_id_simulado_id",
                        columns: x => new { x.tenant_id, x.simulado_id },
                        principalTable: "simulado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prova_template_layout_tenant_id_layout_versao_id",
                        columns: x => new { x.tenant_id, x.layout_versao_id },
                        principalTable: "template_layout",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prova_template_tenant_id_template_id",
                        columns: x => new { x.tenant_id, x.template_id },
                        principalTable: "template",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "simulado_participante",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    simulado_id = table.Column<long>(type: "bigint", nullable: false),
                    aluno_id = table.Column<long>(type: "bigint", nullable: false),
                    turma_id = table.Column<long>(type: "bigint", nullable: false),
                    unidade_id = table.Column<long>(type: "bigint", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_simulado_participante", x => x.id);
                    table.UniqueConstraint("ak_simulado_participante_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_simulado_participante_aluno_tenant_id_aluno_id",
                        columns: x => new { x.tenant_id, x.aluno_id },
                        principalTable: "aluno",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_simulado_participante_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_simulado_participante_simulado_tenant_id_simulado_id",
                        columns: x => new { x.tenant_id, x.simulado_id },
                        principalTable: "simulado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_simulado_participante_turma_tenant_id_turma_id",
                        columns: x => new { x.tenant_id, x.turma_id },
                        principalTable: "turma",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_simulado_participante_unidade_tenant_id_unidade_id",
                        columns: x => new { x.tenant_id, x.unidade_id },
                        principalTable: "unidade",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "simulado_turma",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    simulado_id = table.Column<long>(type: "bigint", nullable: false),
                    turma_id = table.Column<long>(type: "bigint", nullable: false),
                    unidade_id = table.Column<long>(type: "bigint", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_simulado_turma", x => x.id);
                    table.UniqueConstraint("ak_simulado_turma_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_simulado_turma_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_simulado_turma_simulado_tenant_id_simulado_id",
                        columns: x => new { x.tenant_id, x.simulado_id },
                        principalTable: "simulado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_simulado_turma_turma_tenant_id_turma_id",
                        columns: x => new { x.tenant_id, x.turma_id },
                        principalTable: "turma",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_simulado_turma_unidade_tenant_id_unidade_id",
                        columns: x => new { x.tenant_id, x.unidade_id },
                        principalTable: "unidade",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "prova_questao",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    prova_id = table.Column<long>(type: "bigint", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    gabarito = table.Column<char>(type: "character(1)", nullable: true),
                    disciplina = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    assunto = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    peso = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: true),
                    anulada = table.Column<bool>(type: "boolean", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prova_questao", x => x.id);
                    table.UniqueConstraint("ak_prova_questao_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_prova_questao_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prova_questao_prova_tenant_id_prova_id",
                        columns: x => new { x.tenant_id, x.prova_id },
                        principalTable: "prova",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "prova_questao_historico",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    prova_id = table.Column<long>(type: "bigint", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    campo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    valor_anterior = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    valor_novo = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_prova_questao_historico", x => x.id);
                    table.UniqueConstraint("ak_prova_questao_historico_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_prova_questao_historico_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prova_questao_historico_prova_tenant_id_prova_id",
                        columns: x => new { x.tenant_id, x.prova_id },
                        principalTable: "prova",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_prova_questao_historico_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_documento_public_id",
                table: "documento",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_documento_tenant_id_layout_versao_id",
                table: "documento",
                columns: new[] { "tenant_id", "layout_versao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_documento_tenant_id_simulado_id_tipo_turma_id",
                table: "documento",
                columns: new[] { "tenant_id", "simulado_id", "tipo", "turma_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_documento_tenant_id_turma_id",
                table: "documento",
                columns: new[] { "tenant_id", "turma_id" });

            migrationBuilder.CreateIndex(
                name: "ix_documento_tenant_id_unidade_id",
                table: "documento",
                columns: new[] { "tenant_id", "unidade_id" });

            migrationBuilder.CreateIndex(
                name: "ix_prova_public_id",
                table: "prova",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prova_tenant_id_layout_versao_id",
                table: "prova",
                columns: new[] { "tenant_id", "layout_versao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_prova_tenant_id_simulado_id",
                table: "prova",
                columns: new[] { "tenant_id", "simulado_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prova_tenant_id_template_id",
                table: "prova",
                columns: new[] { "tenant_id", "template_id" });

            migrationBuilder.CreateIndex(
                name: "ix_prova_questao_public_id",
                table: "prova_questao",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prova_questao_tenant_id_prova_id_numero",
                table: "prova_questao",
                columns: new[] { "tenant_id", "prova_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prova_questao_historico_public_id",
                table: "prova_questao_historico",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_prova_questao_historico_tenant_id_prova_id_em",
                table: "prova_questao_historico",
                columns: new[] { "tenant_id", "prova_id", "em" });

            migrationBuilder.CreateIndex(
                name: "ix_prova_questao_historico_usuario_id",
                table: "prova_questao_historico",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_simulado_public_id",
                table: "simulado",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_simulado_tenant_id_ano_letivo",
                table: "simulado",
                columns: new[] { "tenant_id", "ano_letivo" });

            migrationBuilder.CreateIndex(
                name: "ix_simulado_tenant_id_codigo",
                table: "simulado",
                columns: new[] { "tenant_id", "codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_simulado_participante_public_id",
                table: "simulado_participante",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_simulado_participante_tenant_id_aluno_id",
                table: "simulado_participante",
                columns: new[] { "tenant_id", "aluno_id" });

            migrationBuilder.CreateIndex(
                name: "ix_simulado_participante_tenant_id_simulado_id_aluno_id",
                table: "simulado_participante",
                columns: new[] { "tenant_id", "simulado_id", "aluno_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_simulado_participante_tenant_id_turma_id",
                table: "simulado_participante",
                columns: new[] { "tenant_id", "turma_id" });

            migrationBuilder.CreateIndex(
                name: "ix_simulado_participante_tenant_id_unidade_id",
                table: "simulado_participante",
                columns: new[] { "tenant_id", "unidade_id" });

            migrationBuilder.CreateIndex(
                name: "ix_simulado_turma_public_id",
                table: "simulado_turma",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_simulado_turma_tenant_id_simulado_id_turma_id",
                table: "simulado_turma",
                columns: new[] { "tenant_id", "simulado_id", "turma_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_simulado_turma_tenant_id_turma_id",
                table: "simulado_turma",
                columns: new[] { "tenant_id", "turma_id" });

            migrationBuilder.CreateIndex(
                name: "ix_simulado_turma_tenant_id_unidade_id",
                table: "simulado_turma",
                columns: new[] { "tenant_id", "unidade_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "documento");

            migrationBuilder.DropTable(
                name: "prova_questao");

            migrationBuilder.DropTable(
                name: "prova_questao_historico");

            migrationBuilder.DropTable(
                name: "simulado_participante");

            migrationBuilder.DropTable(
                name: "simulado_turma");

            migrationBuilder.DropTable(
                name: "prova");

            migrationBuilder.DropTable(
                name: "simulado");
        }
    }
}
