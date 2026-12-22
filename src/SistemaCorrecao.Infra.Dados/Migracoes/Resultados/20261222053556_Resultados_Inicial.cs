using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaCorrecao.Infra.Dados.Migracoes.Resultados
{
    /// <inheritdoc />
    public partial class Resultados_Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "resultado",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    simulado_id = table.Column<long>(type: "bigint", nullable: false),
                    aluno_id = table.Column<long>(type: "bigint", nullable: false),
                    cartao_id = table.Column<long>(type: "bigint", nullable: false),
                    cartao_public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    turma_id = table.Column<long>(type: "bigint", nullable: false),
                    unidade_id = table.Column<long>(type: "bigint", nullable: false),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    nota = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    nota_maxima = table.Column<decimal>(type: "numeric(8,2)", precision: 8, scale: 2, nullable: true),
                    acertos = table.Column<int>(type: "integer", nullable: true),
                    erros = table.Column<int>(type: "integer", nullable: true),
                    brancos = table.Column<int>(type: "integer", nullable: true),
                    rasuras = table.Column<int>(type: "integer", nullable: true),
                    anuladas = table.Column<int>(type: "integer", nullable: true),
                    versao_gabarito = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    calculado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resultado", x => x.id);
                    table.UniqueConstraint("ak_resultado_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_resultado_aluno_tenant_id_aluno_id",
                        columns: x => new { x.tenant_id, x.aluno_id },
                        principalTable: "aluno",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultado_cartao_tenant_id_cartao_id",
                        columns: x => new { x.tenant_id, x.cartao_id },
                        principalTable: "cartao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultado_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultado_simulado_tenant_id_simulado_id",
                        columns: x => new { x.tenant_id, x.simulado_id },
                        principalTable: "simulado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultado_turma_tenant_id_turma_id",
                        columns: x => new { x.tenant_id, x.turma_id },
                        principalTable: "turma",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultado_unidade_tenant_id_unidade_id",
                        columns: x => new { x.tenant_id, x.unidade_id },
                        principalTable: "unidade",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "resultado_pedido",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false),
                    simulado_id = table.Column<long>(type: "bigint", nullable: false),
                    aluno_id = table.Column<long>(type: "bigint", nullable: false),
                    versao = table.Column<long>(type: "bigint", nullable: false),
                    versao_atendida = table.Column<long>(type: "bigint", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resultado_pedido", x => x.id);
                    table.ForeignKey(
                        name: "fk_resultado_pedido_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_resultado_pedido_simulado_tenant_id_simulado_id",
                        columns: x => new { x.tenant_id, x.simulado_id },
                        principalTable: "simulado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "resultado_disciplina",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false),
                    resultado_id = table.Column<long>(type: "bigint", nullable: false),
                    disciplina = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    acertos = table.Column<int>(type: "integer", nullable: false),
                    erros = table.Column<int>(type: "integer", nullable: false),
                    brancos = table.Column<int>(type: "integer", nullable: false),
                    rasuras = table.Column<int>(type: "integer", nullable: false),
                    anuladas = table.Column<int>(type: "integer", nullable: false),
                    pontos = table.Column<decimal>(type: "numeric(8,3)", precision: 8, scale: 3, nullable: false),
                    pontos_possiveis = table.Column<decimal>(type: "numeric(8,3)", precision: 8, scale: 3, nullable: false),
                    nota = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resultado_disciplina", x => x.id);
                    table.ForeignKey(
                        name: "fk_resultado_disciplina_resultado_tenant_id_resultado_id",
                        columns: x => new { x.tenant_id, x.resultado_id },
                        principalTable: "resultado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "resultado_questao",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false),
                    resultado_id = table.Column<long>(type: "bigint", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    disciplina = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    assunto = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    tipo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    resposta = table.Column<char>(type: "character(1)", maxLength: 1, nullable: true),
                    gabarito = table.Column<char>(type: "character(1)", maxLength: 1, nullable: true),
                    peso = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: true),
                    classe = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    pontos = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: false),
                    revisada = table.Column<bool>(type: "boolean", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_resultado_questao", x => x.id);
                    table.ForeignKey(
                        name: "fk_resultado_questao_resultado_tenant_id_resultado_id",
                        columns: x => new { x.tenant_id, x.resultado_id },
                        principalTable: "resultado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_resultado_public_id",
                table: "resultado",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_resultado_tenant_id_aluno_id",
                table: "resultado",
                columns: new[] { "tenant_id", "aluno_id" });

            migrationBuilder.CreateIndex(
                name: "ix_resultado_tenant_id_cartao_id",
                table: "resultado",
                columns: new[] { "tenant_id", "cartao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_resultado_tenant_id_simulado_id_aluno_id",
                table: "resultado",
                columns: new[] { "tenant_id", "simulado_id", "aluno_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_resultado_tenant_id_turma_id",
                table: "resultado",
                columns: new[] { "tenant_id", "turma_id" });

            migrationBuilder.CreateIndex(
                name: "ix_resultado_tenant_id_unidade_id",
                table: "resultado",
                columns: new[] { "tenant_id", "unidade_id" });

            migrationBuilder.CreateIndex(
                name: "ix_resultado_disciplina_tenant_id_resultado_id_disciplina",
                table: "resultado_disciplina",
                columns: new[] { "tenant_id", "resultado_id", "disciplina" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_resultado_pedido_tenant_id_simulado_id_aluno_id",
                table: "resultado_pedido",
                columns: new[] { "tenant_id", "simulado_id", "aluno_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_resultado_questao_tenant_id_resultado_id_numero",
                table: "resultado_questao",
                columns: new[] { "tenant_id", "resultado_id", "numero" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "resultado_disciplina");

            migrationBuilder.DropTable(
                name: "resultado_pedido");

            migrationBuilder.DropTable(
                name: "resultado_questao");

            migrationBuilder.DropTable(
                name: "resultado");
        }
    }
}
