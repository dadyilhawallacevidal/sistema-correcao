# Research: feature 002

Autoria: decisões D1–D9 são do arquiteto; R1–R14 são do agente, sobre o código em `main` 03cde11.

## R1. Famílias de fonte no editor Angular

**Decisão** (Revisão 1): a API serve `GET /fontes/{arquivo}.ttf` a partir dos mesmos arquivos que o desenhista
usa (localizador comum, lista fechada de 24 nomes), como arquivos estáticos anônimos, antes do roteamento; o
`styles.scss` declara `@font-face` `SC <família>` com `url('/fontes/<arquivo>.ttf')` nas quatro variantes; o
`proxy.conf.json` encaminha `/fontes` no `ng serve`.

**Por quê**: mesmos arquivos (FR-003), sem rede externa, sem binário no repositório, e funciona em
desenvolvimento pelo proxy. Fontes de licença livre (Bitstream Vera/DejaVu; Liberation SIL OFL 1.1).

**Alternativas**: copiar para `wwwroot` no Dockerfile (não vale no desenvolvimento); `@fontsource` (não cobre as
três Liberation e pode divergir); TTF versionado (~8 MB no git).

A lista de famílias do editor está em `ClientApp/src/assets/familias-de-fonte.json` (L3): o vitest confere o editor
contra ela e um teste xunit, no L4, confere `FamiliasDeFonte` lendo o mesmo arquivo. `/fontes` fica fora de
`/api/v1` por ser arquivo estático do mesmo host (desvio consciente da restrição da constituição). A largura de linha no editor continua estimada; a
quebra definitiva é a do servidor.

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
(~10 MB, não medido aqui). Estimativa: 35 a 45 MB descompactados (~5%); as fontes são servidas de onde
estão, sem cópia. Limite SC-007: 80 MB; a medição real é um passo do `quickstart.md`.

## R5. Limpeza branca, escurecimento composto e conferência

- A limpeza é pintada **antes** dos componentes: não apaga o que o usuário desenhou; quem protege as bolhas dos
  componentes é `folga-da-bolha` (1,6R). O disco tem raio **1,6R + 8 pontos** (≈ 0,7 mm de folga de registro).
  `OpcoesLeitura.AnelRaioExterno` é 1,6R: com o alinhamento deslocado em alguns pontos, o anel de marca fora da
  bolha continua dentro do branco.
- Fundo e marca d'água não são tinta para `CaixasDeTinta` nem estrutura para `alinhamento-fraco`.
- `LimiarBranco` 0,45 e `NivelTintaSolida` 128 são absolutos, e os limites individuais não bastam: camadas se
  compõem. Por isso o percentil 5 do cinza da camada composta tem de ser ≥ 153. Consequência: imagem preta a
  0,5 sozinha (cinza 127) é recusada; o máximo de 0,5 vale para imagens claras o bastante. Áreas escuras que
  somem menos de 5% da página passam; a conferência cobre o que afetar as bolhas.
- **Conferência** (corrigido na Revisão 1): com fundo, marca d'água ou `Imagem`, `bolha-nao-detectada` e
  `centro-deslocado` **bloqueiam** a publicação (`AvisoDeLayout.Bloqueante`, decidido em
  `ConferenciaDoDesenho`); sem nenhum deles, continuam só avisos, como na 001. `anel-nao-previsto` (a marca
  pode gerar anéis) continua aviso. `Imagem` fica fora da conferência de anéis, como o logo.
- A referência de alinhamento (`ref.png`) sai do próprio master, então inclui o fundo.

## R6. Master colorido só quando preciso

Hoje o `DesenhistaDeMaster` cria bitmap `Gray8`. `Rgba8888` apenas quando há cor não cinza, `fundo` diferente
de `nenhum`, `marcaDagua` ou `Imagem`; senão nada muda (SC-005). Motor e prévia decodificam para cinza; o PDF
desenha o PNG como está.

## R7. Promoção v1 → v2

Sem migração de dados: o `jsonb` gravado em v1 é promovido na leitura (`EsquemaDoDesenho.Desserializar`),
com os padrões nos campos ausentes (campos v2 presentes são honrados), e regravado em v2 na próxima gravação (`versao_esquema` = 2). Fotos
`desenho.json` de versões publicadas continuam em v1 no armazenamento e são lidas pelo mesmo caminho.
`PUT` aceita 1 ou 2; a resposta é sempre 2. O SPA 0.3.0 em cache que reenviar um documento perderia campos v2:
risco aceito (implantação única de API e SPA).

## R8. Imagens: tabela própria e arquivo em PNG

Tabela `template_imagem` mais o arquivo `…/desenho/imagens/{imagemId:N}.png`. A contagem (20), a lista
(dimensões, bytes) e os 30 megapixels precisam de metadados, e `IArmazenamentoArquivos` não lista.
**Alternativas**: listagem na porta comum (muda todas as implementações); manifesto JSON (sem concorrência).
`imagem_id` é separado de `public_id` para continuar igual ao copiar o desenho entre templates (salvo colisão no destino, quando a cópia gera outro). A regravação em
PNG ≤ 2480 limita a memória e descarta EXIF. A contagem antes de inserir admite corrida de dois envios
simultâneos (21 imagens): aceito.

## R9. Recuperação do conteúdo com OpenCV

Só quando `layout.MasterHash == template.MasterHash`. Sobre o master normalizado (2480 de largura), segmenta-se
em **cinza** e recorta-se do master **colorido**:

1. máscara branca: discos de 1,6R em cada bolha; a região do QR; e **só a tinta que o documento convertido
   imprime**: à esquerda das colunas com `numeracao` (faixa de `max(2,5 passos, 9R)`, sobrando 0,75 passo de
   questão acima e abaixo), só o bloco cinza estreito e os componentes do tamanho de um número (altura até 1,8R,
   largura até 5R): nos masters reais o número fica longe da bolha, numa faixa cinza. Um passo de questão acima
   com `cabecalhoDeLetras`, e a faixa do rótulo de flag não vazio (da bolha para a direita até um vão de 16 px ou duas larguras de rótulo, altura do passo até
   4R). O que o OCR lê nessa faixa (confiança ≥ 80) vira o `rotulo` da flag. O que o conversor desligou fica no
   master e é recuperado;
2. binarização (Otsu);
3. retângulos: contornos de quatro vértices não preenchidos, lados ≥ 40 px, traço ≤ 40 → `Retangulo`; só a
   borda sai, e o interior segue para as etapas seguintes;
4. blocos preenchidos (mais grossos que um traço, ≥ 60% de tinta) saem como `Imagem`, sem OCR; linhas: abertura morfológica; razão ≥ 20:1, espessura ≤ 40 → `Linha`;
5. dilatação horizontal e componentes conexos; descarta ruído < 12 × 12 px;
6. por região, OCR; `Texto` se a confiança média ≥ 80 e sem caractere circular, senão `Imagem` com o recorte;
7. descarta o que violaria `folga-da-bolha`, `regiao-do-qr` ou `fora-da-pagina`; ordena por área; corta em
   `min(150, 200 − componentes da geometria)` e os recortes nas vagas de imagem;
8. o documento final passa por `EsquemaDoDesenho.Ler` (texto truncado a 2000 e 20.000 no total; o que não passa
   é descartado, `conteudo-descartado`).

Fonte estimada: `tamanhoFonte = round(altura_da_linha_px / (300/72) / 0,93)`, limitada a 6..72 e reduzida até a
linha medida caber; a caixa do `Texto` é a região inflada pela margem interna, sem sair da página.

## R10. Síncrono, com prazo e um por vez

A importação continua síncrona (devolve o rascunho). Prazo total de 60 s por `CancellationToken` ligado ao da
requisição; dentro dele, 45 s para o OCR (sobra vira imagem, `ocr-incompleto`) e 50 s para a recuperação
(estourou: só a geometria, `recuperacao-falhou`); estouro na gravação cancela a transação e nada muda. Um
semáforo do processo admite uma importação com recuperação por vez (503 `importacao-em-andamento`); com uma
só instância da API isso basta. No cancelamento o `tesseract` é morto com a árvore
(`Kill(entireProcessTree: true)`) e os temporários apagados em `finally`. Texto reconhecido e `stderr` não vão
para log nem para erro. O proxy tem 60 s: o prazo é o teto, o esperado é ficar abaixo de 45 s.

## R11. "Editar no sistema" e o ciclo da 001

`ConfigurarCartao(Desenho, …)` com as quantidades atuais (senão o template nunca publicado ganharia 0 letras de
código), `Reavaliar` nos rascunhos de layout como o `PUT`, e `DesenhoLayout.Substituir`, num só `SalvarAsync`.
Arquivos de imagem são gravados antes; falha deixa só órfãos. Master, posições e versão publicada não mudam. Se o
template entrar em uso antes de publicar o desenho, a publicada de arquivo continua valendo e o desenho fica só
leitura (avisado na confirmação).

## R12. Upload

`LerUploadAsync` + `LimitesDeUpload("arquivo", 5 MB, 5 MB + 64 KB, 1)` e `[RequestSizeLimit]` igual ao total.
Tipo pela assinatura (só PNG e JPEG); dimensões, EXIF e decodificação por `LogoHelper` (lado ≤ 4000).

## R13. Testes sem o binário

Testes de unidade da segmentação não usam OCR (porta `IReconhecedorDeTexto` falsa). O teste do adaptador real e
o SC-003 rodam só com `tesseract` no PATH (`Assert.Skip` sem ele); o CI instala o pacote.

## R14. Constituição

Nenhuma mudança de princípio. VI é respeitado: "Editar no sistema" não toca master, layout nem posições.
