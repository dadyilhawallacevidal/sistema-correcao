using NSubstitute;
using SistemaCorrecao.Compartilhado.Arquivos;
using SistemaCorrecao.Compartilhado.Contexto;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Compartilhado.Jobs;
using SistemaCorrecao.Compartilhado.Persistencia;
using SistemaCorrecao.Leitura.Application;
using SistemaCorrecao.Leitura.Application.Jobs;
using SistemaCorrecao.Leitura.Domain;
using SistemaCorrecao.Resultados.Contracts;
using Xunit;

namespace SistemaCorrecao.Testes.Unidade.Leitura;

/// <summary>Uma página que não sai não leva as seguintes nem encolhe o total esperado do lote.</summary>
public sealed class PaginaRecusadaTestes
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly ILoteRepositorio _lotes = Substitute.For<ILoteRepositorio>();
    private readonly ICartaoRepositorio _cartoes = Substitute.For<ICartaoRepositorio>();
    private readonly IImagensDeCartao _imagens = Substitute.For<IImagensDeCartao>();
    private readonly IArmazenamentoArquivos _arquivos = Substitute.For<IArmazenamentoArquivos>();
    private readonly IClienteAtual _cliente = Substitute.For<IClienteAtual>();
    private readonly List<Cartao> _doLote = [];
    private readonly Lote _lote = new(1, "L-20270309-001", null, 7, 1, 3);
    private readonly LoteArquivo _arquivo = new(1, 0, "turma.pdf", 8);

    public PaginaRecusadaTestes()
    {
        _cliente.ObterAsync(Ct).Returns(new ClienteAtivo(Guid.NewGuid(), "cliente"));
        _arquivo.Aceitar("arquivo.pdf", new string('a', 64), 3);
        _lotes.ObterAsync(_lote.PublicId, null, null, Ct).Returns(_lote);
        _lotes.ArquivosAsync(_lote.Id, Ct).Returns([_arquivo]);
        _cartoes.DoLoteAsync(_lote.Id, Ct).Returns(_ => [.. _doLote]);
        _cartoes.When(c => c.Adicionar(Arg.Any<Cartao>())).Do(c => _doLote.Add(c.Arg<Cartao>()));
        _arquivos.AbrirAsync("arquivo.pdf", Ct)
            .Returns(_ => new ArquivoAberto(new MemoryStream([1]), "application/pdf", 1));
    }

    private ProcessarLoteJob Job => new(
        _lotes, _cartoes, _cliente, _imagens, _arquivos,
        Substitute.For<ISequenciaTenant>(), Substitute.For<IFilaJobs>(), Substitute.For<ICorrecao>(),
        Substitute.For<IProcessamentoDeCartao>(), Substitute.For<IUnidadeDeTrabalho>());

    private EstadoLote Estado => RegrasDeLeitura.EstadoDoLote(
        _lote.Fase,
        _doLote.GroupBy(c => c.Estado).ToDictionary(g => g.Key, g => g.Count()),
        _lote.TotalPaginas);

    [Fact]
    public async Task Pagina_que_nao_renderiza_fica_registrada_e_as_seguintes_sao_lidas()
    {
        _imagens.Paginas(Arg.Any<byte[]>()).Returns([[1], null, [3]]);

        await Job.ExecutarAsync(new(_lote.PublicId), Substitute.For<IContextoJob>(), Ct);

        Assert.Equal([1, 3], _doLote.Select(c => c.Pagina));
        Assert.Equal(3, _lote.TotalPaginas);
        Assert.False(_arquivo.Aceito);
        Assert.Equal("Páginas não separadas (reprocesse o lote para tentar de novo): 2.", _arquivo.MotivoRecusa);
    }

    [Fact]
    public async Task Lote_com_pagina_faltando_termina_com_pendencias()
    {
        _imagens.Paginas(Arg.Any<byte[]>()).Returns([[1], null, [3]]);
        await Job.ExecutarAsync(new(_lote.PublicId), Substitute.For<IContextoJob>(), Ct);
        foreach (var cartao in _doLote)
        {
            cartao.IniciarLeitura();
            cartao.ConcluirLeitura(new Identificacao(), EstadoCartao.Lido, null, null, null);
        }

        Assert.Equal(EstadoLote.ConcluidoComPendencias, Estado);
    }

    [Fact]
    public async Task Job_que_esgota_as_tentativas_no_meio_mantem_o_total_e_registra_o_que_faltou()
    {
        _doLote.Add(new Cartao(1, 1, _lote.Id, _arquivo.Id, 1, 7, "p1.png"));

        await Job.AoFalharAsync(new(_lote.PublicId), Substitute.For<IContextoJob>(), Ct);

        Assert.Equal((FaseLote.Lendo, 3), (_lote.Fase, _lote.TotalPaginas));
        Assert.Equal("Páginas não separadas (reprocesse o lote para tentar de novo): 2, 3.", _arquivo.MotivoRecusa);
        Assert.Equal(EstadoLote.ConcluidoComPendencias, Estado);
    }
}
