# Resultado do quickstart (2026-12-23)

Ambiente: API em Development na porta 5000, com os jobs ligados; PostgreSQL num contêiner próprio (porta 55432,
removido ao final); `ng serve` na 4200; Chromium do Playwright; `tesseract` 5.5 com `por`. O roteiro manual usa só
dados fictícios.

## Testes e imagem

| Item | Resultado |
|---|---|
| SC-005: masters de referência no contêiner (`hash-no-conteiner.sh`) | **Passou**, 3 de 3. |
| SC-006: importar `referencia-grade-dupla` em menos de 60 s | **Passou**, 3,9 s (3 textos, 16 imagens, 5 linhas, 1 retângulo, 0 ignorados). |
| SC-007: imagem no máximo 80 MB acima da 0.3.0 | **Passou**: 806 MB → 861 MB em disco (+55 MB); conteúdo comprimido 210 → 228 MB. |
| `tesseract --list-langs` e fontes na imagem | `eng`, `osd`, `por`; DejaVu e Liberation presentes. |
| `GET /fontes/LiberationSans-Italic.ttf` no contêiner | 200 `font/ttf`. |

## Roteiro manual

Os passos 1 a 6 rodaram pelo `ClientApp/e2e/editar-cartao-enviado.e2e.ts` (tela e API reais), com o master
sintético gerado pelo próprio sistema.

| Passo | Resultado |
|---|---|
| 1. Enviar master, extrair, publicar | **Passou** (preparado pela API). |
| 2. "Editar no sistema" com recuperação | **Passou**: abre com o resumo; o publicado não muda. |
| 3. Família, itálico, sublinhado e cor; prévia | **Passou.** |
| 4. Fundo claro; fundo escuro | **Passou** para fundo em cor. A imagem preta como fundo fica coberta pelos testes de unidade e de integração, não pela tela. |
| 5. Enviar imagem, inserir, marca d'água, "em uso" | **Passou.** A imagem inserida pelo clique cai sobre o QR e precisa ser movida. |
| 6. Renderizar e publicar; cartões, preenchimento e leitura | **Passou** até publicar. Cartões e leitura: `EdicaoDeArquivoDePontaAPontaTestes`, com marcas sintéticas; **impressão e scanner não foram executados**. |
| 7. Desenho da 0.3.0 abre como v2 e gera o mesmo master | Coberto por testes (unidade e hash no contêiner), **não executado na tela**. |

## Verificação com cartões reais do sistema legado

Seis cartões em branco (três da versão 1.1, três da 1.2), fora do repositório: criar o template, enviar o master,
extrair, publicar, "Editar no sistema" com recuperação, renderizar e publicar.

Os três 1.1 **não extraem com o padrão de 2 flags** ("3 bolhas isoladas, mas o esperado era 2 flags"): a letra "O" de
um título conta como bolha. Os números deles abaixo foram obtidos com `qtdFlags` = 3, o que cria uma flag falsa sobre
o título; não é uma configuração utilizável.

| Cartão | Versão | Importar | Textos / imagens / linhas / retângulos / ignorados | Avisos | Problemas e conferência |
|---|---|---|---|---|---|
| master real 1 | 1.1 (3 flags) | 5,8 s | 23 / 3 / 11 / 11 / 1 | nenhum | nenhum; publicou |
| master real 2 | 1.1 (3 flags) | 7,3 s | 24 / 7 / 28 / 13 / 1 | nenhum | nenhum; publicou |
| master real 3 | 1.1 (3 flags) | 3,9 s | 21 / 5 / 26 / 11 / 1 | nenhum | nenhum; publicou |
| master real 4 | 1.2 | 4,7 s | 15 / 6 / 24 / 9 / 0 | nenhum | nenhum; publicou |
| master real 5 | 1.2 | 5,1 s | 24 / 9 / 23 / 11 / 0 | nenhum | nenhum; publicou |
| master real 6 | 1.2 | 4,4 s | 18 / 9 / 21 / 11 / 0 | nenhum | nenhum; publicou |

Os rótulos das flags vieram do cartão nos seis. "Sem problemas" não quer dizer fiel: ver as limitações em
`desvios-l4.md`. A prévia da API desenha por cima do cartão o nome de cada flag e o número de cada questão; para
julgar duplicação, olhe o master impresso.

## Capturas

Em `$HOME/.cache/l4-capturas/` (fora do repositório): `10-editar-no-sistema` a `14-publicado` e `master-real-1` a
`master-real-6` (prévias dos desenhos recuperados) e `impresso-real-1` a `impresso-real-6` (o master impresso).
