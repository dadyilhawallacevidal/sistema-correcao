using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SistemaCorrecao.Avaliacoes.Domain;
using SistemaCorrecao.Cadastros.Domain;
using SistemaCorrecao.Identidade.Domain;
using SistemaCorrecao.Infra.Dados;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Templates.Domain;
using SistemaCorrecao.Tenancy.Domain;

namespace SistemaCorrecao.Leitura.Infra.Persistencia;

// FKs compostas para outros módulos (RN-30): a única razão para este projeto ver o Domain deles. Usuário não é
// dado de cliente, então a FK é simples. Sem FK só cartao.leitura_atual_id (ciclo cartao -> leitura -> cartao).
internal sealed class LoteConfiguracao : IEntityTypeConfiguration<Lote>
{
    public void Configure(EntityTypeBuilder<Lote> b)
    {
        b.EhDeTenant("lote");
        b.Property(l => l.Codigo).HasMaxLength(Lote.CodigoMaximo);
        b.Property(l => l.Descricao).HasMaxLength(Lote.DescricaoMaxima);
        b.Property(l => l.Fase).HasConversion<string>().HasMaxLength(20);
        b.ReferenciaNoTenant<Lote, Simulado>(nameof(Lote.SimuladoId));
        b.HasOne<Usuario>().WithMany().HasForeignKey(l => l.EnviadoPor).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(l => new { l.TenantId, l.Codigo }).IsUnique();
        b.HasIndex(l => new { l.TenantId, l.CriadoEm });
    }
}

internal sealed class LoteArquivoConfiguracao : IEntityTypeConfiguration<LoteArquivo>
{
    public void Configure(EntityTypeBuilder<LoteArquivo> b)
    {
        b.EhDeTenant("lote_arquivo");
        b.Property(a => a.NomeArquivo).HasMaxLength(LoteArquivo.NomeMaximo);
        b.Property(a => a.Sha256).HasMaxLength(64);
        b.Property(a => a.MotivoRecusa).HasMaxLength(LoteArquivo.MotivoMaximo);
        b.Property(a => a.Arquivo).HasMaxLength(Cartao.ChaveMaxima);
        b.ReferenciaNoTenant<LoteArquivo, Lote>(nameof(LoteArquivo.LoteId));
        b.HasIndex(a => new { a.TenantId, a.LoteId });
    }
}

internal sealed class CartaoConfiguracao : IEntityTypeConfiguration<Cartao>
{
    public void Configure(EntityTypeBuilder<Cartao> b)
    {
        b.EhDeTenant("cartao");
        b.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        b.Property(c => c.QrConteudo).HasMaxLength(Cartao.QrMaximo);
        b.Property(c => c.MensagemDeErro).HasMaxLength(Cartao.ErroMaximo);
        b.Property(c => c.ImagemPagina).HasMaxLength(Cartao.ChaveMaxima);
        b.Property(c => c.ImagemAlinhada).HasMaxLength(Cartao.ChaveMaxima);
        b.Property(c => c.Versao).IsConcurrencyToken();
        b.ReferenciaNoTenant<Cartao, Lote>(nameof(Cartao.LoteId));
        b.ReferenciaNoTenant<Cartao, LoteArquivo>(nameof(Cartao.LoteArquivoId));
        b.ReferenciaNoTenant<Cartao, Unidade>(nameof(Cartao.UnidadeId));
        b.ReferenciaNoTenant<Cartao, Simulado>(nameof(Cartao.SimuladoId));
        b.ReferenciaNoTenant<Cartao, Template>(nameof(Cartao.TemplateId));
        b.ReferenciaNoTenant<Cartao, Aluno>(nameof(Cartao.AlunoId));
        b.ReferenciaNoTenant<Cartao, Aluno>(nameof(Cartao.AlunoValidoId));
        b.ReferenciaNoTenant<Cartao, Turma>(nameof(Cartao.TurmaId));
        b.HasIndex(c => new { c.TenantId, c.Numero }).IsUnique();
        b.HasIndex(c => new { c.TenantId, c.LoteArquivoId, c.Pagina }).IsUnique();
        // Um só cartão vale por aluno e simulado (RN-16); nulos não colidem.
        b.HasIndex(c => new { c.TenantId, c.SimuladoId, c.AlunoValidoId }).IsUnique();
        b.HasIndex(c => new { c.TenantId, c.LoteId });
        b.HasIndex(c => new { c.TenantId, c.Estado, c.Numero });
        b.HasIndex(c => new { c.TenantId, c.SimuladoId, c.Estado });
    }
}

internal sealed class LeituraOmrConfiguracao : IEntityTypeConfiguration<LeituraOmr>
{
    public void Configure(EntityTypeBuilder<LeituraOmr> b)
    {
        b.EhDeTenant("leitura");
        b.Property(l => l.VersaoMotor).HasMaxLength(LeituraOmr.VersaoMotorMaxima);
        b.Property(l => l.Confianca).HasPrecision(4, 3);
        b.Property(l => l.ConfiancaAlinhamento).HasPrecision(4, 3);
        b.ReferenciaNoTenant<LeituraOmr, Cartao>(nameof(LeituraOmr.CartaoId));
        b.ReferenciaNoTenant<LeituraOmr, VersaoLayout>(nameof(LeituraOmr.LayoutVersaoId));
        b.ReferenciaNoTenant<LeituraOmr, CalibracaoTemplate>(nameof(LeituraOmr.CalibracaoId));
        b.HasIndex(l => new { l.TenantId, l.CartaoId, l.Sequencia }).IsUnique();
    }
}

internal sealed class QuestaoLidaConfiguracao : IEntityTypeConfiguration<QuestaoLida>
{
    public void Configure(EntityTypeBuilder<QuestaoLida> b)
    {
        b.EhDeTenant("leitura_questao");
        b.Property(q => q.Classificacao).HasConversion<string>().HasMaxLength(20);
        b.Property(q => q.Letras).HasMaxLength(QuestaoLida.LetrasMaximo);
        b.ReferenciaNoTenant<QuestaoLida, LeituraOmr>(nameof(QuestaoLida.LeituraId));
        b.HasIndex(q => new { q.TenantId, q.LeituraId });
    }
}

internal sealed class MarcaLidaConfiguracao : IEntityTypeConfiguration<MarcaLida>
{
    public void Configure(EntityTypeBuilder<MarcaLida> b)
    {
        b.EhDeTenant("leitura_marca");
        b.Property(m => m.Preenchimento).HasPrecision(4, 3);
        b.Property(m => m.PreenchimentoAnel).HasPrecision(4, 3);
        b.ReferenciaNoTenant<MarcaLida, LeituraOmr>(nameof(MarcaLida.LeituraId));
        b.HasIndex(m => new { m.TenantId, m.LeituraId });
    }
}

internal sealed class FlagLidaConfiguracao : IEntityTypeConfiguration<FlagLida>
{
    public void Configure(EntityTypeBuilder<FlagLida> b)
    {
        b.EhDeTenant("leitura_flag");
        b.Property(f => f.Nome).HasMaxLength(FlagLida.NomeMaximo);
        b.Property(f => f.Preenchimento).HasPrecision(4, 3);
        b.ReferenciaNoTenant<FlagLida, LeituraOmr>(nameof(FlagLida.LeituraId));
        b.HasIndex(f => new { f.TenantId, f.LeituraId });
    }
}

internal sealed class AvisoDeLeituraConfiguracao : IEntityTypeConfiguration<AvisoDeLeitura>
{
    public void Configure(EntityTypeBuilder<AvisoDeLeitura> b)
    {
        b.EhDeTenant("leitura_aviso");
        b.Property(a => a.Texto).HasMaxLength(AvisoDeLeitura.TextoMaximo);
        b.ReferenciaNoTenant<AvisoDeLeitura, LeituraOmr>(nameof(AvisoDeLeitura.LeituraId));
        b.HasIndex(a => new { a.TenantId, a.LeituraId });
    }
}

internal sealed class CartaoRespostaConfiguracao : IEntityTypeConfiguration<CartaoResposta>
{
    public void Configure(EntityTypeBuilder<CartaoResposta> b)
    {
        b.EhDeTenant("cartao_resposta");
        b.Ignore(r => r.Valor);
        b.Property(r => r.Resposta).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.Origem).HasConversion<string>().HasMaxLength(20);
        b.ReferenciaNoTenant<CartaoResposta, Cartao>(nameof(CartaoResposta.CartaoId));
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.RevisadoPor).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.TenantId, r.CartaoId, r.Numero }).IsUnique();
    }
}

internal sealed class CartaoFlagConfiguracao : IEntityTypeConfiguration<CartaoFlag>
{
    public void Configure(EntityTypeBuilder<CartaoFlag> b)
    {
        b.EhDeTenant("cartao_flag");
        b.Property(f => f.Nome).HasMaxLength(FlagLida.NomeMaximo);
        b.Property(f => f.Origem).HasConversion<string>().HasMaxLength(20);
        b.ReferenciaNoTenant<CartaoFlag, Cartao>(nameof(CartaoFlag.CartaoId));
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.RevisadoPor).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(f => new { f.TenantId, f.CartaoId, f.Nome }).IsUnique();
    }
}

internal sealed class RevisaoConfiguracao : IEntityTypeConfiguration<Revisao>
{
    public void Configure(EntityTypeBuilder<Revisao> b)
    {
        b.EhDeTenant("revisao");
        b.Property(r => r.Acao).HasConversion<string>().HasMaxLength(20);
        b.Property(r => r.Flag).HasMaxLength(FlagLida.NomeMaximo);
        b.Property(r => r.ValorAnterior).HasMaxLength(Revisao.ValorMaximo);
        b.Property(r => r.ValorNovo).HasMaxLength(Revisao.ValorMaximo);
        b.Property(r => r.Motivo).HasMaxLength(Revisao.MotivoMaximo);
        b.ReferenciaNoTenant<Revisao, Cartao>(nameof(Revisao.CartaoId));
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(r => new { r.TenantId, r.CartaoId });
    }
}

internal sealed class AlertaConfiguracao : IEntityTypeConfiguration<Alerta>
{
    public void Configure(EntityTypeBuilder<Alerta> b)
    {
        b.EhDeTenant("alerta");
        b.Property(a => a.Tipo).HasConversion<string>().HasMaxLength(30);
        b.Property(a => a.Motivo).HasMaxLength(Alerta.MotivoMaximo);
        b.Property(a => a.Situacao).HasConversion<string>().HasMaxLength(20);
        b.Property(a => a.MatriculaLida).HasMaxLength(Alerta.MatriculaMaxima);
        b.ReferenciaNoTenant<Alerta, Cartao>(nameof(Alerta.CartaoId));
        b.ReferenciaNoTenant<Alerta, Cartao>(nameof(Alerta.CartaoValidoId));
        b.HasOne<Usuario>().WithMany().HasForeignKey(x => x.ResolvidoPor).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(a => new { a.TenantId, a.CartaoId }).IsUnique().HasFilter("situacao = 'Aberto'");
        b.HasIndex(a => new { a.TenantId, a.Situacao, a.Tipo });
    }
}
