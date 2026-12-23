using NSubstitute;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Erros;
using SistemaCorrecao.Templates.Application.Portas;
using SistemaCorrecao.Templates.Application.Services;
using SistemaCorrecao.Templates.Contracts;
using SistemaCorrecao.Templates.Domain;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Templates.Desenho;

public sealed class TemplateServiceDoCartaoTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly Falsos _falsos = new();

    private TemplateService Servico => new(
        _falsos.Acesso, _falsos.Templates, _falsos.Layouts, Substitute.For<ICalibracaoRepositorio>(), _falsos.Posicoes,
        Substitute.For<IDesenhoLayoutRepositorio>(), _falsos.Avaliacoes, _falsos.Arquivos,
        Substitute.For<IMotorDeLayout>(), _falsos.Unidade);

    [Theory]
    [InlineData("1.3", 10, "qtdCodigoDeficiencia")]
    [InlineData("discursivo-1.0", null, "origemMaster")]
    public async Task Alterar_a_versao_revalida_o_cartao_desenhado_e_nao_grava(string versao, int? codigo, string campo)
    {
        var template = _falsos.Com(DesenhosDeTeste.Template(codigo: 10), 5);

        var erro = await Assert.ThrowsAsync<ErroAplicacaoException>(() => Servico.AtualizarAsync(
            template.PublicId,
            new SalvarTemplateRequest(TipoTemplate.Prova, 7, "Desenhado", 20, 4, versao, QtdCodigoDeficiencia: codigo),
            Ct));

        Assert.Equal(400, erro.Status);
        Assert.Contains(campo, erro.Errors!.Keys);
        await _falsos.Unidade.DidNotReceiveWithAnyArgs().SalvarAsync(default);
    }
}
