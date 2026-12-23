# Contrato: documento do desenho, versão 1

Vale para `PUT/GET /api/v1/templates/{id}/desenho` e para `layouts/v{n}/desenho.json`. JSON em
camelCase. Unidade: **pontos do master** (página 2480 × 3508, A4 a 300 dpi; 1 mm = 2480/210 ≈ 11,81).
`tamanhoFonte` é em **pt** (1 pt = 300/72 pontos).

**Números inteiros**: todas as coordenadas e medidas do documento (`x`, `y`, larguras, alturas,
`comprimento`, `espessura`, `raio`, passos, `larguraRotulo`) e todo `tamanhoFonte` são inteiros; número
com casa decimal → 400. **Regra única de arredondamento** ao converter de mm (editor) ou de geometria
fracionária (conversão): `Math.Round` com meio para longe do zero (`MidpointRounding.AwayFromZero`; no
TypeScript, o equivalente para valores positivos é `Math.round`). O encaixe é calculado em mm e o resultado
convertido por essa regra.

```json
{
  "versaoEsquema": 1,
  "pagina": { "largura": 2480, "altura": 3508 },
  "bolha": { "raio": 23, "espessura": 3 },
  "elementos": [
    { "id": "qr", "tipo": "Qr", "x": 100, "y": 100, "largura": 540, "altura": 540 },
    { "id": "nome", "tipo": "CampoAluno", "campo": "Nome", "x": 700, "y": 180, "largura": 1600, "altura": 70, "tamanhoFonte": 11 },
    { "id": "g1", "tipo": "GradeDeQuestoes", "x": 306, "y": 2074, "colunas": 2, "questoesPorColuna": 20,
      "primeiraQuestao": 1, "alternativas": 4, "passoAlternativa": 84, "passoQuestao": 85, "passoColuna": 561,
      "numeracao": true, "letraNaBolha": false, "cabecalhoDeLetras": true },
    { "id": "f1", "tipo": "QuadroDeFlags", "x": 192, "y": 1110, "passoY": 85, "larguraRotulo": 500,
      "itens": [ { "nome": "ausente", "rotulo": "Ausente" }, { "nome": "deficiente", "rotulo": "Deficiente" } ] }
  ]
}
```

## Raiz

| Campo | Tipo | Regra |
|---|---|---|
| `versaoEsquema` | int | `1`; outro valor → 400 |
| `pagina` | `{largura, altura}` | exatamente 2480 × 3508 |
| `bolha.raio` | int | 14..44, padrão 23 (vale para todas as bolhas do cartão) |
| `bolha.espessura` | int | ≥ 1; `espessura / raio` entre 0,06 e 0,25; padrão 3 |
| `elementos` | lista | 0..200, na **ordem de pintura** (o último fica por cima); a soma dos textos e rótulos não passa de 20 000 caracteres (o corpo das requisições é limitado a 256 KB) |

## Campos comuns de um elemento

`id` (1..40, `[A-Za-z0-9_-]`, único), `tipo`, `x`, `y`. Em elementos de caixa, `x,y` é o canto superior
esquerdo; em `GradeDeQuestoes`, `QuadroDeFlags` e `CodigoDeficiencia`, é o **centro da primeira bolha**.

## Elementos

| `tipo` | Campos | Impresso no master |
|---|---|---|
| `Qr` | `largura`, `altura` (300..1200) | nada (o QR é impresso na geração dos cartões, dentro desta região) |
| `Retangulo` | `largura`, `altura` (≥ 8), `espessura` (1..40), `preenchimento` (`"nenhum"` padrão, ou `"cinza"`) | contorno e, se houver, preenchimento cinza |
| `CaixaDeTexto` | `largura`, `altura`, `espessura` (0..40; 0 = sem borda), `texto` (0..2000), `tamanhoFonte` (6..72), `negrito`, `alinhamento` (`esquerda`, `centro`, `direita`) | borda e texto |
| `Linha` | `comprimento` (≥ 8), `orientacao` (`horizontal`, `vertical`), `espessura` (1..40) | a linha, a partir de `x,y` |
| `Texto` | `largura`, `altura`, `texto` (1..2000), `tamanhoFonte` (6..72), `negrito`, `alinhamento` | o texto, quebrado em linhas e cortado na caixa |
| `Logo` | `largura`, `altura`, `dono` (`Cliente`, `Empresa`) | o logo, inteiro e sem distorção, centrado na caixa |
| `CampoAluno` | `campo` (`Nome`, `Matricula`, `Turma`, `Unidade`), `largura`, `altura`, `tamanhoFonte` (6..24) | nada (impresso na geração dos cartões) |
| `GradeDeQuestoes` | `colunas` (1..10), `questoesPorColuna` (1..100), `quantidade` (opcional; padrão `colunas × questoesPorColuna`; só a última coluna pode ficar incompleta), `primeiraQuestao` (1..200), `alternativas` (2..10, letras A.. em ordem), `passoAlternativa`, `passoQuestao`, `passoColuna`, `numeracao` (padrão `true`), `letraNaBolha` (padrão `false`), `cabecalhoDeLetras` (padrão `false`) | bolhas, números e letras |
| `QuadroDeFlags` | `passoY`, `larguraRotulo` (padrão 500), `itens[]` (`nome`, `rotulo` 0..60), 1..8 itens | uma bolha por linha, com o rótulo à direita |
| `CodigoDeficiencia` | `passoX`, `passoY`, `rotulos` (padrão `true`); a quantidade de bolhas e o número por linha (`porLinha`) são os do perfil efetivo do template, não são gravados no documento | bolhas e, se `rotulos`, a letra dentro de cada uma |

## Traço, preenchimento e texto

- **Traço interno**: a `espessura` de `Retangulo`, `CaixaDeTexto` e `Linha` é desenhada **para dentro** da
  caixa do elemento; nada passa da caixa.
- **Linha**: a caixa é `largura = comprimento`, `altura = espessura` (horizontal) ou `largura = espessura`,
  `altura = comprimento` (vertical); o traço ocupa a caixa inteira.
- **Cinza** do `preenchimento`: `#808080`.
- **Texto** (`Texto` e `CaixaDeTexto`): margem interna de 2 mm (24 pontos) nos quatro lados; entrelinha
  1,2 × o tamanho da fonte; alinhamento vertical no topo; `alinhamento` horizontal `esquerda`, `centro` ou
  `direita`. Quebra por palavra; linha que não cabe na altura é cortada (aviso `texto-cortado`).
- **`CampoAluno`** (impresso na geração dos cartões, como hoje): uma linha, à esquerda, centrada na
  vertical, fonte reduzida até caber.
- **Tinta de uma caixa**: em `Texto` e `CaixaDeTexto`, contam como tinta a borda (se `espessura > 0`) e os
  **glifos** (a caixa de cada linha de texto, medida pelo desenhista do servidor), não o interior vazio; em
  `Retangulo`, o contorno e o preenchimento (se houver); em `Logo`, a caixa do logo já ajustada.

## Posição das bolhas

- grade: coluna `c`, linha `l`, alternativa `a` (base 0): `X = x + c·passoColuna + a·passoAlternativa`,
  `Y = y + l·passoQuestao`; número = `primeiraQuestao + c·questoesPorColuna + l`;
- flags: item `i`: `X = x`, `Y = y + i·passoY`;
- código: bolha `i`: `X = x + (i mod porLinha)·passoX`, `Y = y + floor(i / porLinha)·passoY`
  (`porLinha` = o do perfil efetivo).

No `layout.json` gerado, as questões vão ordenadas pelo número, a `Letra` de cada flag é `'1'+i` (i = posição
no perfil, base 0, como no motor) e as letras do código são as do perfil.

## Tinta gerada pela grade, flags e código

Caixas fixas (R = `bolha.raio`), usadas pelo desenho no servidor, pelo editor e pelas regras:

| Item | Caixa | Texto |
|---|---|---|
| número da questão | largura 3,2R, altura 1,2R; borda direita em `cx − 1,7R`; centrada em `cy` | à direita |
| letra do cabeçalho (acima da primeira linha da grade) | largura 1,6R, altura 1,2R; centrada em `cx`; borda inferior em `cy − 1,7R` | centrado |
| rótulo de flag | largura `larguraRotulo`, altura 1,4R; borda esquerda em `cx + 1,7R`; centrada em `cy` | à esquerda; rótulo vazio não gera tinta |
| letra dentro da bolha (grade com `letraNaBolha`, código com `rotulos`) | altura 0,9R, cinza `#AAAAAA`, centrada; não conta como tinta nas regras | centrado |

O texto é ajustado (reduzido) para caber na caixa.

## Regras

**Esquema** (400 `validacao` no `PUT`, erros por caminho, ex.: `documento.elementos[3].alternativas`):
tipos (inteiros), faixas e limites das tabelas acima, `id` repetido e `tipo` desconhecido.

**Problemas** (o rascunho é gravado; aparecem em `problemas`; impedem `renderizar`):

| `codigo` | Condição |
|---|---|
| `componente-obrigatorio` | não há exatamente um `Qr`, exatamente um `CampoAluno` de cada `campo`, ou nenhuma `GradeDeQuestoes`; há mais de um `CodigoDeficiencia` |
| `numeracao` | os números das grades não formam 1..N sem buraco nem repetição |
| `quantidade-questoes` | N ≠ `template.qtdQuestoes` |
| `quantidade-alternativas` | alguma grade com `alternativas` ≠ `template.qtdAlternativas` |
| `quantidade-flags` | total de itens dos quadros ≠ número de flags do perfil efetivo |
| `quantidade-codigo` | o perfil tem letras de código e falta o `CodigoDeficiencia` (ele só é obrigatório quando a quantidade de letras é maior que zero), ou há um e o perfil não tem letras |
| `linha-de-codigo-incompleta` | o número de letras do perfil não é múltiplo do número por linha da versão (a última linha do código ficaria incompleta) |
| `nome-de-flag` | os nomes dos itens, ordenados de cima para baixo, não são os do perfil efetivo, na ordem |
| `flag-nao-isolada` | há outra bolha, de qualquer elemento, com `\|Δy\| ≤ 0,6R` do centro de uma flag |
| `fora-da-pagina` | bolha, caixa de tinta ou elemento sai da página |
| `bolhas-proximas` | centros de duas bolhas a menos de 2,3R |
| `folga-da-bolha` | tinta que não é bolha (borda, preenchimento, linha, glifos, logo, número, letra do cabeçalho, rótulo) ou área de `CampoAluno` a menos de 1,6R do centro de uma bolha |
| `regiao-do-qr` | tinta, `CampoAluno` ou bolha toca a região do `Qr` |
| `agrupamento` | o agrupamento do motor, aplicado só aos centros das bolhas de **questões**, não reproduz o mesmo conjunto de bolhas por questão (a numeração não conta): colunas próximas demais para separar |
| `caractere-circular` | texto ou rótulo contém um de `● ○ ◯ ⚪ ⚫ ◉ ◎ ◍ ⊙ ⦿ ⭕ ❍` |
| `logo-indisponivel` | há `Logo` cujo dono não tem logo em PNG ou JPEG |

Para `agrupamento`: as bolhas de flags e de código **ficam de fora** (têm regras próprias: `flag-nao-isolada`,
`quantidade-codigo` e `linha-de-codigo-incompleta`). `AgrupadorBolhas.Agrupar(centrosDasQuestoes,
bolha.raio, opcoes)` com `Alternativas` = `"ABCDEFGHIJ"[..template.qtdAlternativas]`, `NomesFlags` vazio,
`LetrasCodigoDeficiencia` vazio e `MinimoLinhasPorColuna` = menor entre 4 e o número de linhas da coluna mais
curta do desenho.

**Avisos** (da versão gerada; só `alinhamento-fraco` impede publicar, Revisão 2 do spec): ver [api-desenho.md](./api-desenho.md#avisos).
