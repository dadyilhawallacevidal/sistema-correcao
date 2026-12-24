# Contrato: documento do desenho, versão 2 (diferenças sobre a 1)

Base: [desenho-v1.md](../../001-editor-layout-master/contracts/desenho-v1.md). Vale tudo o que não está aqui.

## Versão

`versaoEsquema`: `1` ou `2` na entrada; outro valor → 400. A saída (respostas e gravação) é sempre `2`.
Documento `1` recebe os padrões abaixo nos campos ausentes; campos da versão 2 presentes nele são honrados. Campos desconhecidos continuam ignorados.

**Números**: continuam inteiros, exceto `opacidade`, número decimal com até 2 casas.

## Página

```json
"pagina": {
  "largura": 2480, "altura": 3508,
  "fundo": { "tipo": "imagem", "imagemId": "7b1c…", "opacidade": 0.3 },
  "marcaDagua": { "imagemId": "91aa…", "opacidade": 0.15, "escala": 50, "rotacao": -30, "centro": { "x": 1240, "y": 1754 } }
}
```

| Campo | Regra | Padrão |
|---|---|---|
| `fundo` | ausente ou `null` = `{ "tipo": "nenhum" }` | `nenhum` |
| `fundo.tipo` | `nenhum`, `cor`, `imagem` | — |
| `fundo.cor` | `#rrggbb`; obrigatório em `cor` | — |
| `fundo.imagemId` | GUID; obrigatório em `imagem` | — |
| `fundo.opacidade` | 0..0,5; só em `imagem` | 0,3 |
| `marcaDagua` | ausente ou `null` = sem marca | — |
| `marcaDagua.imagemId` | GUID, obrigatório | — |
| `marcaDagua.opacidade` | 0,05..0,5 | 0,15 |
| `marcaDagua.escala` | 10..100, % da largura da página (a altura segue a proporção) | 50 |
| `marcaDagua.rotacao` | −90..90 graus, horário | 0 |
| `marcaDagua.centro` | `{x, y}` dentro da página | centro da página |

Campos que não se aplicam ao `tipo` do fundo são ignorados e não regravados.

## `Texto` e `CaixaDeTexto`

| Campo | Regra | Padrão |
|---|---|---|
| `familia` | `DejaVu Sans`, `DejaVu Serif`, `DejaVu Sans Mono`, `Liberation Sans`, `Liberation Serif`, `Liberation Mono` | `DejaVu Sans` |
| `negrito`, `italico`, `sublinhado` | booleano | `false` |
| `cor` | `^#[0-9a-fA-F]{6}$`; gravada em minúsculas | `#000000` |
| `tamanhoFonte` | 6..72 (sem mudança) | — |

A `cor` vale para o texto e o sublinhado; a borda da `CaixaDeTexto` continua preta. Texto com luminância
relativa acima de 0,85 não conta como tinta nas regras nem como estrutura de alinhamento (a borda conta).

## Componente `Imagem`

```json
{ "id": "img1", "tipo": "Imagem", "x": 200, "y": 120, "largura": 400, "altura": 200,
  "imagemId": "7b1c…", "opacidade": 1, "manterProporcao": true }
```

| Campo | Regra | Padrão |
|---|---|---|
| `imagemId` | GUID, obrigatório | — |
| `largura`, `altura` | 1..10000 | — |
| `opacidade` | 0,05..1 | 1 |
| `manterProporcao` | verdadeiro: inteira e centrada na caixa; falso: esticada | `true` |

Tinta: a caixa desenhada (ajustada, se mantém a proporção).

## Ordem de pintura

1. página branca; 2. `fundo` (imagem: cobre a página inteira, centrada, cortando o excesso); 3. `marcaDagua`;
4. **limpeza**: disco branco de raio `1,6·bolha.raio + 8` pontos sob cada bolha de questão, flag e código, e retângulo
branco na região de cada `Qr` (só quando há fundo ou marca d'água); 5. componentes, na ordem do array.

Ao fim do passo 3, antes da limpeza, mede-se a camada de fundo: cada pixel da página em cinza de 8 bits
(`0,299R + 0,587G + 0,114B`); se o **percentil 5** for menor que 153 (0,60), o desenho tem o problema
`fundo-escuro`. Vale para a composição (fundo mais marca), além dos limites de cada um.

## Cor do master

`Rgba8888` quando houver `cor` de texto com R, G e B diferentes entre si, `fundo` ≠ `nenhum`, `marcaDagua` ou
`Imagem`; senão `Gray8`.

## Problemas novos

`fundo-escuro` (cor de fundo abaixo de 0,85 **ou** camada composta escura), `imagem-ausente` e
`imagens-excessivas` (imagens distintas referenciadas somando mais de 30.000.000 pixels). Luminância relativa: `0,2126·R + 0,7152·G + 0,0722·B` com
os canais linearizados (sRGB, WCAG).

## 0.4.1: fidelidade da grade

O esquema continua 2; os campos são opcionais e o padrão é o desenho de antes.

| Componente | Campo | Valores | Padrão |
|---|---|---|---|
| `GradeDeQuestoes` | `fundoNumeracao` | `nenhum`, `cinza` | `nenhum` |
| `GradeDeQuestoes` | `corBolha`, `corNumeracao` | `#rrggbb` | `#000000` |
| `QuadroDeFlags`, `CodigoDeficiencia` | `corBolha` | `#rrggbb` | `#000000` |

- **Fundo da numeração**: um retângulo `#c8c8c8` por coluna, pintado antes dos números e das bolhas; da borda
  esquerda da numeração (`cx − 4,9R`) até `cx − 1,2R`, da primeira à última linha da coluna com meio
  `passoQuestao` de folga acima e abaixo. Conta como tinta, com folga mínima de 1,2R do centro das bolhas (as demais
  tintas seguem com 1,6R).
- **Cor das bolhas**: vale para os anéis. A letra dentro da bolha continua cinza-clara. Luminância relativa acima de
  0,35 gera o problema bloqueante `cor-bolha-clara` (o motor detecta o anel até o cinza 150,
  aproximadamente). Cor diferente de `#000000` torna bloqueante a conferência da
  versão, como o fundo e a imagem.
- **Master colorido**: cor de bolha ou de número fora do cinza gera o master colorido.
- **Referência de alinhamento**: continua sendo o próprio master impresso. O scanner em preto e branco real guarda
  o cinza em retícula, e uma referência mais clara que o impresso derruba o alinhamento.
- **Importação**: a recuperação preenche os campos a partir do master. `letraNaBolha` vale com tinta no miolo das
  bolhas (mediana de pixels escuros acima de 4% do disco de 0,6R); `fundoNumeracao`, com o bloco cinza estreito ao
  lado da coluna; `corBolha` e `corNumeracao`, pela cor dominante dos anéis e dos números da primeira coluna
  (quase cinza vale `#000000`). Uma só `corNumeracao` por grade: colunas de cores alternadas saem com a da primeira.
