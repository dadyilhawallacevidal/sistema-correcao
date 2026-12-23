# Contrato: documento do desenho, versão 1

Vale para `PUT/GET /api/v1/templates/{id}/desenho` e para `layouts/v{n}/desenho.json`. JSON em
camelCase. Unidade: **pontos do master** (página 2480 × 3508, A4 a 300 dpi; 1 mm = 2480/210 ≈ 11,81).
`tamanhoFonte` é em **pt** (1 pt = 300/72 pontos). Números podem ter uma casa decimal.

```json
{
  "versaoEsquema": 1,
  "pagina": { "largura": 2480, "altura": 3508 },
  "bolha": { "raio": 23, "espessura": 3 },
  "elementos": [
    { "id": "qr", "tipo": "Qr", "x": 100, "y": 100, "largura": 540, "altura": 540 },
    { "id": "nome", "tipo": "CampoAluno", "campo": "Nome", "x": 700, "y": 180, "largura": 1600, "altura": 70, "tamanhoFonte": 11 },
    { "id": "g1", "tipo": "GradeDeQuestoes", "x": 306, "y": 2074, "colunas": 2, "questoesPorColuna": 20,
      "primeiraQuestao": 1, "alternativas": 4, "passoAlternativa": 84, "passoQuestao": 84.6, "passoColuna": 561,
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
| `bolha.raio` | número | 14..45, padrão 23 (vale para todas as bolhas do cartão) |
| `bolha.espessura` | número | ≥ 1; `espessura / raio` entre 0,06 e 0,25; padrão 3 |
| `elementos` | lista | 0..200; a soma dos textos e rótulos não passa de 20 000 caracteres (o corpo das requisições é limitado a 256 KB) |

## Campos comuns de um elemento

`id` (1..40, `[A-Za-z0-9_-]`, único), `tipo`, `x`, `y`. Em elementos de caixa, `x,y` é o canto superior
esquerdo; em `GradeDeQuestoes`, `QuadroDeFlags` e `CodigoDeficiencia`, é o **centro da primeira bolha**.

## Elementos

| `tipo` | Campos | Impresso no master |
|---|---|---|
| `Qr` | `largura`, `altura` (300..1200) | nada (o QR é impresso na geração dos cartões, dentro desta região) |
| `Retangulo` | `largura`, `altura` (≥ 8), `espessura` (1..40), `preenchimento` (`"nenhum"` padrão, ou `"cinza"`) | contorno e, se houver, preenchimento |
| `CaixaDeTexto` | `largura`, `altura`, `espessura` (0..40; 0 = sem borda), `texto` (0..2000), `tamanhoFonte` (6..72), `negrito`, `alinhamento` (`esquerda`, `centro`, `direita`) | borda e texto |
| `Linha` | `comprimento` (≥ 8), `orientacao` (`horizontal`, `vertical`), `espessura` (1..40) | a linha, a partir de `x,y` |
| `Texto` | `largura`, `altura`, `texto` (1..2000), `tamanhoFonte` (6..72), `negrito`, `alinhamento` | o texto, quebrado em linhas e cortado na caixa |
| `Logo` | `largura`, `altura`, `dono` (`Cliente`, `Empresa`) | o logo, inteiro e sem distorção, centrado na caixa |
| `CampoAluno` | `campo` (`Nome`, `Matricula`, `Turma`, `Unidade`), `largura`, `altura`, `tamanhoFonte` (6..24) | nada (impresso na geração dos cartões) |
| `GradeDeQuestoes` | `colunas` (1..10), `questoesPorColuna` (1..100), `quantidade` (opcional; padrão `colunas × questoesPorColuna`; só a última coluna pode ficar incompleta), `primeiraQuestao` (1..200), `alternativas` (2..10, letras A.. em ordem), `passoAlternativa`, `passoQuestao`, `passoColuna`, `numeracao` (padrão `true`), `letraNaBolha` (padrão `false`), `cabecalhoDeLetras` (padrão `false`) | bolhas, números e letras |
| `QuadroDeFlags` | `passoY`, `larguraRotulo` (padrão 500), `itens[]` (`nome`, `rotulo` 0..60), 1..8 itens | uma bolha por linha, com o rótulo à direita |
| `CodigoDeficiencia` | `passoX`, `passoY`, `porLinha` (1..12), `rotulos` (padrão `true`); a quantidade de bolhas é a do perfil efetivo do template | bolhas e, se `rotulos`, a letra dentro de cada uma |

Posição das bolhas:

- grade: coluna `c`, linha `l`, alternativa `a` (base 0): `X = x + c·passoColuna + a·passoAlternativa`,
  `Y = y + l·passoQuestao`; número = `primeiraQuestao + c·questoesPorColuna + l`;
- flags: item `i`: `X = x`, `Y = y + i·passoY`;
- código: bolha `i`: `X = x + (i mod porLinha)·passoX`, `Y = y + floor(i / porLinha)·passoY`.

## Tinta gerada pela grade, flags e código

Caixas fixas (R = `bolha.raio`), usadas pelo desenho no servidor, pelo editor e pelas regras:

| Item | Caixa |
|---|---|
| número da questão | largura 3,2R, altura 1,2R; borda direita em `cx − 1,7R`; centrada em `cy` |
| letra do cabeçalho (acima da primeira linha da grade) | largura 1,6R, altura 1,2R; centrada em `cx`; borda inferior em `cy − 1,7R` |
| rótulo de flag | largura `larguraRotulo`, altura 1,4R; borda esquerda em `cx + 1,7R`; centrada em `cy` |
| letra dentro da bolha (grade com `letraNaBolha`, código com `rotulos`) | altura 0,9R, cinza `#AAAAAA`, centrada; não conta como tinta nas regras |

O texto é ajustado (reduzido) para caber na caixa.

## Regras

**Esquema** (400 `validacao` no `PUT`, erros por caminho, ex.: `documento.elementos[3].alternativas`):
tipos, faixas e limites das tabelas acima, `id` repetido e `tipo` desconhecido.

**Problemas** (o rascunho é gravado; aparecem em `problemas`; impedem `renderizar`):

| `codigo` | Condição |
|---|---|
| `componente-obrigatorio` | não há exatamente um `Qr`, exatamente um `CampoAluno` de cada `campo`, ou nenhuma `GradeDeQuestoes`; há mais de um `CodigoDeficiencia` |
| `numeracao` | os números das grades não formam 1..N sem buraco nem repetição |
| `quantidade-questoes` | N ≠ `template.qtdQuestoes` |
| `quantidade-alternativas` | alguma grade com `alternativas` ≠ `template.qtdAlternativas` |
| `quantidade-flags` | total de itens dos quadros ≠ número de flags do perfil efetivo |
| `quantidade-codigo` | falta o `CodigoDeficiencia` com perfil com código, ou há um com perfil sem código |
| `nome-de-flag` | os nomes dos itens, ordenados de cima para baixo, não são os do perfil efetivo, na ordem |
| `fora-da-pagina` | bolha, caixa de tinta ou elemento sai da página |
| `bolhas-proximas` | centros de duas bolhas a menos de 2,6R |
| `folga-da-bolha` | tinta (borda, preenchimento, linha, texto, logo, número, letra, rótulo) ou área de `CampoAluno` a menos de 1,6R do centro de uma bolha |
| `regiao-do-qr` | tinta, `CampoAluno` ou bolha toca a região do `Qr` |
| `agrupamento` | o agrupamento do motor, aplicado aos centros do desenho, não reproduz o mesmo conjunto de bolhas por questão (a numeração não conta), flags e código (flag que não fica isolada, colunas próximas demais, linha de código incompleta) |
| `caractere-circular` | texto ou rótulo contém um de `● ○ ◯ ⚪ ⚫ ◉ ◎ ◍ ⊙ ⦿ ⭕ ❍` |
| `logo-indisponivel` | há `Logo` cujo dono não tem logo em PNG ou JPEG |

Para `agrupamento`: `AgrupadorBolhas.Agrupar(centros, bolha.raio, opcoes)` com as opções do perfil efetivo,
`Alternativas` = `"ABCDEFGHIJ"[..template.qtdAlternativas]` e `MinimoLinhasPorColuna` = menor entre 4 e o
número de linhas da coluna mais curta do desenho.

**Avisos** (da versão gerada; não impedem publicar): ver [api-desenho.md](./api-desenho.md#avisos).
