# Tasks: Estilo de texto, fundo, marca d'água e recuperação do master

**Input**: `specs/002-editor-estilo-fundo-importacao/` (inclui a Revisão 1 do spec)

**Tests**: obrigatórios (constituição III); o teste de cada comportamento entra na própria tarefa.

**Organização**: por **lote** (um executor por lote; lotes simultâneos não compartilham arquivos). `[USn]` liga
à história; `[P]` = paralelizável dentro do lote. Os arquivos citados em cada tarefa são a sua touch-list.

Abreviações: `T/` = `src/Modulos/Templates/SistemaCorrecao.Templates.`, `TU/` =
`tests/SistemaCorrecao.Testes.Unidade/Templates/`, `TI/` = `tests/SistemaCorrecao.Testes.Integracao/Templates/`,
`C/` = `ClientApp/src/app/`, `F/` = `ClientApp/src/app/features/templates/`, `D/` = `F/desenho/`.

## L0 — Imagem Docker, fontes e infraestrutura de imagens

**Independente**: `dotnet build SistemaCorrecao.slnx` sem avisos, testes atuais verdes, `docker build`.

- [ ] T001 [P] `Dockerfile`: instalar `fonts-dejavu-extra`, `fonts-liberation`, `tesseract-ocr`, `tesseract-ocr-por`; falhar o build se faltar um dos 24 TTF de research R2 ou se `tesseract --list-langs` não listar `por` (FR-024).
- [x] T002 [P] `.github/workflows/ci.yml`: no job `backend`, instalar os mesmos quatro pacotes antes dos testes.
- [x] T003 [P] [US2] `src/Comum/Fontes/FontesDejaVu.cs`: `Obter(familia, negrito, italico)` e o caminho do arquivo das 24 variantes (lista fechada de nomes), pastas do Ubuntu e do Fedora, cache; manter `Obter(negrito)`; teste em `TU/Desenho/FontesDoCartaoTestes.cs` (novo);
- [x] T004 [US2] Depende de T003. `src/SistemaCorrecao.Api/Inicializacao/FontesDoCartao.cs` (novo), `src/SistemaCorrecao.Api/Program.cs` e `src/SistemaCorrecao.Api/SistemaCorrecao.Api.csproj` (link de `FontesDejaVu.cs`): `GET /fontes/{arquivo}.ttf` como arquivos estáticos anônimos, só os 24 nomes; teste em `tests/SistemaCorrecao.Testes.Integracao/FontesTestes.cs` (novo), com 404 para outro nome e para `..` (FR-003).
- [x] T005 [US4] `T/Application/Portas/Desenho.cs`: `ImagemDoDesenho`, `ImagensDoDesenho`, `IReconhecedorDeTexto`, `IRecuperadorDeConteudo`, `ConteudoRecuperado` (data-model.md, Portas).
- [x] T006 [US4] `T/Domain/ImagemDeTemplate.cs` (novo), `T/Domain/Repositorios.cs`, `T/Infra/Persistencia/Configuracoes.cs` e `Repositorios.cs`, `T/Infra/RegistroTemplates.cs` e a migração `Templates_ImagensDoDesenho` em `src/SistemaCorrecao.Infra.Dados/Migracoes/`; testes em `TI/ImagemDeTemplatePersistenciaTestes.cs` (novo): unicidade, filtro de cliente.
- [x] T007 [US4] `T/Application/Helpers/ChavesDeTemplateHelper.cs` e `ImagensDoDesenhoHelper.cs` (novo): gravar, ler, copiar entre templates (mantém o `imagemId`; se já existe no destino, gera outro) e para a versão, apagar; testes em `TU/Desenho/ImagensDoDesenhoTestes.cs` com armazenamento falso.

## L1 — Esquema v2, domínio e desenhista (depende de L0)

**Independente**: testes de unidade. **Checkpoint com `dotnet build SistemaCorrecao.slnx`** (todos os projetos).

- [x] T008 [US2] **Antes de mudar o desenhista**: `TU/Desenho/MasterIdenticoTestes.cs` (novo), `TU/Desenho/DesenhosDeTeste.cs` (`referencia-basico`, `referencia-grade-dupla`, `referencia-flags-codigo`, dos fixtures da 001) e `TU/Desenho/hash-no-conteiner.sh` (novo; roda o teste em `mcr.microsoft.com/dotnet/sdk:10.0` com os pacotes de T001): SHA-256 dos pixels gerado pelo código da 0.3.0; fora do contêiner (sem `SC_AMBIENTE_IMAGEM=1`) o teste é pulado; passo do contêiner em `.github/workflows/ci.yml` (SC-005). [FR-005]
- [x] T009 [US2] [US3] [US4] `T/Domain/Desenho/DocumentoDesenho.cs` e `Elementos.cs`: tipos de contracts/desenho-v2.md, `FamiliasDeFonte`, `ElementoImagem`, `FundoDaPagina`, `MarcaDagua`, `ImagensReferenciadas()`, `UsaCor()`, `ExigeConferenciaBloqueante()`. [FR-002, FR-006, FR-009]
- [x] T010 [US2] [US3] `T/Domain/Desenho/EsquemaDoDesenho.cs` e `DesenhoLayout.cs`: ler 1 e 2, honrar campos v2 em documento 1, gravar 2, faixas e formatos por caminho; testes em `TU/Desenho/EsquemaDoDesenhoTestes.cs` e `DesenhoLayoutTestes.cs`; ajustar o que verificava `1` em `TU/`, `TI/DesenhoTestes.cs` e `TI/DesenhoLayoutPersistenciaTestes.cs` (US2.2, US2.4, SC-008). [FR-001, FR-002]
- [x] T011 [US3] [US4] `T/Domain/Desenho/CaixasDeTinta.cs`, `ValidadorDeDesenho.cs` e `ConversorDeLayout.cs`: caixa de `Imagem`; `fundo-escuro` (cor e medida recebida), `imagem-ausente` e `imagens-excessivas` (dimensões recebidas; parâmetros opcionais); texto de luminância > 0,85 fora da tinta e do alinhamento; conversor emite v2 e permite omitir moldura e linha; testes em `TU/Desenho/ValidadorDeDesenhoTestes.cs` e `ConversorDeLayoutTestes.cs` (US2.3, US3.2, US4.4). [FR-004, FR-008, FR-009, FR-011, FR-028, FR-033]
- [x] T012 [US3] `T/Domain/Desenho/ConferenciaDoDesenho.cs`, `T/Domain/VersaoLayout.cs`, `src/SistemaCorrecao.Compartilhado/Erros/Erros.cs` e a chamada em `T/Application/Services/LayoutService.cs`: `AvisoDeLayout.Bloqueante`, `Bloqueios`, `ExigirSemBloqueios()`, `Erro.ConferenciaReprovada`; `Imagem` excluída da conferência e contada como estrutura; testes em `TU/Desenho/ConferenciaDoDesenhoTestes.cs` e `TU/VersaoLayoutTestes.cs` (US3.5, FR-026).
- [ ] T013 [US2] `T/Infra/Desenho/DesenhistaDeMaster.cs`, `T/Application/Portas/Desenho.cs` (`ImagensDoDesenho?` opcional) e `TI/DesenhoJobEPublicacaoTestes.cs` (`DesenhistaQueFalhaUmaVez`): família, itálico, sublinhado, cor, sublinhado em `MedirTextos`, bitmap colorido só quando preciso; testes em `TU/Desenho/DesenhistaDeMasterTestes.cs` (US2.1, US2.5, SC-005). [FR-002, FR-004, FR-005]
- [ ] T014 [US3] [US4] `T/Infra/Desenho/DesenhistaDeMaster.cs`, `LogoHelper.cs`, `T/Application/Portas/Desenho.cs` (`MedirFundo`) e `TI/DesenhoJobEPublicacaoTestes.cs`: fundo, marca d'água, medida do percentil 5, discos 1,6R + 8 e QR, componente `Imagem` reduzido à caixa, decodificação única; testes de pixel em `TU/Desenho/DesenhistaDeMasterTestes.cs`: preto 0,5 sobre preto 0,5 é recusado, preto 0,2 com marca a 0,24 é aceito, pior caso de 30 MP (US3.1, US3.4, US4.1, US4.4). [FR-006, FR-007, FR-009, FR-027, FR-028]
- [ ] T015 [US3] `TU/Desenho/CartaoDesenhadoTestes.cs` e `CartaoSintetico.cs`: os três desenhos de referência com o fundo composto escuro aceito (imagem preta a 0,2 e marca preta a 0,24), cartão marcado e em branco, deslocamento de ±4 pontos e rotação de 1°, pelo `OmrReader`: tudo correto, **zero** questão em revisão e zero `ForaDaBolha`; bolhas detectadas a ≤ 2 pontos no master (US3.3, SC-004).

**Checkpoint**: unidade verde; `dotnet build SistemaCorrecao.slnx` sem avisos.

## L2 — API, recuperação, job (depende de L1)

**Independente**: testes de unidade e de integração.

- [ ] T016 [US1] [US4] [US5] `T/Contracts/Desenho.cs` e `Layouts.cs` (`bloqueante` no aviso), `T/Application/Extensions/DomainExtensions/DesenhoExtensions.cs` e `VersaoLayoutExtensions.cs`, `T/Application/Validators/Validators.cs`: `ImagemDoDesenhoResponse`, `ImportarDeArquivoRequest`, `recuperarConteudo`, `recuperados`, `avisos`, métodos de serviço.
- [ ] T017 [US4] `T/Application/Services/ImagensService.cs` (novo), sua interface em `T/Contracts/Desenho.cs` e `Erros.cs` (`LimiteImagens`): listar, enviar (assinatura PNG/JPEG, EXIF, lado ≤ 2480, PNG, máximo 20), abrir, apagar só não referenciada, permissões, auditoria; testes em `TU/Desenho/ImagensServiceTestes.cs`, com recusa de GIF, WEBP e BMP e saída sem EXIF (US4.2, US4.3, US4.4, US4.5). [FR-010, FR-028]
- [ ] T018 [US3] [US4] `T/Application/Services/DesenhoService.cs` e `T/Application/Jobs/RenderizarDesenhoJob.cs`: prévia e problemas com imagens e medida do fundo; renderizar e copiar desenho copiam as imagens; testes em `TU/Desenho/DesenhoServiceTestes.cs`, `RenderizarDesenhoJobTestes.cs` e `FalsosDoDesenho.cs` (US3.6, US4.6, US5.2). [FR-011, FR-012, FR-017]
- [ ] T019 [US3] `T/Application/Services/LayoutService.cs`: publicar recusa com `conferencia-reprovada`, prioridade para `alinhamento-fraco`, resposta com `bloqueante` e `bloqueios`; testes em `TU/Desenho/PublicacaoDoDesenhoTestes.cs` (US3.5).
- [ ] T020 [P] [US1] `T/Infra/Desenho/Recuperacao/SegmentadorDeMaster.cs`: research R9 passos 1–5 e 7 — cinza para segmentar, recorte do colorido, máscara só do que o documento imprime; testes em `TU/Desenho/SegmentadorDeMasterTestes.cs` e `MasterEnviadoSintetico.cs` (novo), incluindo logo colorido e conversão sem numeração/rótulos (o conteúdo é recuperado) (SC-002). [FR-018, FR-019]
- [ ] T021 [P] [US1] `T/Infra/Desenho/Recuperacao/ReconhecedorTesseract.cs` (novo): processo, TSV, confiança, ausente → indisponível, `Ocr:Executavel`, árvore morta no cancelamento, temporários em `finally`; testes em `TU/Desenho/ReconhecedorTesseractTestes.cs` (novo): ausente; executável falso lento (processo morto e temporário apagado); executável falso que escreve em `stderr` e texto sentinela que não aparecem em log nem em exceção; real com `Assert.Skip` sem binário (US1.6, FR-031). [FR-020]
- [ ] T022 [US1] `T/Infra/Desenho/Recuperacao/RecuperadorDeConteudo.cs` (novo): fonte estimada, recortes, 45 s de OCR, 2 processos, vagas de imagem (ficam os maiores), saída conferida por `EsquemaDoDesenho.Ler` (truncar, descartar), avisos; testes em `TU/Desenho/RecuperadorDeConteudoTestes.cs` (novo): 150 regiões, OCR falso lento, textos gigantes e o caso SC-003 com binário (FR-018, FR-019, FR-031).
- [ ] T023 [US1] `T/Application/Services/DesenhoService.cs` (`ImportarDeArquivoAsync`), `T/Application/Helpers/MasterDaVersaoHelper.cs` (novo), `Erros.cs` (`ImportacaoEmAndamento`, `CodigoDeficienciaInvalido`): semáforo e prazo de 60 s, versão padrão, `MasterHash`, restauração da foto, vagas descontando os recortes do desenho substituído, linhas antigas removidas no mesmo `SalvarAsync` e arquivos apagados só após o commit (teste: salvar falha → nada apagado), restauração acima de 20 mantém as maiores com `limite-imagens`, semáforo singleton do processo em `T/Application/Services/SemaforoDeImportacao.cs` (novo; `DesenhoService` é scoped), moldura e linha, quantidades, `Reavaliar`, um só salvar, auditoria; testes em `TU/Desenho/ImportarDeArquivoTestes.cs` (US1.1–US1.4, US1.6–US1.9, FR-032). [FR-013, FR-014, FR-015, FR-016, FR-021]
- [ ] T024 [US5] `T/Application/Services/DesenhoService.cs` (`ImportarAsync`): `recuperarConteudo` com as mesmas regras (`MasterHash`, semáforo, moldura e linha), imagem ausente na origem removida com aviso; recortes substituídos liberados pela mesma regra de T023 (mesma transação, arquivos após o commit; teste de falha ao salvar sem apagar nada); cópia acima de 20 mantém as maiores com `limite-imagens`; `imagemId` já existente no destino gera um novo e reescreve as referências; testes em `TU/Desenho/DesenhoServiceTestes.cs` (US5.1, US5.3). [FR-017]
- [ ] T025 [US1] [US4] `T/Infra/Controllers/DesenhoController.cs` (5 rotas; `{imagemId:guid}`; `[RequestSizeLimit(5 MB + 64 KB)]`; `LerUploadAsync` com 5 MB) e `T/Infra/RegistroTemplates.cs` (`SemaforoDeImportacao` como **singleton**).
- [ ] T026 [US4] `TI/ImagensDoDesenhoTestes.cs` (novo), `TI/RotasTemplates.cs`, `TI/ApoioDeDesenho.cs`: cada endpoint e erro (inclusive 413 e `limite-imagens`), Operador só lê, unidade não grava, outro cliente 404, auditoria (US4.1–US4.5, FR-022, FR-023).
- [ ] T027 [US1] [US3] [US5] `TI/ImportarDeArquivoTestes.cs` (novo), `TI/DesenhoTestes.cs`, `TI/DesenhoJobEPublicacaoTestes.cs`: US1.1–US1.4, US1.7–US1.9, US5.1–US5.3, rollback, conflito, `master-diferente`, 400 `codigo-deficiencia-invalido`, publicação 409 `conferencia-reprovada` (US3.5).

**Checkpoint**: `dotnet test --solution SistemaCorrecao.slnx` verde, uma suíte por vez.

## L3 — Editor Angular (paralelo a L0–L2, contra os contratos)

**Independente**: `npm test`, `npm run build` (sem rede externa) e `npm run start:mock`.

- [ ] T028 [US1] [US4] `F/models/desenho.model.ts`, `F/models/templates.model.ts`, `D/services/desenho.service.ts` + `.spec.ts` (imagens: listar, enviar, apagar, blob; importar-de-arquivo) e `ClientApp/proxy.conf.json` (`/fontes`).
- [ ] T029 [US1] [US4] `C/mock/piloto/desenhos.mock.ts`, `templates.mock.ts`, `problemas-desenho.mock.ts`, `desenho-png.mock.ts`, `index.ts` e `desenhos.mock.spec.ts`: rotas novas, promoção v1→v2, problemas novos, aviso `bloqueante` e `conferencia-reprovada`, `limite-imagens`.
- [ ] T030 [US2] `ClientApp/src/styles.scss` (`@font-face` com `url('/fontes/…')`), `D/utils/primitivas.ts` e `geometria.ts` + specs (família, estilos, cor, sublinhado, fator de largura); criar `ClientApp/src/assets/familias-de-fonte.json` (novo), importado pelo editor (`resolveJsonModule` em `ClientApp/tsconfig.json`), com vitest que confere a lista do editor com ele; se o build tentar resolver `/fontes`, registrar por `FontFace` em TypeScript (US2.1, FR-003).
- [ ] T031 [US2] [US4] `D/forms/propriedades.form.ts` + `.spec.ts` e `D/components/painel-propriedades/*`: estilo do texto; opacidade e proporção da imagem. [FR-002, FR-009]
- [ ] T032 [US4] `D/components/envio-de-imagem/*` (novo, um só para componente, fundo e marca), `D/components/imagens-do-template/*` (novo: listar, reutilizar, apagar não usadas), `D/components/paleta-componentes/*`, `D/utils/elementos.ts`: recusas com mensagem (US4.2, US4.5). [FR-029]
- [ ] T033 [US3] Depende de T032. `D/forms/pagina.form.ts` (novo, herda de `FormGroup`) + `.spec.ts` e `D/components/propriedades-pagina/*` (novo): fundo e marca d'água, usando o envio e o painel de T032 (US3.1, US3.2). [FR-006]
- [ ] T034 [US3] [US4] `D/components/pagina-desenho/*`, `D/utils/geometria.ts` e `primitivas.ts` + specs: `Imagem` com tratamento próprio em todo `switch` (nunca no default de grupo de bolhas), fundo, marca, discos 1,6R + 8 e QR na ordem do contrato, redimensionamento proporcional (US4.1).
- [ ] T035 [US3] [US4] `D/estado/editor-desenho.ts` e `desenho-novo.ts` + specs: v2; `fundo` e `marcaDagua` por `aplicar`; envio fora do histórico; URLs `blob:` mantidas até sair; refazer imagem apagada mostra `imagem-ausente` (FR-030).
- [ ] T036 [US3] `F/utils/avisos.ts`, `F/components/versoes-layout/*`, `F/components/previa-layout/*`, `D/components/avisos-editor/*` + specs: aviso bloqueante desabilita "Publicar" com o motivo (US3.5).
- [ ] T037 [US1] `F/components/layout-aba/*`, `F/components/editar-no-sistema/*` (novo), `F/pages/template-detalhe/*`, `F/pages/templates.pages.spec.ts`: botão, "recuperar conteúdo", confirmação com o texto de US1.4 (em uso, "o desenho pode ser salvo e copiado, mas não gera versão"), 503 tratado, no máximo 2 cliques até o editor (US1.1–US1.4, US1.9, SC-001).
- [ ] T038 [US5] [US1] `D/components/partir-de-template/*`, `D/pages/editor-desenho/*`: caixa "recuperar conteúdo", resumo `recuperados` e avisos (US5.1, US1.6, US1.8).

## L4 — Integração final, documentação e versão (depende de L2 e L3)

- [ ] T039 [US1] `TI/EdicaoDeArquivoDePontaAPontaTestes.cs` (novo), reusando `TI/Desenho/Apoio/CartaoGeradoSintetico.cs`: master sintético → extrair → publicar → editar no sistema → renderizar → publicar → cartões → ler; a medida de SC-006 com `referencia-grade-dupla`; e `TU/Desenho/FamiliasDeFonteTestes.cs` (novo), que lê `ClientApp/src/assets/familias-de-fonte.json` pelo caminho do repositório e compara com `FamiliasDeFonte` e com a lista de `FontesDejaVu` (US1.5).
- [ ] T040 [P] [US1] `ClientApp/e2e/editar-cartao-enviado.e2e.ts` (novo): roteiro do quickstart com dados sintéticos.
- [ ] T041 [P] `docs/GUIA-MODULOS-PILOTO.md`: fontes e rota `/fontes`, OCR, tabela de imagens, portas, limites, conferência bloqueante, limpeza branca; o desvio de `/fontes` fora de `/api/v1`; e que o fundo deve ser claro (imagens pretas com as opacidades padrão, fundo 0,3 e marca 0,15, são recusadas).
- [ ] T042 [P] `CHANGELOG.md`, `Directory.Build.props`, `ClientApp/package.json` e `package-lock.json`: 0.4.0 (FR-025).
- [ ] T043 Executar `quickstart.md` (imagem, SC-007, SC-005, roteiro manual) e registrar em `specs/002-editor-estilo-fundo-importacao/quickstart-resultado.md`.

## Dependências e paralelismo

```text
L0 ──> L1 ──> L2 ──┐
L3 ────────────────┴──> L4
```

L0: T001–T003 `[P]`; T003 → T004; T005 → T006 → T007. L1: T008 primeiro; T009 → T010 → T011 → T012 → T013 →
T014 → T015. L2: T016 → T017 → T018 → T019; T020 e T021 `[P]` → T022 → T023 → T024 → T025 → T026 → T027.
L3: T028 → T029 → T030 → T031 → T032 → T033 → T034 → T035 → T036 → T037 → T038.

**MVP**: L0 + L1 + L2 + L3 (US1). Ordem de valor: US1, US2, US3, US4, US5.
