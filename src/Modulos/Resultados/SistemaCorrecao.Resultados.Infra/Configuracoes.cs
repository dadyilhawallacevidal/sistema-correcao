using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Domain;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Resultados.Infra;

/// <summary>
/// As FKs para simulado, aluno, turma e cartão (RN-30) são a única razão para este projeto ver o Domain de outros
/// módulos.
/// </summary>
internal sealed class ResultadoConfiguracao : IEntityTypeConfiguration<Resultado>
{
    public void Configure(EntityTypeBuilder<Resultado> b)
    {
        b.EhDeTenant("resultado");
        b.Property(r => r.Situacao).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.Motivo).HasMaxLength(Resultado.MotivoMaximo);
        b.Property(r => r.Nota).HasPrecision(8, 2);
        b.Property(r => r.NotaMaxima).HasPrecision(8, 2);
        b.Property(r => r.VersaoGabarito).HasMaxLength(Resultado.VersaoGabaritoTamanho);
        b.HasIndex(r => new { r.TenantId, r.SimuladoId, r.AlunoId }).IsUnique();
        b.ReferenciaNoTenant<Resultado, Unidade>(nameof(Resultado.UnidadeId));
        b.ReferenciaNoTenant<Resultado, Simulado>(nameof(Resultado.SimuladoId));
        b.ReferenciaNoTenant<Resultado, Aluno>(nameof(Resultado.AlunoId));
        b.ReferenciaNoTenant<Resultado, Turma>(nameof(Resultado.TurmaId));
        b.ReferenciaNoTenant<Resultado, Cartao>(nameof(Resultado.CartaoId));

        b.HasMany(r => r.Questoes)
            .WithOne()
            .HasForeignKey(q => new { q.TenantId, q.ResultadoId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id })
            .OnDelete(DeleteBehavior.Cascade);
        b.HasMany(r => r.Disciplinas)
            .WithOne()
            .HasForeignKey(d => new { d.TenantId, d.ResultadoId })
            .HasPrincipalKey(r => new { r.TenantId, r.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ResultadoQuestaoConfiguracao : IEntityTypeConfiguration<ResultadoQuestao>
{
    public void Configure(EntityTypeBuilder<ResultadoQuestao> b)
    {
        b.ToTable("resultado_questao");
        b.Property(q => q.Disciplina).HasMaxLength(ResultadoQuestao.DisciplinaMaximo);
        b.Property(q => q.Assunto).HasMaxLength(ResultadoQuestao.AssuntoMaximo);
        b.Property(q => q.Tipo).HasConversion<string>().HasMaxLength(10);
        b.Property(q => q.Resposta).HasMaxLength(1);
        b.Property(q => q.Gabarito).HasMaxLength(1);
        b.Property(q => q.Peso).HasPrecision(6, 3);
        b.Property(q => q.Classe).HasConversion<string>().HasMaxLength(10);
        b.Property(q => q.Pontos).HasPrecision(6, 3);
        b.HasIndex(q => new { q.TenantId, q.ResultadoId, q.Numero }).IsUnique();
    }
}

internal sealed class ResultadoDisciplinaConfiguracao : IEntityTypeConfiguration<ResultadoDisciplina>
{
    public void Configure(EntityTypeBuilder<ResultadoDisciplina> b)
    {
        b.ToTable("resultado_disciplina");
        b.Property(d => d.Disciplina).HasMaxLength(ResultadoQuestao.DisciplinaMaximo);
        b.Property(d => d.Pontos).HasPrecision(8, 3);
        b.Property(d => d.PontosPossiveis).HasPrecision(8, 3);
        b.Property(d => d.Nota).HasPrecision(5, 2);
        b.HasIndex(d => new { d.TenantId, d.ResultadoId, d.Disciplina }).IsUnique();
    }
}

internal sealed class PedidoDeCorrecaoConfiguracao : IEntityTypeConfiguration<PedidoDeCorrecao>
{
    public void Configure(EntityTypeBuilder<PedidoDeCorrecao> b)
    {
        b.ToTable("resultado_pedido");
        b.HasIndex(p => new { p.TenantId, p.SimuladoId, p.AlunoId }).IsUnique();
        b.HasOne<Cliente>().WithMany().HasForeignKey(p => p.TenantId).OnDelete(DeleteBehavior.Restrict);
        // aluno_id sem FK: 0 é o pedido do simulado inteiro.
        b.ReferenciaNoTenant<PedidoDeCorrecao, Simulado>(nameof(PedidoDeCorrecao.SimuladoId));
    }
}
