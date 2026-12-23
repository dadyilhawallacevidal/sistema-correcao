# Research: feature 002

Autoria: decisões D1–D9 são do arquiteto; R1–R14 são do agente, sobre o código em `main` 03cde11.

## R1. Famílias de fonte no editor Angular

**Decisão**: o Dockerfile copia os TTF instalados na imagem final para `wwwroot/fontes/`; o Angular declara
`@font-face` com `font-family` `SC DejaVu Sans` etc., `src: url('/fontes/<arquivo>.ttf'), local('<nome>')`,
nas quatro variantes. O SVG do editor usa esses nomes.

**Por quê**: são os mesmos arquivos que o servidor desenha (FR-003), sem CDN, sem binário no repositório.
Em `ng serve` sem a API servindo `wwwroot`, `local()` usa a fonte do sistema; na falta dela, o fallback
genérico (`sans-serif`, `serif`, `monospace`) e a prévia do servidor continua sendo a referência.

**Alternativas**: `@fontsource/dejavu-*` (não há o mesmo pacote para as três Liberation e os arquivos podem
divergir); TTF versionado em `ClientApp/public` (~8 MB binários no git); rota da API servindo fontes
(`@font-face` não envia o token sem código extra). A pasta `fontes/` é arquivo estático público: fontes de
licença livre (Bitstream Vera/DejaVu; Liberation SIL OFL 1.1), sem dado do cliente.

A largura de linha no editor continua estimada (`larguraEstimada`), com fator próprio para as famílias
monoespaçadas e para negrito; a quebra definitiva é a do servidor.

## R2. Arquivos de fonte

As variantes itálicas da DejaVu **não** estão em `fonts-dejavu-core` (só regular e negrito): são do pacote
`fonts-dejavu-extra`. `fonts-liberation` traz as quatro variantes das três famílias.

| Família | Arquivos (`.ttf`) |
|---|---|
| DejaVu Sans | `DejaVuSans`, `-Bold`, `-Oblique`, `-BoldOblique` |
| DejaVu Serif | `DejaVuSerif`, `-Bold`, `-Italic`, `-BoldItalic` |
| DejaVu Sans Mono | `DejaVuSansMono`, `-Bold`, `-Oblique`, `-BoldOblique` |
| Liberation Sans | `LiberationSans-Regular`, `-Bold`, `-Italic`, `-BoldItalic` |
| Liberation Serif | `LiberationSerif-Regular`, `-Bold`, `-Italic`, `-BoldItalic` |
| Liberation Mono | `LiberationMono-Regular`, `-Bold`, `-Italic`, `-BoldItalic` |

Nada de itálico ou negrito sintético: arquivo ausente é erro (`FileNotFoundException`), como hoje.
`FontesDejaVu` (incluído por link em Templates e Avaliacoes) ganha `Obter(familia, negrito, italico)`; a
assinatura `Obter(negrito)` continua, para o gerador de PDF não mudar. Pastas procuradas também no Fedora
(`dejavu-serif-fonts`, `dejavu-sans-mono-fonts`, `liberation-*-fonts`). O CI (`ci.yml`) instala os pacotes.
Sublinhado: linha desenhada com `SKFontMetrics.UnderlinePosition`/`UnderlineThickness` (ou 6% do corpo).

## R3. A imagem base é Ubuntu, não Debian

As tags `10.0` das imagens .NET são **Ubuntu 24.04 (noble)** (mudança de compatibilidade do .NET 10, "default
images use Ubuntu"; o Dockerfile atual já usa nomes `t64`). `tesseract-ocr` e `tesseract-ocr-por` existem no
noble (Tesseract 5, Apache 2.0), arquitetura amd64.

**Decisão**: chamar o binário por processo, sem pacote NuGet: `tesseract <png> stdout -l por --psm 6 tsv`,
com `ArgumentList` (sem shell), arquivo temporário apagado, `OMP_THREAD_LIMIT=1`, limite de 10 s por região,
45 s no total e no máximo 2 processos por importação. Binário ausente (`Win32Exception` ao iniciar) →
`ocr-indisponivel`. Caminho configurável: `Ocr:Executavel` (padrão `tesseract`).

**Alternativas**: pacote NuGet `Tesseract` (bibliotecas nativas para Linux mal mantidas); serviço externo de
OCR (envia o cartão a terceiro); só imagens (não atende o pedido). Constituição VII: dependência de sistema
com licença permissiva, justificada aqui.

## R4. Impacto no tamanho da imagem

Base `aspnet:10.0` local: 341 MB; imagem 0.3.0: 806 MB. Tamanhos instalados publicados para o noble:
`libtesseract5` 3,2 MB, leptonica 2,7 MB, `tesseract-ocr-por` 2,0 MB, `tesseract-ocr-eng` 4,0 MB,
`fonts-liberation` 4,3 MB, `fonts-dejavu-extra` 6,7 MB. `tesseract-ocr` ainda traz `tesseract-ocr-osd`
(~10 MB, não medido aqui). Estimativa: 35 a 45 MB descompactados (~5%), mais a cópia das fontes em `wwwroot`
(~10 MB). Limite SC-007: 80 MB; a medição real é um passo do `quickstart.md`.

## R5. Limpeza branca sob as bolhas, `CaixasDeTinta` e conferência

- A limpeza é pintada **antes** dos componentes: não apaga nada que o usuário desenhou; quem protege as
  bolhas dos componentes continua sendo `folga-da-bolha` (1,6 raio), o mesmo raio do disco. Fundo e marca
  d'água não são tinta para `CaixasDeTinta`, portanto não entram em `folga-da-bolha`, `fora-da-pagina`,
  `regiao-do-qr` nem `perto-da-margem`, e não contam como estrutura para `alinhamento-fraco`.
- O raio 1,6R coincide com `OpcoesLeitura.AnelRaioExterno`: nem o disco medido (0,70R) nem o anel de marca
  fora da bolha (1,0R..1,6R) veem o fundo. O disco é `IsAntialias = true`, centro `(x+½, y+½)`, como o anel.
- `LimiarBranco` 0,45 e `NivelTintaSolida` 128 são absolutos: preto a 0,5 de opacidade dá cinza 127, que o
  motor conta como tinta. Fora do disco isso não entra na medida; o teste SC-004 usa esse pior caso.
- Numa digitalização deslocada em poucos pontos, o anel pode pegar fundo; a comparação do anel é relativa
  entre alternativas. Coberto pelos testes com deslocamento.
- `ConferenciaDoDesenho`: fundo e marca d'água podem gerar anéis detectados (`anel-nao-previsto`, só aviso).
  `Imagem` entra, como `Logo`, nas áreas excluídas da conferência. Severidades dos avisos não mudam.
- A referência de alinhamento (`ref.png`) sai do próprio master, então inclui o fundo.

## R6. Master colorido só quando preciso

Hoje o `DesenhistaDeMaster` cria bitmap `Gray8`. `Rgba8888` apenas quando há cor não cinza, `fundo` diferente
de `nenhum`, `marcaDagua` ou `Imagem`; senão nada muda (SC-005). Motor e prévia decodificam para cinza; o PDF
desenha o PNG como está.

## R7. Promoção v1 → v2

Sem migração de dados: o `jsonb` gravado em v1 é promovido na leitura (`EsquemaDoDesenho.Desserializar`),
com os padrões nos campos ausentes, e regravado em v2 na próxima gravação (`versao_esquema` = 2). Fotos
`desenho.json` de versões publicadas continuam em v1 no armazenamento e são lidas pelo mesmo caminho.
`PUT` aceita 1 ou 2; a resposta é sempre 2. O SPA 0.3.0 em cache que reenviar um documento perderia campos v2:
risco aceito (implantação única de API e SPA).

## R8. Armazenamento das imagens sem tabela nova

`clientes/{c}/templates/{t}/desenho/imagens/{imagemId:N}.{png|jpg}`; `imagemId` é um GUID do servidor; a
leitura tenta as duas extensões (como os logos); largura e altura saem do conteúdo. Não há migração, contagem
nem listagem: nenhum requisito pede. Órfãos ficam, como os demais arquivos hoje. Alternativa (tabela
`template_imagem`) recusada pela constituição VII. Isolamento: a chave inclui o cliente e o template é
resolvido pelo `AcessoTemplates` antes.

## R9. Recuperação do conteúdo com OpenCV

Sobre o master normalizado (2480 de largura), em cinza:

1. máscara branca: discos de 1,6R em cada bolha; caixa de cada grupo (grade-coluna, quadro, código) expandida
   por 1 passo, e à esquerda por `max(passo, 5R)` (o número da questão vai até `cx − 4,9R`); caixas de rótulo
   de flag até `larguraRotulo`; região do QR;
2. binarização (Otsu);
3. retângulos: contornos de quatro vértices não preenchidos, lados ≥ 40 px, traço ≤ 40 → `Retangulo`; só a
   borda sai da imagem, e o que estiver dentro é segmentado nas etapas seguintes (caixas de instruções);
4. linhas: abertura morfológica horizontal e vertical; razão ≥ 20:1, espessura ≤ 40 → `Linha`; saem da imagem;
5. dilatação horizontal (≈ 1 espaço de palavra) e componentes conexos; descarta ruído < 12 × 12 px;
6. por região, OCR; `Texto` se a confiança média das palavras ≥ 80 e não houver caractere circular, senão
   `Imagem` com o recorte (PNG, da imagem mascarada);
7. descarta o que violaria `folga-da-bolha`, `regiao-do-qr` ou `fora-da-pagina`; ordena por área e corta em
   `min(150, 200 − componentes da geometria)`.

Fonte estimada: `tamanhoFonte = round(altura_da_linha_px / (300/72) / 0,93)`, limitada a 6..72 e reduzida até a
linha medida caber; a caixa do `Texto` é a região inflada pela margem interna (24 pontos), sem sair da página.

## R10. Síncrono, sem job

A importação é síncrona (contrato de D6: devolve o rascunho), com orçamento de 45 s, abaixo do tempo limite de
60 s do proxy. Um job exigiria estado intermediário no desenho e tela de acompanhamento; fica para depois se o
SC-006 falhar.

## R11. "Editar no sistema" e o ciclo da 001

Usa `ConfigurarCartao(Desenho, …)` passando as quantidades atuais (senão o template nunca publicado ganharia 0
letras de código) e `DesenhoLayout.Substituir` no mesmo `SalvarAsync`. Os arquivos de imagem são gravados antes;
falha na gravação deixa só órfãos. Nada do master, das posições ou das versões muda.

## R12. Upload

`LerUploadAsync` + `LimitesDeUpload("arquivo", 5 MB, 5 MB + 64 KB, 1)`, como o master. Tipo pelo conteúdo
(assinatura PNG ou JPEG), dimensões e EXIF por `LogoHelper.Dimensoes`/`Decodificar` (lado ≤ 4000).

## R13. Testes sem o binário

Testes de unidade da segmentação não usam OCR (porta `IReconhecedorDeTexto` falsa). O teste do adaptador real e
o SC-003 rodam só com `tesseract` no PATH (`Assert.Skip` sem ele); o CI instala o pacote.

## R14. Constituição

Nenhuma mudança de princípio. VI é respeitado: "Editar no sistema" não toca master, layout nem posições.
