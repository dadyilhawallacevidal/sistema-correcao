# Tasks: Estilo de texto, fundo, marca d'água e recuperação do master

**Input**: `specs/002-editor-estilo-fundo-importacao/`

**Tests**: obrigatórios (constituição III); o teste de cada comportamento entra na própria tarefa.

**Organização**: por **lote** (um executor por lote; lotes simultâneos não compartilham arquivos). `[USn]` liga
à história; `[P]` = paralelizável dentro do lote. Os arquivos citados em cada tarefa são a sua touch-list.

Abreviações: `T/` = `src/Modulos/Templates/SistemaCorrecao.Templates.`, `TU/` =
`tests/SistemaCorrecao.Testes.Unidade/Templates/`, `TI/` = `tests/SistemaCorrecao.Testes.Integracao/Templates/`,
`C/` = `ClientApp/src/app/`, `F/` = `ClientApp/src/app/features/templates/`, `D/` = `F/desenho/`.

## L0 — Imagem Docker, fontes e infraestrutura de imagens

**Independente**: `dotnet build` sem avisos, testes atuais verdes, `docker build` com as fontes e o OCR.

- [ ] T001 [P] `Dockerfile`: instalar `fonts-dejavu-extra`, `fonts-liberation`, `tesseract-ocr`, `tesseract-ocr-por`; copiar os 24 TTF de research R2 para `wwwroot/fontes/` depois do `COPY` do cliente; falhar o build se faltar arquivo ou `tesseract --list-langs` não listar `por` (FR-024).
- [ ] T002 [P] `.github/workflows/ci.yml`: no job `backend`, instalar os mesmos quatro pacotes antes dos testes.
- [ ] T003 [P] [US2] `src/Comum/Fontes/FontesDejaVu.cs`: `Obter(familia, negrito, italico)` para as 24 variantes, com as pastas do Ubuntu e do Fedora e cache; manter `Obter(negrito)`; teste em `TU/Desenho/FontesDoCartaoTestes.cs` (novo).
- [ ] T004 [US4] `T/Application/Portas/Desenho.cs`: `ImagemDoDesenho`, `ImagensDoDesenho`, `IReconhecedorDeTexto`, `IRecuperadorDeConteudo` e `ConteudoRecuperado` (data-model.md, Portas); os parâmetros `ImagensDoDesenho?` do desenhista entram em T010.
- [ ] T005 [US4] `T/Application/Helpers/ChavesDeTemplateHelper.cs` (chaves de imagem do repositório e da versão) e `T/Application/Helpers/ImagensDoDesenhoHelper.cs` (novo: gravar, ler por `png`/`jpg`, copiar entre templates e para a versão, apagar); testes em `TU/Desenho/ImagensDoDesenhoTestes.cs` com armazenamento falso.

## L1 — Esquema v2, domínio e desenhista (depende de L0)

**Independente**: testes de unidade; a solução compila e os testes atuais passam.

- [ ] T006 [US2] **Antes de mudar o desenhista**: `TU/Desenho/MasterIdenticoTestes.cs` com o SHA-256 dos pixels do master dos três desenhos de referência e de um com textos, gerado pelo código da 0.3.0 (SC-005).
- [ ] T007 [US2] [US3] [US4] `T/Domain/Desenho/DocumentoDesenho.cs` e `Elementos.cs`: tipos e campos de contracts/desenho-v2.md, `FamiliasDeFonte`, `ElementoImagem`, `FundoDaPagina`, `MarcaDagua`, `ImagensReferenciadas()`, `UsaCor()`.
- [ ] T008 [US2] [US3] `T/Domain/Desenho/EsquemaDoDesenho.cs`: ler 1 e 2, promover, gravar sempre 2, faixas e formatos com erro por caminho (opacidade decimal); `T/Domain/Desenho/DesenhoLayout.cs` (`VersaoEsquema` 2); testes em `TU/Desenho/EsquemaDoDesenhoTestes.cs` e `DesenhoLayoutTestes.cs` (US2.2, US2.3, casos de borda de versão); ajustar o que verificava `1` em `TU/` e `TI/DesenhoTestes.cs`, `TI/DesenhoLayoutPersistenciaTestes.cs` (SC-008).
- [ ] T009 [US3] [US4] `T/Domain/Desenho/CaixasDeTinta.cs`, `ValidadorDeDesenho.cs`, `ConferenciaDoDesenho.cs` e `ConversorDeLayout.cs`: caixa de `Imagem`, `fundo-escuro`, `imagem-ausente` (parâmetro opcional com os ids existentes; nulo = nenhum existe), `Imagem` como estrutura e excluída da conferência; o conversor emite v2 e permite omitir moldura e linha; testes em `TU/Desenho/ValidadorDeDesenhoTestes.cs`, `ConferenciaDoDesenhoTestes.cs`, `ConversorDeLayoutTestes.cs` (US3.2, US3.4).
- [ ] T010 [US2] `T/Infra/Desenho/DesenhistaDeMaster.cs` e a assinatura em `T/Application/Portas/Desenho.cs` (`ImagensDoDesenho?` opcional): família, itálico, sublinhado, cor, sublinhado nas caixas de `MedirTextos`, bitmap colorido só quando preciso; testes em `TU/Desenho/DesenhistaDeMasterTestes.cs` (US2.1, US2.4, SC-005).
- [ ] T011 [US3] [US4] `T/Infra/Desenho/DesenhistaDeMaster.cs` e `LogoHelper.cs`: fundo, marca d'água, limpeza branca (bolhas e QR), componente `Imagem` (ausente = caixa vazia), decodificação única por `imagemId`; testes de pixel em `TU/Desenho/DesenhistaDeMasterTestes.cs` (US3.1, US4.1).
- [ ] T012 [US3] `TU/Desenho/CartaoDesenhadoTestes.cs` e `CartaoSintetico.cs`: leitura pelo `OmrReader` dos três desenhos de referência com fundo preto a 0,5 e marca d'água a 0,5, marcados e em branco, com deslocamento; detecção das bolhas a ≤ 2 pontos (US3.3, SC-004).

**Checkpoint**: unidade verde; `dotnet build` sem avisos.

## L2 — API, recuperação, job (depende de L1)

**Independente**: testes de unidade e de integração.

- [ ] T013 [US1] [US4] [US5] `T/Contracts/Desenho.cs`: `ImagemDoDesenhoResponse`, `ImportarDeArquivoRequest`, `recuperarConteudo` em `ImportarDesenhoRequest`, `recuperados` e `avisos` em `DesenhoResponse`, métodos em `IDesenhoService`; `T/Application/Extensions/DomainExtensions/DesenhoExtensions.cs` e `T/Application/Validators/Validators.cs`.
- [ ] T014 [US4] `T/Application/Services/ImagensService.cs` (novo) e sua interface em `T/Contracts/Desenho.cs`: enviar (assinatura, dimensões com EXIF), abrir, apagar com recusa em uso, permissões e auditoria; testes em `TU/Desenho/ImagensServiceTestes.cs` (US4.2, US4.3).
- [ ] T015 [US3] [US4] `T/Application/Services/DesenhoService.cs`: prévia e problemas com as imagens do repositório; renderizar copia as imagens para a versão; copiar desenho copia as imagens; `T/Application/Jobs/RenderizarDesenhoJob.cs` lê as fotos; testes em `TU/Desenho/DesenhoServiceTestes.cs`, `RenderizarDesenhoJobTestes.cs`, `FalsosDoDesenho.cs` (US4.4, US5.2).
- [ ] T016 [P] [US1] `T/Infra/Desenho/Recuperacao/SegmentadorDeMaster.cs`: máscara, retângulos, linhas, regiões, filtros de folga/QR/página e limites (research R9); testes em `TU/Desenho/SegmentadorDeMasterTestes.cs` com master sintético e `TU/Desenho/MasterEnviadoSintetico.cs` (SC-002, casos de borda).
- [ ] T017 [P] [US1] `T/Infra/Desenho/Recuperacao/ReconhecedorTesseract.cs`: processo, TSV, confiança média, tempo limite, ausente → indisponível, configuração `Ocr:Executavel`, temporários apagados; testes em `TU/Desenho/ReconhecedorTesseractTestes.cs` (ausente sempre; real com `Assert.Skip` sem binário) (US1.6).
- [ ] T018 [US1] `T/Infra/Desenho/Recuperacao/RecuperadorDeConteudo.cs`: junta T016 e T017, fonte estimada e caixa do `Texto`, recortes como `Imagem`, orçamento de 45 s e 2 processos, contagem e avisos, qualquer falha vira `recuperacao-falhou`; testes com OCR falso e o caso SC-003 (com binário) em `TU/Desenho/RecuperadorDeConteudoTestes.cs`.
- [ ] T019 [US1] `T/Application/Services/DesenhoService.cs` `ImportarDeArquivoAsync`: versão padrão, master disponível (regra das Clarifications, extraída para `T/Application/Helpers/MasterDaVersaoHelper.cs` e usada também por `T/Application/Services/LayoutService.cs`), versão desenhada restaura a foto e recopia as imagens dela para o repositório, conversão + recuperação, moldura/linha só sem estrutural, quantidades, `ConfigurarCartao` + `Substituir` num só salvar, auditoria; testes em `TU/Desenho/ImportarDeArquivoTestes.cs` (US1.1–US1.4, US1.6, US1.7).
- [ ] T020 [US5] `T/Application/Services/DesenhoService.cs` `ImportarAsync`: `recuperarConteudo` quando a origem não tem desenho e tem master; `master-indisponivel`; testes em `TU/Desenho/DesenhoServiceTestes.cs` (US5.1, US5.3).
- [ ] T021 [US1] [US4] `T/Infra/Controllers/DesenhoController.cs` (4 rotas, `LerUploadAsync` com 5 MB) e `T/Infra/RegistroTemplates.cs` (serviço de imagens, recuperador, reconhecedor, validador novo).
- [ ] T022 [US4] `TI/ImagensDoDesenhoTestes.cs` (novo), `TI/RotasTemplates.cs`, `TI/ApoioDeDesenho.cs`: cada endpoint, cada erro, Operador só lê, unidade não grava, outro cliente 404, auditoria (US4.1–US4.3, FR-022, FR-023).
- [ ] T023 [US1] [US5] `TI/ImportarDeArquivoTestes.cs` (novo): US1.1–US1.4, US1.7, US5.1–US5.3, origem e rascunho intactos quando falha, conflito de revisão; ajustar `TI/DesenhoTestes.cs` onde a importação agora recupera conteúdo.

**Checkpoint**: `dotnet test --solution SistemaCorrecao.slnx` verde, uma suíte por vez.

## L3 — Editor Angular (paralelo a L0–L2, contra os contratos)

**Independente**: `npm test` e `npm run start:mock`.

- [ ] T024 [US2] [US3] [US4] [US1] `F/models/desenho.model.ts` (v2, imagens, `recuperados`, `avisos`, pedidos) e `D/services/desenho.service.ts` + `.spec.ts` (imagens como blob, importar-de-arquivo, `recuperarConteudo`).
- [ ] T025 [US1] [US4] `C/mock/piloto/desenhos.mock.ts`, `problemas-desenho.mock.ts`, `desenho-png.mock.ts`, `index.ts` e `desenhos.mock.spec.ts`: rotas novas, promoção v1→v2, `fundo-escuro`, `imagem-ausente`.
- [ ] T026 [US2] `ClientApp/src/styles/fontes-do-cartao.scss` (novo, `@font-face` de research R1), `ClientApp/src/styles.scss`, `D/utils/primitivas.ts` e `geometria.ts` + specs: família, estilos, cor, sublinhado e fator de largura; conferir que `npm run build` mantém `url('/fontes/…')` sem tentar resolver (se tentar, registrar as fontes por `FontFace` em TypeScript) (US2.1).
- [ ] T027 [US2] [US4] `D/forms/propriedades.form.ts` + `.spec.ts` e `D/components/painel-propriedades/*`: estilo do texto; opacidade e proporção da imagem.
- [ ] T028 [US3] `D/forms/pagina.form.ts` (novo, classe que herda de `FormGroup`) + `.spec.ts` e `D/components/propriedades-pagina/*` (novo): fundo e marca d'água; `D/estado/editor-desenho.ts` e `desenho-novo.ts` + specs (v2, desfazer/refazer da página).
- [ ] T029 [US3] [US4] `D/components/pagina-desenho/*`: fundo, marca d'água, discos brancos e QR na ordem do contrato; componente `Imagem` com redimensionamento proporcional (US3.1, US4.1).
- [ ] T030 [US4] `D/components/envio-de-imagem/*` (novo), `D/components/paleta-componentes/*`, `D/utils/elementos.ts`: enviar, inserir, reutilizar, recusas com mensagem (US4.2).
- [ ] T031 [US1] `F/components/layout-aba/*`, `F/components/editar-no-sistema/*` (novo), `F/pages/template-detalhe/*`: botão, opção "recuperar conteúdo", confirmação de substituição e navegação; testes em `F/pages/templates.pages.spec.ts` (US1.1–US1.4).
- [ ] T032 [US5] [US1] `D/components/partir-de-template/*`, `D/components/avisos-editor/*`, `D/pages/editor-desenho/*`: caixa "recuperar conteúdo", resumo `recuperados` e avisos (US5.1, US1.6).

## L4 — Integração final, documentação e versão (depende de L2 e L3)

- [ ] T033 [US1] `TI/EdicaoDeArquivoDePontaAPontaTestes.cs` (novo), reusando `TI/Desenho/Apoio/CartaoGeradoSintetico.cs`: master sintético → extrair → publicar → editar no sistema → renderizar → publicar → cartões → ler (US1.5).
- [ ] T034 [P] [US1] `ClientApp/e2e/editar-cartao-enviado.e2e.ts` (novo): roteiro de quickstart.md com dados sintéticos.
- [ ] T035 [P] `docs/GUIA-MODULOS-PILOTO.md`: fontes e OCR na imagem, portas novas, imagens órfãs, master colorido, limpeza branca.
- [ ] T036 [P] `CHANGELOG.md`, `Directory.Build.props`, `ClientApp/package.json` e `package-lock.json`: 0.4.0 (FR-025).
- [ ] T037 Executar `quickstart.md` (imagem, tamanho SC-007, tempo SC-006, roteiro manual) e registrar em `specs/002-editor-estilo-fundo-importacao/quickstart-resultado.md`.

## Dependências e paralelismo

```text
L0 ──> L1 ──> L2 ──┐
L3 ────────────────┴──> L4
```

No L0, T001–T003 são `[P]`; T004 antes de T005. No L1, T006 primeiro, depois T007 → T008/T009 → T010 → T011 →
T012. No L2, T016 e T017 são `[P]`; T015, T019 e T020 tocam o mesmo serviço, em sequência.

**MVP**: L0 + L1 + L2 + L3 (US1). Ordem de valor se precisar cortar: US1, US2, US3, US4, US5.
