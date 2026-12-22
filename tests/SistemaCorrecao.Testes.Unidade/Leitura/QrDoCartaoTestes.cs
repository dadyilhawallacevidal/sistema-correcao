using Xunit;
using SistemaCorrecao.Leitura.Domain;

namespace SistemaCorrecao.Testes.Unidade.Leitura;

public sealed class QrDoCartaoTestes
{
    [Fact]
    public void Interpreta_os_seis_campos()
        => Assert.Equal(new QrDoCartao(34, 3, 12, 7, "2019004471"), QrDoCartao.Interpretar("1;34;3;12;7;2019004471"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("texto qualquer")]
    [InlineData("2;34;3;12;7;2019004471")]
    [InlineData("1;34;3;12;7")]
    [InlineData("1;34;3;12;7;2019004471;extra")]
    [InlineData("1;0;3;12;7;2019004471")]
    [InlineData("1;-1;3;12;7;2019004471")]
    [InlineData("1;34;3;12;sete;2019004471")]
    [InlineData("1;34;3;12;7;")]
    [InlineData("1;34;3;12;7;matricula com espaço")]
    [InlineData("1;34;3;12;7;123456789012345678901")]
    [InlineData("1;34;3;12;7;' OR 1=1 --")]
    public void Recusa_conteudo_fora_do_formato(string? conteudo) => Assert.Null(QrDoCartao.Interpretar(conteudo));
}
