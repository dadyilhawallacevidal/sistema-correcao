using Xunit;
using SistemaCorrecao.Compartilhado.Dominio;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Testes.Unidade.Leitura;

public sealed class RegrasDeLeituraTestes
{
    private static MarcaDaQuestao Marca(char letra, bool marcada = false, bool duvidosa = false, bool rasura = false)
        => new(letra, marcada, duvidosa, rasura);

    [Theory]
    [InlineData(ClassificacaoLida.Unica, TipoResposta.Letra, 'B')]
    [InlineData(ClassificacaoLida.Branco, TipoResposta.Branco, null)]
    [InlineData(ClassificacaoLida.Multipla, TipoResposta.Multipla, null)]
    [InlineData(ClassificacaoLida.Duvidosa, TipoResposta.Pendente, null)]
    public void Converte_a_classificacao_do_motor_na_resposta_efetiva(
        ClassificacaoLida classificacao, TipoResposta resposta, char? letra)
    {
        var lida = RegrasDeLeitura.DoMotor(classificacao, [Marca('A'), Marca('B', marcada: true)]);

        Assert.Equal((resposta, letra), lida);
    }

    [Fact]
    public void Sugere_branco_sem_marca_alguma()
        => Assert.Equal((TipoResposta.Branco, null), RegrasDeLeitura.Sugestao([Marca('A'), Marca('B')]));

    [Fact]
    public void Sugere_a_unica_marca_duvidosa()
        => Assert.Equal((TipoResposta.Letra, (char?)'B'), RegrasDeLeitura.Sugestao([Marca('A'), Marca('B', duvidosa: true)]));

    [Fact]
    public void Ignora_a_rasura_na_sugestao()
        => Assert.Equal(
            (TipoResposta.Letra, (char?)'C'),
            RegrasDeLeitura.Sugestao([Marca('A', marcada: true, rasura: true), Marca('C', marcada: true)]));

    [Fact]
    public void Sugere_multipla_com_duas_marcas()
        => Assert.Equal(
            (TipoResposta.Multipla, null),
            RegrasDeLeitura.Sugestao([Marca('A', marcada: true), Marca('C', duvidosa: true)]));

    [Theory]
    [InlineData(new[] { true, true, true, true }, true)]
    [InlineData(new[] { true, false, true, true }, false)]
    [InlineData(new[] { true }, false)]
    [InlineData(new bool[0], false)]
    public void Reconhece_o_quadro_contraditorio(bool[] marcadas, bool esperado)
        => Assert.Equal(esperado, RegrasDeLeitura.FlagsContraditorias(marcadas));

    [Theory]
    [InlineData(false, false, false, EstadoCartao.Lido)]
    [InlineData(false, true, false, EstadoCartao.RequerRevisao)]
    [InlineData(true, false, false, EstadoCartao.RequerRevisao)]
    [InlineData(false, true, true, EstadoCartao.Revisado)]
    [InlineData(true, false, true, EstadoCartao.RequerRevisao)]
    public void Define_o_estado_ao_fim_da_leitura(
        bool pendencia, bool requerRevisao, bool confirmado, EstadoCartao esperado)
        => Assert.Equal(esperado, RegrasDeLeitura.EstadoAposLeitura(pendencia, requerRevisao, confirmado));

    [Theory]
    [InlineData(FaseLote.Recebido, EstadoCartao.Lido, EstadoLote.Recebido)]
    [InlineData(FaseLote.Dividindo, EstadoCartao.Lido, EstadoLote.Dividindo)]
    [InlineData(FaseLote.Falhou, EstadoCartao.Lido, EstadoLote.Falhou)]
    [InlineData(FaseLote.Lendo, EstadoCartao.Recebido, EstadoLote.Lendo)]
    [InlineData(FaseLote.Lendo, EstadoCartao.Processando, EstadoLote.Lendo)]
    [InlineData(FaseLote.Lendo, EstadoCartao.RequerRevisao, EstadoLote.ConcluidoComPendencias)]
    [InlineData(FaseLote.Lendo, EstadoCartao.NaoIdentificado, EstadoLote.ConcluidoComPendencias)]
    [InlineData(FaseLote.Lendo, EstadoCartao.Duplicado, EstadoLote.ConcluidoComPendencias)]
    [InlineData(FaseLote.Lendo, EstadoCartao.Erro, EstadoLote.ConcluidoComPendencias)]
    [InlineData(FaseLote.Lendo, EstadoCartao.Lido, EstadoLote.Concluido)]
    [InlineData(FaseLote.Lendo, EstadoCartao.Revisado, EstadoLote.Concluido)]
    [InlineData(FaseLote.Lendo, EstadoCartao.Descartado, EstadoLote.Concluido)]
    public void Deriva_o_estado_do_lote(FaseLote fase, EstadoCartao cartao, EstadoLote esperado)
        => Assert.Equal(esperado, RegrasDeLeitura.EstadoDoLote(fase, new Dictionary<EstadoCartao, int> { [cartao] = 1 }));
}
