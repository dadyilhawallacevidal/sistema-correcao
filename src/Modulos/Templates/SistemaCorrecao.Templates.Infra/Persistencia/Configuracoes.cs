using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Templates.Domain.Desenho;

namespace SistemaCorrecao.Templates.Infra.Persistencia;

internal sealed class TemplateConfiguracao : IEntityTypeConfiguration<Template>
{
    public void Configure(EntityTypeBuilder<Template> b)
    {
        b.EhDeTenant("template");
        b.ComTokenDeConcorrencia();
        b.Property(t => t.Tipo).HasConversion<string>().HasMaxLength(20);
        b.Property(t => t.Situacao).HasConversion<string>().HasMaxLength(20);
        b.Property(t => t.Nome).HasMaxLength(RegrasTemplate.NomeMaximo).UsarColacaoDeNome();
        b.Property(t => t.VersaoTxt).HasMaxLength(30);
        b.Property(t => t.ArquivoMaster).HasMaxLength(300);
        b.Property(t => t.MasterHash).HasMaxLength(64);
        b.Property(t => t.OrigemMaster)
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasDefaultValue(OrigemDoMaster.Arquivo);
        b.HasIndex(t => new { t.TenantId, t.CodigoQr }).IsUnique();
    }
}

internal sealed class VersaoLayoutConfiguracao : IEntityTypeConfiguration<VersaoLayout>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<VersaoLayout> b)
    {
        b.EhDeTenant("template_layout");
        // Publicar um rascunho e trocar o master (que o arquiva) ao mesmo tempo: um dos dois recebe conflito.
        b.ComTokenDeConcorrencia();
        b.ReferenciaNoTenant<VersaoLayout, Template>(nameof(VersaoLayout.TemplateId));
        b.Ignore(l => l.Qr);
        b.Property(l => l.Situacao).HasConversion<string>().HasMaxLength(20);
        b.Property(l => l.Origem).HasConversion<string>().HasMaxLength(20);
        b.Property(l => l.Motivo).HasMaxLength(RegrasTemplate.MotivoMaximo);
        b.Property(l => l.MensagemDeErro).HasMaxLength(RegrasTemplate.MensagemDeErroMaxima);
        b.Property(l => l.ArquivoLayout).HasMaxLength(300);
        b.Property(l => l.ArquivoReferencia).HasMaxLength(300);
        b.Property(l => l.Hash).HasMaxLength(64);
        b.Property(l => l.MasterHash).HasMaxLength(64);
        b.Property(l => l.Importado).HasDefaultValue(false);
        b.Property(l => l.Avisos)
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                texto => JsonSerializer.Deserialize<List<AvisoDeLayout>>(texto, Json)!,
                new ValueComparer<IReadOnlyList<AvisoDeLayout>>(
                    (a, c) => a!.SequenceEqual(c!), v => v.Count, v => v.ToList()));
        b.HasIndex(l => new { l.TemplateId, l.Versao }).IsUnique();
        // No máximo uma publicada e uma extração em andamento por template, também sob concorrência.
        b.HasIndex(l => l.TemplateId, "ix_template_layout_publicada")
            .IsUnique()
            .HasFilter($"situacao = '{nameof(SituacaoLayout.Publicada)}'")
            .HasDatabaseName("ix_template_layout_publicada");
        b.HasIndex(l => l.TemplateId, "ix_template_layout_extraindo")
            .IsUnique()
            .HasFilter($"situacao = '{nameof(SituacaoLayout.Extraindo)}'")
            .HasDatabaseName("ix_template_layout_extraindo");
    }
}

internal sealed class DesenhoLayoutConfiguracao : IEntityTypeConfiguration<DesenhoLayout>
{
    public void Configure(EntityTypeBuilder<DesenhoLayout> b)
    {
        b.EhDeTenant("template_desenho");
        b.ComTokenDeConcorrencia();
        b.ReferenciaNoTenant<DesenhoLayout, Template>(nameof(DesenhoLayout.TemplateId));
        b.ReferenciaNoTenant<DesenhoLayout, Template>(nameof(DesenhoLayout.ImportadoDeTemplateId));
        // O documento é o JSON do contrato desenho-v1. A comparação é pelo texto: o jsonb reordena as chaves,
        // mas o EF compara os objetos já materializados.
        b.Property(d => d.Documento)
            .HasColumnType("jsonb")
            .HasConversion(
                v => EsquemaDoDesenho.Serializar(v),
                texto => EsquemaDoDesenho.Desserializar(texto),
                new ValueComparer<DocumentoDesenho>(
                    (a, c) => EsquemaDoDesenho.Serializar(a!) == EsquemaDoDesenho.Serializar(c!),
                    v => EsquemaDoDesenho.Serializar(v).GetHashCode(StringComparison.Ordinal),
                    v => v));
        b.HasIndex(d => d.TemplateId).IsUnique();
    }
}

internal sealed class ImagemDeTemplateConfiguracao : IEntityTypeConfiguration<ImagemDeTemplate>
{
    public void Configure(EntityTypeBuilder<ImagemDeTemplate> b)
    {
        b.EhDeTenant("template_imagem");
        b.ReferenciaNoTenant<ImagemDeTemplate, Template>(nameof(ImagemDeTemplate.TemplateId));
        b.HasIndex(i => new { i.TemplateId, i.ImagemId }).IsUnique();
    }
}

internal sealed class CalibracaoTemplateConfiguracao : IEntityTypeConfiguration<CalibracaoTemplate>
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public void Configure(EntityTypeBuilder<CalibracaoTemplate> b)
    {
        b.EhDeTenant("template_calibracao");
        b.ReferenciaNoTenant<CalibracaoTemplate, Template>(nameof(CalibracaoTemplate.TemplateId));
        // As OpcoesLeitura do cliente, em JSON: campo ausente ou nulo é o padrão do motor.
        b.Property(c => c.Valores)
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, Json),
                texto => JsonSerializer.Deserialize<ValoresCalibracao>(texto, Json)!,
                new ValueComparer<ValoresCalibracao>(
                    (a, c) => a == c, v => v.GetHashCode(), v => v));
        b.HasIndex(c => new { c.TemplateId, c.Versao }).IsUnique();
    }
}

internal sealed class PosicaoTemplateConfiguracao : IEntityTypeConfiguration<PosicaoTemplate>
{
    public void Configure(EntityTypeBuilder<PosicaoTemplate> b)
    {
        b.EhDeTenant("template_posicao");
        b.ReferenciaNoTenant<PosicaoTemplate, Template>(nameof(PosicaoTemplate.TemplateId));
        b.Ignore(p => p.Valor);
        b.Property(p => p.Campo).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(p => new { p.TemplateId, p.Campo }).IsUnique();
    }
}
