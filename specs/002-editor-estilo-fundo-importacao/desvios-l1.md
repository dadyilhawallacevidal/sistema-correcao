# Desvios e decisões — lotes L0 e L1

## Arquivos fora da touch-list

| Arquivo | Tarefa | Motivo |
|---|---|---|
| `tests/SistemaCorrecao.Testes.Unidade/SistemaCorrecao.Testes.Unidade.csproj` | T003 | `FontesDejaVu` é `internal`; o teste de unidade precisa do link do arquivo. |
| `TU/Desenho/DesenhosDeTeste.cs` e `MasterIdenticoTestes.cs` | T015 | Ver "Referência `referencia-grade-dupla`" abaixo. |

## Referência `referencia-grade-dupla`

O fixture gravado em T008 punha o logo do cliente em (2000, 2900), sobre a terceira coluna de bolhas. O validador o
recusa (`folga-da-bolha`), então o desenho não podia ser lido em T015. O logo passou para (900, 1060). O hash novo
(`d1eda66f…`) foi gerado **com o código da 0.3.0** (commit `4eb4351`, numa worktree separada, pelo
`hash-no-conteiner.sh`) e depois conferido com o código novo. Os outros dois hashes não mudaram.

## Critério de leitura do T015

- "Zero questão em revisão" é verificado por `LeituraCartao.RequerRevisao == false` e nenhum `ForaDaBolha`, só no
  teste do fundo escuro. Os testes da 001 (extremos de raio, 200 questões) têm aviso de confiança baixa com
  respostas certas e continuam sem essa exigência.
- `referencia-flags-codigo` tem o rodapé cortado (`texto-cortado`, não bloqueante) já no fixture; o teste aceita só
  esse aviso.

## Decisões de implementação

- Campo de fundo que não se aplica ao tipo é descartado na normalização, mas com tipo JSON errado ainda é erro.
- `IReconhecedorDeTexto` sinaliza o motor ausente com `ReconhecedorIndisponivelException`; devolve `null` quando
  não lê texto.
- `IRecuperadorDeConteudo` devolve os recortes (`RecorteRecuperado`) à parte dos elementos, para o chamador gravá-los.
- `ConversorDeLayout.EstruturaDeAlinhamento` separada de `Converter`, que ganhou `estrutura: false`.
- `CorDoDesenho` fica em `DocumentoDesenho.cs`.
