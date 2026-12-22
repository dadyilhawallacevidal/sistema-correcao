using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Templates.Domain;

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
        b.HasIndex(t => new { t.TenantId, t.CodigoQr }).IsUnique();
    }
}

internal sealed class VersaoLayoutConfiguracao : IEntityTypeConfiguration<VersaoLayout>
{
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
