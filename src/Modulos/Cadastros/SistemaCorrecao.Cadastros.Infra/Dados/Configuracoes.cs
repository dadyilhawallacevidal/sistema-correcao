using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Cadastros.Infra.Dados;

internal sealed class TurmaConfiguracao : IEntityTypeConfiguration<Turma>
{
    public void Configure(EntityTypeBuilder<Turma> b)
    {
        b.EhDeTenant("turma");
        b.Ignore(t => t.Rotulo);
        b.Property(t => t.Serie).HasMaxLength(RegrasCadastros.SerieMaximo).UsarColacaoDeNome();
        b.Property(t => t.Nome).HasMaxLength(RegrasCadastros.NomeDaTurmaMaximo).UsarColacaoDeNome();
        b.Property(t => t.Turno).HasConversion<string>().HasMaxLength(20);
        b.ReferenciaNoTenant<Turma, Unidade>(nameof(Turma.UnidadeId));
        b.HasIndex(t => new { t.TenantId, t.Codigo }).IsUnique();
        b.HasIndex(t => new { t.TenantId, t.UnidadeId, t.AnoLetivo, t.Serie, t.Nome, t.Turno }).IsUnique();
    }
}

internal sealed class AlunoConfiguracao : IEntityTypeConfiguration<Aluno>
{
    public void Configure(EntityTypeBuilder<Aluno> b)
    {
        b.EhDeTenant("aluno");
        b.Property(a => a.Matricula).HasMaxLength(RegrasCadastros.MatriculaMaximo).UsarColacaoDeNome();
        b.Property(a => a.Nome).HasMaxLength(RegrasCadastros.NomeDeAlunoMaximo).UsarColacaoDeNome();
        b.Property(a => a.Situacao).HasConversion<string>().HasMaxLength(20);
        b.ReferenciaNoTenant<Aluno, Turma>(nameof(Aluno.TurmaId));
        b.HasIndex(a => new { a.TenantId, a.Matricula }).IsUnique();
        b.HasIndex(a => new { a.TenantId, a.TurmaId });
        b.HasIndex(a => new { a.TenantId, a.Nome });
    }
}

internal sealed class ImportacaoAlunosConfiguracao : IEntityTypeConfiguration<ImportacaoAlunos>
{
    public void Configure(EntityTypeBuilder<ImportacaoAlunos> b)
    {
        b.EhDeTenant("importacao_alunos");
        b.Property(i => i.NomeArquivo).HasMaxLength(ImportacaoAlunos.NomeArquivoMaximo);
        b.Property(i => i.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(i => i.Versao).IsConcurrencyToken();
        b.ReferenciaNoTenant<ImportacaoAlunos, Unidade>(nameof(ImportacaoAlunos.UnidadeId));
        b.HasIndex(i => i.FinalizadaEm);
    }
}

internal sealed class ImportacaoColunaConfiguracao : IEntityTypeConfiguration<ImportacaoColuna>
{
    public void Configure(EntityTypeBuilder<ImportacaoColuna> b)
    {
        b.EhDeTenant("importacao_coluna");
        b.Property(c => c.Nome).HasMaxLength(ImportacaoColuna.NomeMaximo);
        b.Property(c => c.Amostra1).HasMaxLength(ImportacaoColuna.AmostraMaxima);
        b.Property(c => c.Amostra2).HasMaxLength(ImportacaoColuna.AmostraMaxima);
        b.ReferenciaNoTenant<ImportacaoColuna, ImportacaoAlunos>(nameof(ImportacaoColuna.ImportacaoId));
        b.HasIndex(c => new { c.ImportacaoId, c.Posicao }).IsUnique();
    }
}

internal sealed class ImportacaoMapeamentoConfiguracao : IEntityTypeConfiguration<ImportacaoMapeamento>
{
    public void Configure(EntityTypeBuilder<ImportacaoMapeamento> b)
    {
        b.EhDeTenant("importacao_mapeamento");
        b.Property(m => m.Campo).HasConversion<string>().HasMaxLength(20);
        b.Property(m => m.Coluna).HasMaxLength(ImportacaoColuna.NomeMaximo);
        b.ReferenciaNoTenant<ImportacaoMapeamento, ImportacaoAlunos>(nameof(ImportacaoMapeamento.ImportacaoId));
        b.HasIndex(m => new { m.ImportacaoId, m.Campo }).IsUnique();
    }
}

internal sealed class ImportacaoLinhaConfiguracao : IEntityTypeConfiguration<ImportacaoLinha>
{
    public void Configure(EntityTypeBuilder<ImportacaoLinha> b)
    {
        b.EhDeTenant("importacao_linha");
        b.Property(l => l.Matricula).HasMaxLength(ImportacaoLinha.TextoMaximo);
        b.Property(l => l.Nome).HasMaxLength(ImportacaoLinha.TextoMaximo);
        b.Property(l => l.UnidadeTexto).HasMaxLength(ImportacaoLinha.TextoMaximo);
        b.Property(l => l.TurmaTexto).HasMaxLength(ImportacaoLinha.TextoMaximo);
        b.Property(l => l.SerieTexto).HasMaxLength(ImportacaoLinha.TextoMaximo);
        b.Property(l => l.TurnoTexto).HasMaxLength(ImportacaoLinha.TextoMaximo);
        b.Property(l => l.SituacaoTexto).HasMaxLength(ImportacaoLinha.TextoMaximo);
        b.Property(l => l.Resultado).HasConversion<string>().HasMaxLength(10);
        b.Property(l => l.Acao).HasConversion<string>().HasMaxLength(10);
        b.ReferenciaNoTenant<ImportacaoLinha, ImportacaoAlunos>(nameof(ImportacaoLinha.ImportacaoId));
        b.ReferenciaNoTenant<ImportacaoLinha, Aluno>(nameof(ImportacaoLinha.AlunoId));
        b.ReferenciaNoTenant<ImportacaoLinha, Turma>(nameof(ImportacaoLinha.TurmaId));
        b.HasIndex(l => new { l.ImportacaoId, l.Linha }).IsUnique();
        // Cascata no banco: apagar as linhas em bloco leva as mensagens junto.
        b.HasMany(l => l.Mensagens)
            .WithOne()
            .HasForeignKey(m => new { m.TenantId, m.LinhaId })
            .HasPrincipalKey(l => new { l.TenantId, l.Id })
            .OnDelete(DeleteBehavior.Cascade);
    }
}

internal sealed class ImportacaoMensagemConfiguracao : IEntityTypeConfiguration<ImportacaoMensagem>
{
    public void Configure(EntityTypeBuilder<ImportacaoMensagem> b)
    {
        b.EhDeTenant("importacao_mensagem");
        b.Property(m => m.Campo).HasMaxLength(ImportacaoMensagem.CampoMaximo);
        b.Property(m => m.Texto).HasMaxLength(ImportacaoMensagem.TextoMaximo);
    }
}
