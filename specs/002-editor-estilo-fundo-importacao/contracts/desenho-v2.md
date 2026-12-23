# Contrato: documento do desenho, versão 2 (diferenças sobre a 1)

Base: [desenho-v1.md](../../001-editor-layout-master/contracts/desenho-v1.md). Vale tudo o que não está aqui.

## Versão

`versaoEsquema`: `1` ou `2` na entrada; outro valor → 400. A saída (respostas e gravação) é sempre `2`.
Documento `1` recebe os padrões abaixo. Campos desconhecidos continuam ignorados.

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

A `cor` vale para o texto e o sublinhado; a borda da `CaixaDeTexto` continua preta.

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
4. **limpeza**: disco branco de raio `1,6·bolha.raio` sob cada bolha de questão, flag e código, e retângulo
branco na região de cada `Qr` (só quando há fundo ou marca d'água); 5. componentes, na ordem do array.

## Cor do master

`Rgba8888` quando houver `cor` de texto com R, G e B diferentes entre si, `fundo` ≠ `nenhum`, `marcaDagua` ou
`Imagem`; senão `Gray8`.

## Problemas novos

`fundo-escuro` e `imagem-ausente` (data-model.md). Luminância relativa: `0,2126·R + 0,7152·G + 0,0722·B` com
os canais linearizados (sRGB, WCAG).
