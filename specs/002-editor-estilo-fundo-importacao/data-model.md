# Data Model: feature 002

**Sem migração.** Nenhuma tabela ou coluna nova: o documento é `jsonb` e as imagens são arquivos. A coluna
existente `template_desenho.versao_esquema` passa a ser gravada com `2`.

## Documento do desenho (`Templates.Domain/Desenho/`)

Contrato em [contracts/desenho-v2.md](./contracts/desenho-v2.md).

| Tipo | Mudança |
|---|---|
| `DocumentoDesenho` | `VersaoAtual = 2`; `VersoesAceitas = 1, 2` |
| `PaginaDoDesenho` | `+ FundoDaPagina? Fundo`, `+ MarcaDagua? MarcaDagua` |
| `FundoDaPagina` (novo) | `Tipo` (`nenhum`, `cor`, `imagem`), `Cor?`, `ImagemId?`, `Opacidade?` |
| `MarcaDagua` (novo) | `ImagemId`, `Opacidade` 0,15, `Escala`, `Rotacao`, `Centro?` (`PontoDaPagina(X, Y)`) |
| `ElementoTexto`, `ElementoCaixaDeTexto` | `+ Familia`, `Italico`, `Sublinhado`, `Cor` (com padrões) |
| `ElementoImagem` (novo) | `ImagemId`, `Largura`, `Altura`, `Opacidade` 1, `ManterProporcao` true |
| `FamiliasDeFonte` (novo) | a lista fechada de D2 |

Derivações novas no documento: `ImagensReferenciadas()` (elementos, fundo e marca d'água, sem repetição) e
`UsaCor()` (research R6).

## Imagem do desenho (arquivo, não entidade)

| Atributo | Regra |
|---|---|
| `imagemId` | GUID gerado pelo servidor |
| conteúdo | PNG ou JPEG (pela assinatura), ≤ 5 MB, lado 1..4000 |
| `largura`, `altura` | do conteúdo, já com a orientação EXIF |

Chaves em `ChavesDeTemplateHelper`:

| Chave | Uso |
|---|---|
| `clientes/{c}/templates/{t}/desenho/imagens/{imagemId:N}.{png\|jpg}` | repositório do template |
| `…/templates/{t}/layouts/v{n}/img-{imagemId:N}.{png\|jpg}` | foto da versão (imutável), ao lado de `desenho.json` |

Transições: enviada → (referenciada no desenho ↔ não referenciada) → apagada. Só se apaga a não referenciada
pelo desenho salvo. A foto da versão nunca é apagada pela API de imagens.

## Portas (`Templates.Application/Portas/`)

- `ImagemDoDesenho(byte[] Conteudo, string Tipo, int Largura, int Altura)`;
  `ImagensDoDesenho` = mapa `imagemId → ImagemDoDesenho`.
- `IDesenhistaDeMaster.Desenhar/MedirTextos` recebem também `ImagensDoDesenho?` (opcional).
- `IRecuperadorDeConteudo.RecuperarAsync(master, geometria, limite, ct)` →
  `ConteudoRecuperado(Elementos, Imagens novas, Contagem, Avisos)`.
- `IReconhecedorDeTexto.ReconhecerAsync(png, ct)` → `(Texto, ConfiancaMedia)?`; lança/indica indisponível.

## Resultado da recuperação (só na resposta)

`textos`, `imagens`, `linhas`, `retangulos`, `ignorados` (inteiros ≥ 0); avisos `ocr-indisponivel`,
`ocr-incompleto`, `master-indisponivel`, `regioes-excedentes`, `recuperacao-falhou`.

## Regras novas

| `codigo` | Condição |
|---|---|
| `fundo-escuro` | `fundo.tipo = cor` com luminância relativa < 0,85 |
| `imagem-ausente` | `imagemId` de componente, fundo ou marca d'água sem arquivo |

`folga-da-bolha`, `regiao-do-qr`, `fora-da-pagina` e `perto-da-margem` passam a ver `Imagem` (caixa ajustada,
como o logo) e o sublinhado. `alinhamento-fraco` conta `Imagem` como estrutura.

## `Template`

Sem campo novo. "Editar no sistema" usa `ConfigurarCartao(Desenho, qtdFlags, qtdCodigo, emUso)` com
`qtdFlags = atual ?? geometria.Flags` e `qtdCodigo = atual ?? geometria.Codigo` quando nunca publicado, e
`null` (manter) quando publicado.

## `DesenhoLayout`

Sem campo novo. Após "Editar no sistema": `Importado = true`, `ImportadoDeTemplateId` = o próprio template.
