using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace SistemaCorrecao.Infra.Dados.Migracoes.Leitura
{
    /// <inheritdoc />
    public partial class Leitura_Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lote",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    codigo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    descricao = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    simulado_id = table.Column<long>(type: "bigint", nullable: true),
                    fase = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    enviado_por = table.Column<long>(type: "bigint", nullable: false),
                    total_paginas = table.Column<int>(type: "integer", nullable: false),
                    job_id = table.Column<Guid>(type: "uuid", nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lote", x => x.id);
                    table.UniqueConstraint("ak_lote_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_lote_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_lote_simulado_tenant_id_simulado_id",
                        columns: x => new { x.tenant_id, x.simulado_id },
                        principalTable: "simulado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_lote_usuario_enviado_por",
                        column: x => x.enviado_por,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "lote_arquivo",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    lote_id = table.Column<long>(type: "bigint", nullable: false),
                    nome_arquivo = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    tamanho_bytes = table.Column<long>(type: "bigint", nullable: false),
                    sha256 = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    paginas = table.Column<int>(type: "integer", nullable: true),
                    aceito = table.Column<bool>(type: "boolean", nullable: false),
                    motivo_recusa = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    arquivo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_lote_arquivo", x => x.id);
                    table.UniqueConstraint("ak_lote_arquivo_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_lote_arquivo_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_lote_arquivo_lote_tenant_id_lote_id",
                        columns: x => new { x.tenant_id, x.lote_id },
                        principalTable: "lote",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cartao",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    numero = table.Column<long>(type: "bigint", nullable: false),
                    lote_id = table.Column<long>(type: "bigint", nullable: false),
                    lote_arquivo_id = table.Column<long>(type: "bigint", nullable: false),
                    pagina = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    qr_conteudo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    simulado_id = table.Column<long>(type: "bigint", nullable: true),
                    template_id = table.Column<long>(type: "bigint", nullable: true),
                    aluno_id = table.Column<long>(type: "bigint", nullable: true),
                    turma_id = table.Column<long>(type: "bigint", nullable: true),
                    unidade_id = table.Column<long>(type: "bigint", nullable: true),
                    aluno_valido_id = table.Column<long>(type: "bigint", nullable: true),
                    identificacao_manual = table.Column<bool>(type: "boolean", nullable: false),
                    confirmado = table.Column<bool>(type: "boolean", nullable: false),
                    leitura_atual_id = table.Column<long>(type: "bigint", nullable: true),
                    versao = table.Column<int>(type: "integer", nullable: false),
                    mensagem_de_erro = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    imagem_pagina = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    imagem_alinhada = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cartao", x => x.id);
                    table.UniqueConstraint("ak_cartao_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_cartao_aluno_tenant_id_aluno_id",
                        columns: x => new { x.tenant_id, x.aluno_id },
                        principalTable: "aluno",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_aluno_tenant_id_aluno_valido_id",
                        columns: x => new { x.tenant_id, x.aluno_valido_id },
                        principalTable: "aluno",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_lote_arquivo_tenant_id_lote_arquivo_id",
                        columns: x => new { x.tenant_id, x.lote_arquivo_id },
                        principalTable: "lote_arquivo",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_lote_tenant_id_lote_id",
                        columns: x => new { x.tenant_id, x.lote_id },
                        principalTable: "lote",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_simulado_tenant_id_simulado_id",
                        columns: x => new { x.tenant_id, x.simulado_id },
                        principalTable: "simulado",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_template_tenant_id_template_id",
                        columns: x => new { x.tenant_id, x.template_id },
                        principalTable: "template",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_turma_tenant_id_turma_id",
                        columns: x => new { x.tenant_id, x.turma_id },
                        principalTable: "turma",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_unidade_tenant_id_unidade_id",
                        columns: x => new { x.tenant_id, x.unidade_id },
                        principalTable: "unidade",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "alerta",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cartao_id = table.Column<long>(type: "bigint", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    motivo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    situacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    matricula_lida = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    cartao_valido_id = table.Column<long>(type: "bigint", nullable: true),
                    resolvido_por = table.Column<long>(type: "bigint", nullable: true),
                    resolvido_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alerta", x => x.id);
                    table.UniqueConstraint("ak_alerta_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_alerta_cartao_tenant_id_cartao_id",
                        columns: x => new { x.tenant_id, x.cartao_id },
                        principalTable: "cartao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_alerta_cartao_tenant_id_cartao_valido_id",
                        columns: x => new { x.tenant_id, x.cartao_valido_id },
                        principalTable: "cartao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_alerta_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_alerta_usuario_resolvido_por",
                        column: x => x.resolvido_por,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cartao_flag",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cartao_id = table.Column<long>(type: "bigint", nullable: false),
                    nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    marcada = table.Column<bool>(type: "boolean", nullable: true),
                    origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    revisado_por = table.Column<long>(type: "bigint", nullable: true),
                    revisado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cartao_flag", x => x.id);
                    table.UniqueConstraint("ak_cartao_flag_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_cartao_flag_cartao_tenant_id_cartao_id",
                        columns: x => new { x.tenant_id, x.cartao_id },
                        principalTable: "cartao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_flag_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_flag_usuario_revisado_por",
                        column: x => x.revisado_por,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "cartao_resposta",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cartao_id = table.Column<long>(type: "bigint", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    resposta = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    letra = table.Column<char>(type: "character(1)", nullable: true),
                    origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    revisado_por = table.Column<long>(type: "bigint", nullable: true),
                    revisado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cartao_resposta", x => x.id);
                    table.UniqueConstraint("ak_cartao_resposta_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_cartao_resposta_cartao_tenant_id_cartao_id",
                        columns: x => new { x.tenant_id, x.cartao_id },
                        principalTable: "cartao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_resposta_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_cartao_resposta_usuario_revisado_por",
                        column: x => x.revisado_por,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "leitura",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cartao_id = table.Column<long>(type: "bigint", nullable: false),
                    sequencia = table.Column<int>(type: "integer", nullable: false),
                    versao_motor = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    layout_versao_id = table.Column<long>(type: "bigint", nullable: false),
                    versao_layout = table.Column<int>(type: "integer", nullable: false),
                    calibracao_id = table.Column<long>(type: "bigint", nullable: true),
                    versao_calibracao = table.Column<int>(type: "integer", nullable: false),
                    requer_revisao = table.Column<bool>(type: "boolean", nullable: false),
                    confianca = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: false),
                    confianca_alinhamento = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: false),
                    alinhamento_a = table.Column<double>(type: "double precision", nullable: false),
                    alinhamento_b = table.Column<double>(type: "double precision", nullable: false),
                    alinhamento_tx = table.Column<double>(type: "double precision", nullable: false),
                    alinhamento_c = table.Column<double>(type: "double precision", nullable: false),
                    alinhamento_d = table.Column<double>(type: "double precision", nullable: false),
                    alinhamento_ty = table.Column<double>(type: "double precision", nullable: false),
                    lida_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    duracao_ms = table.Column<int>(type: "integer", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leitura", x => x.id);
                    table.UniqueConstraint("ak_leitura_omr_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_leitura_cartao_tenant_id_cartao_id",
                        columns: x => new { x.tenant_id, x.cartao_id },
                        principalTable: "cartao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leitura_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leitura_template_calibracao_tenant_id_calibracao_id",
                        columns: x => new { x.tenant_id, x.calibracao_id },
                        principalTable: "template_calibracao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leitura_template_layout_tenant_id_layout_versao_id",
                        columns: x => new { x.tenant_id, x.layout_versao_id },
                        principalTable: "template_layout",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "revisao",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    cartao_id = table.Column<long>(type: "bigint", nullable: false),
                    acao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: true),
                    flag = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    valor_anterior = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    valor_novo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    usuario_id = table.Column<long>(type: "bigint", nullable: false),
                    em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_revisao", x => x.id);
                    table.UniqueConstraint("ak_revisao_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_revisao_cartao_tenant_id_cartao_id",
                        columns: x => new { x.tenant_id, x.cartao_id },
                        principalTable: "cartao",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_revisao_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_revisao_usuario_usuario_id",
                        column: x => x.usuario_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "leitura_aviso",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    leitura_id = table.Column<long>(type: "bigint", nullable: false),
                    texto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leitura_aviso", x => x.id);
                    table.UniqueConstraint("ak_leitura_aviso_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_leitura_aviso_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leitura_aviso_leitura_omr_tenant_id_leitura_id",
                        columns: x => new { x.tenant_id, x.leitura_id },
                        principalTable: "leitura",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "leitura_flag",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    leitura_id = table.Column<long>(type: "bigint", nullable: false),
                    nome = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    marcada = table.Column<bool>(type: "boolean", nullable: false),
                    duvidosa = table.Column<bool>(type: "boolean", nullable: false),
                    preenchimento = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leitura_flag", x => x.id);
                    table.UniqueConstraint("ak_leitura_flag_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_leitura_flag_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leitura_flag_leitura_omr_tenant_id_leitura_id",
                        columns: x => new { x.tenant_id, x.leitura_id },
                        principalTable: "leitura",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "leitura_marca",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    leitura_id = table.Column<long>(type: "bigint", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    letra = table.Column<char>(type: "character(1)", nullable: false),
                    preenchimento = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: false),
                    preenchimento_anel = table.Column<decimal>(type: "numeric(4,3)", precision: 4, scale: 3, nullable: false),
                    marcada = table.Column<bool>(type: "boolean", nullable: false),
                    duvidosa = table.Column<bool>(type: "boolean", nullable: false),
                    rasura = table.Column<bool>(type: "boolean", nullable: false),
                    fora_da_bolha = table.Column<bool>(type: "boolean", nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leitura_marca", x => x.id);
                    table.UniqueConstraint("ak_leitura_marca_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_leitura_marca_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leitura_marca_leitura_tenant_id_leitura_id",
                        columns: x => new { x.tenant_id, x.leitura_id },
                        principalTable: "leitura",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "leitura_questao",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    leitura_id = table.Column<long>(type: "bigint", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    classificacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    letras = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    public_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    tenant_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_leitura_questao", x => x.id);
                    table.UniqueConstraint("ak_leitura_questao_tenant_id_id", x => new { x.tenant_id, x.id });
                    table.ForeignKey(
                        name: "fk_leitura_questao_cliente_tenant_id",
                        column: x => x.tenant_id,
                        principalTable: "cliente",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_leitura_questao_leitura_tenant_id_leitura_id",
                        columns: x => new { x.tenant_id, x.leitura_id },
                        principalTable: "leitura",
                        principalColumns: new[] { "tenant_id", "id" },
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_alerta_public_id",
                table: "alerta",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_alerta_resolvido_por",
                table: "alerta",
                column: "resolvido_por");

            migrationBuilder.CreateIndex(
                name: "ix_alerta_tenant_id_cartao_id",
                table: "alerta",
                columns: new[] { "tenant_id", "cartao_id" },
                unique: true,
                filter: "situacao = 'Aberto'");

            migrationBuilder.CreateIndex(
                name: "ix_alerta_tenant_id_cartao_valido_id",
                table: "alerta",
                columns: new[] { "tenant_id", "cartao_valido_id" });

            migrationBuilder.CreateIndex(
                name: "ix_alerta_tenant_id_situacao_tipo",
                table: "alerta",
                columns: new[] { "tenant_id", "situacao", "tipo" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_public_id",
                table: "cartao",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_aluno_id",
                table: "cartao",
                columns: new[] { "tenant_id", "aluno_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_aluno_valido_id",
                table: "cartao",
                columns: new[] { "tenant_id", "aluno_valido_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_estado_numero",
                table: "cartao",
                columns: new[] { "tenant_id", "estado", "numero" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_lote_arquivo_id_pagina",
                table: "cartao",
                columns: new[] { "tenant_id", "lote_arquivo_id", "pagina" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_lote_id",
                table: "cartao",
                columns: new[] { "tenant_id", "lote_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_numero",
                table: "cartao",
                columns: new[] { "tenant_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_simulado_id_aluno_valido_id",
                table: "cartao",
                columns: new[] { "tenant_id", "simulado_id", "aluno_valido_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_simulado_id_estado",
                table: "cartao",
                columns: new[] { "tenant_id", "simulado_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_template_id",
                table: "cartao",
                columns: new[] { "tenant_id", "template_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_turma_id",
                table: "cartao",
                columns: new[] { "tenant_id", "turma_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_tenant_id_unidade_id",
                table: "cartao",
                columns: new[] { "tenant_id", "unidade_id" });

            migrationBuilder.CreateIndex(
                name: "ix_cartao_flag_public_id",
                table: "cartao_flag",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cartao_flag_revisado_por",
                table: "cartao_flag",
                column: "revisado_por");

            migrationBuilder.CreateIndex(
                name: "ix_cartao_flag_tenant_id_cartao_id_nome",
                table: "cartao_flag",
                columns: new[] { "tenant_id", "cartao_id", "nome" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cartao_resposta_public_id",
                table: "cartao_resposta",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_cartao_resposta_revisado_por",
                table: "cartao_resposta",
                column: "revisado_por");

            migrationBuilder.CreateIndex(
                name: "ix_cartao_resposta_tenant_id_cartao_id_numero",
                table: "cartao_resposta",
                columns: new[] { "tenant_id", "cartao_id", "numero" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leitura_public_id",
                table: "leitura",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leitura_tenant_id_calibracao_id",
                table: "leitura",
                columns: new[] { "tenant_id", "calibracao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_leitura_tenant_id_cartao_id_sequencia",
                table: "leitura",
                columns: new[] { "tenant_id", "cartao_id", "sequencia" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leitura_tenant_id_layout_versao_id",
                table: "leitura",
                columns: new[] { "tenant_id", "layout_versao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_leitura_aviso_public_id",
                table: "leitura_aviso",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leitura_aviso_tenant_id_leitura_id",
                table: "leitura_aviso",
                columns: new[] { "tenant_id", "leitura_id" });

            migrationBuilder.CreateIndex(
                name: "ix_leitura_flag_public_id",
                table: "leitura_flag",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leitura_flag_tenant_id_leitura_id",
                table: "leitura_flag",
                columns: new[] { "tenant_id", "leitura_id" });

            migrationBuilder.CreateIndex(
                name: "ix_leitura_marca_public_id",
                table: "leitura_marca",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leitura_marca_tenant_id_leitura_id",
                table: "leitura_marca",
                columns: new[] { "tenant_id", "leitura_id" });

            migrationBuilder.CreateIndex(
                name: "ix_leitura_questao_public_id",
                table: "leitura_questao",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_leitura_questao_tenant_id_leitura_id",
                table: "leitura_questao",
                columns: new[] { "tenant_id", "leitura_id" });

            migrationBuilder.CreateIndex(
                name: "ix_lote_enviado_por",
                table: "lote",
                column: "enviado_por");

            migrationBuilder.CreateIndex(
                name: "ix_lote_public_id",
                table: "lote",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lote_tenant_id_codigo",
                table: "lote",
                columns: new[] { "tenant_id", "codigo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lote_tenant_id_criado_em",
                table: "lote",
                columns: new[] { "tenant_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ix_lote_tenant_id_simulado_id",
                table: "lote",
                columns: new[] { "tenant_id", "simulado_id" });

            migrationBuilder.CreateIndex(
                name: "ix_lote_arquivo_public_id",
                table: "lote_arquivo",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_lote_arquivo_tenant_id_lote_id",
                table: "lote_arquivo",
                columns: new[] { "tenant_id", "lote_id" });

            migrationBuilder.CreateIndex(
                name: "ix_revisao_public_id",
                table: "revisao",
                column: "public_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_revisao_tenant_id_cartao_id",
                table: "revisao",
                columns: new[] { "tenant_id", "cartao_id" });

            migrationBuilder.CreateIndex(
                name: "ix_revisao_usuario_id",
                table: "revisao",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "alerta");

            migrationBuilder.DropTable(
                name: "cartao_flag");

            migrationBuilder.DropTable(
                name: "cartao_resposta");

            migrationBuilder.DropTable(
                name: "leitura_aviso");

            migrationBuilder.DropTable(
                name: "leitura_flag");

            migrationBuilder.DropTable(
                name: "leitura_marca");

            migrationBuilder.DropTable(
                name: "leitura_questao");

            migrationBuilder.DropTable(
                name: "revisao");

            migrationBuilder.DropTable(
                name: "leitura");

            migrationBuilder.DropTable(
                name: "cartao");

            migrationBuilder.DropTable(
                name: "lote_arquivo");

            migrationBuilder.DropTable(
                name: "lote");
        }
    }
}
