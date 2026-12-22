using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using UnidadeEscolar = SistemaCorrecao.Tenancy.Domain.Unidade;

namespace SistemaCorrecao.Avaliacoes.Infra.Persistencia;

// Ids de outros módulos (turma_id, aluno_id, template_id, layout_versao_id, usuario_id) ficam sem FK até a integração.

internal sealed class SimuladoConfiguracao : IEntityTypeConfiguration<Simulado>
{
    public void Configure(EntityTypeBuilder<Simulado> b)
    {
        b.EhDeTenant("simulado");
        b.Property(s => s.Nome).HasMaxLength(Simulado.NomeMaximo).UsarColacaoDeNome();
        b.Property(s => s.Situacao).HasConversion<string>().HasMaxLength(20);
        b.HasIndex(s => new { s.TenantId, s.Codigo }).IsUnique();
        b.HasIndex(s => new { s.TenantId, s.AnoLetivo });
    }
}

internal sealed class SimuladoTurmaConfiguracao : IEntityTypeConfiguration<SimuladoTurma>
{
    public void Configure(EntityTypeBuilder<SimuladoTurma> b)
    {
        b.EhDeTenant("simulado_turma");
        b.HasOne<Simulado>()
            .WithMany(s => s.Turmas)
            .HasForeignKey(t => new { t.TenantId, t.SimuladoId })
            .HasPrincipalKey(s => new { s.TenantId, s.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.ReferenciaNoTenant<SimuladoTurma, UnidadeEscolar>(nameof(SimuladoTurma.UnidadeId));
        b.HasIndex(t => new { t.TenantId, t.SimuladoId, t.TurmaId }).IsUnique();
    }
}

internal sealed class SimuladoParticipanteConfiguracao : IEntityTypeConfiguration<SimuladoParticipante>
{
    public void Configure(EntityTypeBuilder<SimuladoParticipante> b)
    {
        b.EhDeTenant("simulado_participante");
        b.ReferenciaNoTenant<SimuladoParticipante, Simulado>(nameof(SimuladoParticipante.SimuladoId));
        b.ReferenciaNoTenant<SimuladoParticipante, UnidadeEscolar>(nameof(SimuladoParticipante.UnidadeId));
        b.HasIndex(p => new { p.TenantId, p.SimuladoId, p.AlunoId }).IsUnique();
    }
}

internal sealed class ProvaConfiguracao : IEntityTypeConfiguration<Prova>
{
    public void Configure(EntityTypeBuilder<Prova> b)
    {
        b.EhDeTenant("prova");
        b.Ignore(p => p.GabaritoCompleto);
        b.Ignore(p => p.PesoTotal);
        b.ReferenciaNoTenant<Prova, Simulado>(nameof(Prova.SimuladoId));
        b.HasIndex(p => new { p.TenantId, p.SimuladoId }).IsUnique();
        b.HasIndex(p => new { p.TenantId, p.TemplateId });
    }
}

internal sealed class ProvaQuestaoConfiguracao : IEntityTypeConfiguration<ProvaQuestao>
{
    public void Configure(EntityTypeBuilder<ProvaQuestao> b)
    {
        b.EhDeTenant("prova_questao");
        b.Ignore(q => q.Dados);
        b.Property(q => q.Disciplina).HasMaxLength(RegrasGabarito.DisciplinaMaxima);
        b.Property(q => q.Assunto).HasMaxLength(RegrasGabarito.AssuntoMaximo);
        b.Property(q => q.Peso).HasPrecision(6, RegrasGabarito.CasasDoPeso);
        b.HasOne<Prova>()
            .WithMany(p => p.Questoes)
            .HasForeignKey(q => new { q.TenantId, q.ProvaId })
            .HasPrincipalKey(p => new { p.TenantId, p.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasIndex(q => new { q.TenantId, q.ProvaId, q.Numero }).IsUnique();
    }
}

internal sealed class ProvaQuestaoHistoricoConfiguracao : IEntityTypeConfiguration<ProvaQuestaoHistorico>
{
    public void Configure(EntityTypeBuilder<ProvaQuestaoHistorico> b)
    {
        b.EhDeTenant("prova_questao_historico");
        b.Property(h => h.Campo).HasConversion<string>().HasMaxLength(20);
        b.Property(h => h.ValorAnterior).HasMaxLength(RegrasGabarito.AssuntoMaximo);
        b.Property(h => h.ValorNovo).HasMaxLength(RegrasGabarito.AssuntoMaximo);
        b.Property(h => h.Motivo).HasMaxLength(ProvaQuestaoHistorico.MotivoMaximo);
        b.ReferenciaNoTenant<ProvaQuestaoHistorico, Prova>(nameof(ProvaQuestaoHistorico.ProvaId));
        b.HasIndex(h => new { h.TenantId, h.ProvaId, h.Em });
    }
}

internal sealed class DocumentoConfiguracao : IEntityTypeConfiguration<Documento>
{
    public void Configure(EntityTypeBuilder<Documento> b)
    {
        b.EhDeTenant("documento");
        b.Property(d => d.Tipo).HasConversion<string>().HasMaxLength(20);
        b.Property(d => d.Arquivo).HasMaxLength(300);
        b.ReferenciaNoTenant<Documento, Simulado>(nameof(Documento.SimuladoId));
        b.ReferenciaNoTenant<Documento, UnidadeEscolar>(nameof(Documento.UnidadeId));
        b.HasIndex(d => new { d.TenantId, d.SimuladoId, d.Tipo, d.TurmaId }).IsUnique();
    }
}
