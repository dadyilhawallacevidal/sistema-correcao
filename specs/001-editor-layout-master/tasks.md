# Tasks: Editor de layout master

**Input**: `specs/001-editor-layout-master/` (spec.md, plan.md, research.md, data-model.md, contracts/)

**Tests**: obrigatórios (constituição III). O teste de cada comportamento entra na própria tarefa.

**Organização**: por **lote** (um executor por lote; lotes simultâneos não compartilham arquivos). A marca
`[USn]` liga a tarefa à história; `US1.4` é o cenário de aceite 4 da história 1 no `spec.md`. `[P]` =
paralelizável dentro do lote (arquivos diferentes e sem dependência pendente).

Abreviações: `T/` = `src/Modulos/Templates/SistemaCorrecao.Templates.`, `TU/` =
`tests/SistemaCorrecao.Testes.Unidade/Templates/`, `TI/` = `tests/SistemaCorrecao.Testes.Integracao/Templates/`,
`C/` = `ClientApp/src/app/`, `F/` = `ClientApp/src/app/features/templates/`.

## L0 — Motor 0.3.0 (repositório OMR-Engine; depois o submódulo)

**Meta**: obter a referência de alinhamento e os anéis de um master sem extrair (research R4).

- [ ] T001 [US1] Em `src/OmrEngine/Layouts/ExtratorLayout.cs` do repositório do motor, criar `public byte[] GerarReferencia(Stream master)` e `public IReadOnlyList<CirculoDetectado> DetectarBolhas(Stream master)`, reusando `ExtratorLayoutCirculos.Normalizar`, `GerarReferenciaPng` e `DetectarCirculosDetalhados`, com XML doc. Não mudar o comportamento de `Extrair`.
- [ ] T002 [US2] Testes em `tests/OmrEngine.Tests/ExtratorLayoutTests.cs` e `ApiPublicaTests.cs`: `GerarReferencia` devolve os mesmos bytes que `Extrair(...).Layout.ReferenciaPng` para o mesmo master; `DetectarBolhas` devolve os anéis de um master sintético inclusive quando o agrupamento de `Extrair` falharia (base de US1.4 e US2.5).
- [ ] T003 Versão 0.3.0 (`<Version>` dos dois csproj, `MinVerMinimumMajorMinor` 0.3 em `Directory.Build.props`, `README.md`), build e testes do motor, publicar a branch e a tag `v0.3.0` no OMR-Engine.
- [ ] T004 [US1] No `sistema`, apontar `externos/omr-engine` para o commit publicado e conferir `dotnet build SistemaCorrecao.slnx`.

## L1 — Domínio, desenho do master e persistência

**Meta**: do documento saem master, geometria, posições e problemas, sem API. **Independente**: testes de
unidade e o teste da migração. Ao fim, a solução compila e os testes atuais passam.

- [x] T005 Preparar projetos: mover `FontesDejaVu.cs` de `src/Modulos/Avaliacoes/SistemaCorrecao.Avaliacoes.Infra/Documentos/` para `src/Comum/Fontes/FontesDejaVu.cs`, incluí-lo por `<Compile Link>` em `SistemaCorrecao.Avaliacoes.Infra.csproj` e `T/Infra/SistemaCorrecao.Templates.Infra.csproj`; no segundo, `PackageReference SkiaSharp` e `ProjectReference` para `Tenancy.Contracts` (research R3, R12); registrar em `GeradorDeDocumentosPdf.cs` o `using` do novo namespace de `FontesDejaVu`. Em `tests/SistemaCorrecao.Testes.Unidade/SistemaCorrecao.Testes.Unidade.csproj`, `PackageReference` de `OpenCvSharp4.official.runtime.linux-x64` e `OpenCvSharp4.runtime.win`, cada um no `ItemGroup` condicionado ao sistema, como em `SistemaCorrecao.Api.csproj` (sem isso T017 e T018 não carregam o OpenCV).
- [x] T006 `T/Domain/Enums.cs`: `OrigemDoMaster { Arquivo, Desenho }` e `OrigemLayout.Desenho` (data-model.md, Enums).
- [x] T007 [US5] `T/Domain/PerfilDeVersao.cs`: tabela e `PerfilEfetivo` de data-model.md `PerfilDeVersao`; `TU/PerfilDeVersaoTestes.cs` compara cada versão com `OpcoesAgrupamento.ParaVersao` e cobre os nomes `flag{i}` a partir da primeira posição sem nome (na 1.1, `flag3`, `flag4`…) e o múltiplo por linha do código.
- [x] T008 [US1] [US5] `T/Domain/Template.cs`: `Template.OrigemMaster`, `Template.QtdFlags`, `Template.QtdCodigoDeficiencia`, `ConfigurarCartao(...)` e `ExigirOrigem(...)` com as regras de data-model.md, seção `template` (US1.8, US5.4; troca de origem recusada em uso; quantidades comparadas pelo valor efetivo; origem `Desenho` nunca publicada grava `qtdCodigoDeficiencia` 0 quando não informado; publicado ou em uso mantém o gravado quando não informado); testes em `TU/TemplateTestes.cs`.
- [x] T009 [US1] [US5] `T/Domain/VersaoLayout.cs`: fábrica `Desenho`, campos `VersaoLayout.Avisos`, `VersaoLayout.Importado` e `VersaoLayout.DesenhoRevisao` de data-model.md, `ConcluirExtracao` com avisos opcionais e `Divergencias` de flags/código conforme data-model.md, seção `template_layout` (US1.4, US5.3); testes em `TU/VersaoLayoutTestes.cs`.
- [x] T010 [P] [US1] `T/Domain/Desenho/DocumentoDesenho.cs`, `Elementos.cs` e `EsquemaDoDesenho.cs`: todos os tipos e campos de contracts/desenho-v1.md (inclusive limites, números inteiros, raio 14..44, `CodigoDeficiencia` sem `porLinha`, `id` único, 20 000 caracteres), polimorfismo por `tipo` com chave fora de ordem, erros por caminho; `TU/Desenho/EsquemaDoDesenhoTestes.cs`.
- [x] T011 [US1] `T/Domain/Desenho/DesenhoLayout.cs` e `IDesenhoLayoutRepositorio` em `T/Domain/Repositorios.cs`: campos `DesenhoLayout.TemplateId`, `DesenhoLayout.Documento`, `DesenhoLayout.VersaoEsquema`, `DesenhoLayout.Revisao`, `DesenhoLayout.Importado` e `DesenhoLayout.ImportadoDeTemplateId` de data-model.md, `Salvar`/`Substituir` com conflito de revisão, consulta de quais templates têm desenho; `TU/Desenho/DesenhoLayoutTestes.cs`.
- [x] T012 [US1] `T/Domain/Desenho/GeometriaDoDesenho.cs`: bolhas, números, flags, código (número por linha do perfil efetivo) e as cinco posições, com as questões ordenadas por número (contracts/desenho-v1.md, "Posição das bolhas"); `TU/Desenho/GeometriaDoDesenhoTestes.cs` com última coluna incompleta, duas grades em sequência e dois quadros de flags.
- [x] T013 [US2] `T/Domain/Desenho/CaixasDeTinta.cs` e `ValidadorDeDesenho.cs`: todos os códigos de problema de contracts/desenho-v1.md (inclusive `flag-nao-isolada` e `linha-de-codigo-incompleta`; `bolhas-proximas` em 2,3R e `folga-da-bolha` em 1,6R, testados no limite; a tinta de texto são as caixas de glifos recebidas como parâmetro), exceto `agrupamento` e `logo-indisponivel` (vêm das portas); `TU/Desenho/ValidadorDeDesenhoTestes.cs` com um teste por código e por condição listada em US2.1, US2.2 e US2.3 (SC-005); as condições de agrupamento e de logo de US2.3/US3.3 são testadas em T017 e T026.
- [x] T014 [US2] `T/Domain/Desenho/ConferenciaDoDesenho.cs`: compara anéis detectados e quantidades com o desenho (antes de agrupar, retira os anéis que casam com flags e código e os que caem dentro de `Texto`, `CaixaDeTexto` e `Logo`) e devolve os avisos de contracts/api-desenho.md "Avisos" (US2.5), exceto `texto-cortado`; `TU/Desenho/ConferenciaDoDesenhoTestes.cs`.
- [x] T015 [US1] [US3] `T/Application/Portas/Desenho.cs`: `IMotorDeDesenho` (layout JSON a partir da geometria e geometria a partir do layout JSON, referência, detecção, agrupamento), `IDesenhistaDeMaster` (master PNG e avisos, a partir de documento, perfil e logos; e `MedirTextos(documento)`, as caixas de glifos por linha) e `ILogosDoCliente` (bytes PNG/JPEG ou ausente, por dono).
- [x] T016 [US1] [US3] `T/Infra/Desenho/DesenhistaDeMaster.cs` (SkiaSharp): todos os elementos e caixas de contracts/desenho-v1.md — anel com borda externa no raio, números, cabeçalho, rótulos, letra na bolha, preenchimento, texto quebrado/cortado (`texto-cortado`), logo sem distorção, logo ausente como caixa vazia (US3.1, US3.2), seguindo "Traço, preenchimento e texto": traço interno, caixa da linha, cinza `#808080`, ordem de pintura do array, margem de 2 mm, entrelinha 1,2×, alinhamentos; e `MedirTextos`; `TU/Desenho/DesenhistaDeMasterTestes.cs` conferindo pixels.
- [ ] T017 [US1] [US2] `T/Infra/Desenho/MotorDoDesenho.cs` (depende de T001–T004): `TemplateLayout` (`Id` = código do QR, `Versao` = versão txt efetiva, `RaioBolha`, questões por número, flags por nome com `Letra` `'1'+i` como no motor, código por letra) por `TemplateLayoutJson.Serializar`, e o caminho inverso com `Desserializar`; referência e detecção pela API 0.3.0; regra `agrupamento` por `AgrupadorBolhas.Agrupar` só sobre as bolhas de questões (sem flags nem código); `TU/Desenho/MotorDoDesenhoTestes.cs` com colunas próximas demais e com 41 questões de 5 alternativas (última coluna incompleta) num perfil com código de 5 por linha, que não pode acusar `agrupamento` (US2.3).
- [ ] T018 [US1] `TU/Desenho/CartaoDesenhadoTestes.cs`: para os três desenhos de SC-003, detecção a ≤ 2 pontos (SC-002) e leitura pelo `OmrReader` de cartões com marcas sintéticas, rotação e escala leves e deslocamentos de ±150 pontos, com e sem `letraNaBolha` e em branco (US1.6); um desenho com código de deficiência (`rotulos` ligados, em branco e preenchido); um cartão mínimo sem adornos (só os componentes obrigatórios); os extremos de `bolha.raio` (14 e 44) e de `espessura`/`raio` (o inteiro mais próximo de 0,06 e de 0,25 dentro da faixa) e o passo mínimo entre bolhas (2,3R); geração de 200 questões em menos de 1 minuto (SC-006). Se algo não passar, estreitar o limite no contrato (ou retirar `letraNaBolha`) e registrar em research.md.
- [ ] T019 [US1] `T/Infra/Persistencia/Configuracoes.cs` e `Repositorios.cs`: colunas e tabela de data-model.md (`Template.OrigemMaster`, `Template.QtdFlags`, `Template.QtdCodigoDeficiencia`, `DesenhoLayout.TemplateId`, `DesenhoLayout.Documento`, `DesenhoLayout.VersaoEsquema`, `DesenhoLayout.Revisao`, `DesenhoLayout.Importado`, `DesenhoLayout.ImportadoDeTemplateId`, `VersaoLayout.Avisos`, `VersaoLayout.Importado`, `VersaoLayout.DesenhoRevisao`), FKs compostas, índice único e `DesenhoLayoutRepositorio`; `HasDefaultValue(OrigemDoMaster.Arquivo)` em `origem_master`, `HasDefaultValueSql("'[]'::jsonb")` em `avisos` e `HasDefaultValue(false)` em `importado`.
- [ ] T020 [US5] Gerar a migração `Templates_Desenho` (comando do guia, seção 3), acrescentar nela o SQL de dados de `qtd_flags` e `qtd_codigo_deficiencia` por versão txt (data-model.md, seção `template`) e conferir que o esquema só muda no descrito em data-model.md. Teste em `TI/MigracaoDoDesenhoTestes.cs`, com Testcontainers: num banco próprio, aplicar as migrações até a anterior a `Templates_Desenho`, inserir templates (versões 1.1, 1.2, 1.3, nula e `discursivo-1.0`) e uma versão de layout, aplicar a nova e conferir origem `Arquivo`, quantidades (nulas no discursivo), `avisos` `[]` e `importado` falso.

**Checkpoint**: unidade e o teste da migração verdes; `dotnet build` sem avisos.

## L2 — API, serviços, job, conversão e quantidades na extração (depende de L1)

**Meta**: contratos de `contracts/api-desenho.md` funcionando. **Independente**: testes de integração.

- [ ] T021 [US1] [US4] [US5] `T/Contracts/Desenho.cs` (`DesenhoResponse` com `perfil`, `logos`, `problemas`, `importadoDe`; `SalvarDesenhoRequest` com `documento` `JsonElement`; `RenderizarDesenhoRequest`; `ImportarDesenhoRequest`; `IDesenhoService`), `Templates.cs` (`origemMaster`, `temDesenho`, `qtdFlags`, `qtdCodigoDeficiencia`) e `Layouts.cs` (`avisos`, `importado`, `posicoes`).
- [ ] T022 [US1] [US5] `T/Application/Validators/Validators.cs`: campos novos do template (faixas de `Template.QtdFlags` e `Template.QtdCodigoDeficiencia` de data-model.md, múltiplo por linha, `Desenho` só em `Prova`, nulos em discursivo/questionário) e requisições do desenho (esquema → 400 por caminho); testes de unidade em `TU/Desenho/ValidadoresDoDesenhoTestes.cs`, incluindo quantidades omitidas com origem `Desenho` (aceitas).
- [ ] T023 [US1] [US5] `T/Application/Services/TemplateService.cs`, `Factories/Factories.cs` e `Extensions/DomainExtensions/`: criar/atualizar com origem e quantidades, `temDesenho`, upload recusado com origem `Desenho`, voltar para `Arquivo` mantendo master e desenho; testes em `TI/CadastroDeTemplatesTestes.cs` (US1.1, US1.2, US1.7, US1.8, US5.4, US4.3 troca de origem; criado com origem `Desenho` responde `qtdCodigoDeficiencia` 0; renomear um template publicado sem enviar as quantidades continua permitido).
- [ ] T024 [US5] [US1] Quantidades na extração: `T/Application/Portas/Portas.cs` (`PedidoDeExtracao`), `T/Infra/Motor/MotorDeLayout.cs`, `T/Application/Jobs/ExtrairLayoutJob.cs`; em `Services/LayoutService.cs` e `PosicaoService.cs`, recusar extração e posições com origem `Desenho` (US1.8); testes em `TI/LayoutDeTemplatesTestes.cs` e `CalibracaoEPosicoesTestes.cs` (US5.1, US5.2, US5.3, US1.7).
- [ ] T025 [P] [US3] `T/Infra/Desenho/LogosDoCliente.cs`: `ILogosDoCliente` por `IClienteAtual`, `IClienteService` e `ILogoService`; SVG ou ausente = indisponível (US3.3); devolve o tipo, de onde sai a extensão do arquivo (`.png` ou `.jpg`); testes de unidade com fakes em `TU/Desenho/LogosDoClienteTestes.cs`.
- [ ] T026 [US1] [US2] [US3] `T/Application/Services/DesenhoService.cs`: obter (revisão 0 sem desenho), salvar com conflito de revisão e problemas completos (caixas de texto medidas pela porta, `agrupamento`, `logo-indisponivel`), prévia, auditoria, recusas por origem, tipo e unidade (US1.3, US2.4, US3.3, FR-020); testes de unidade com fakes em `TU/Desenho/DesenhoServiceTestes.cs`.
- [ ] T027 [US1] [US2] `DesenhoService.RenderizarAsync`, `T/Application/Jobs/RenderizarDesenhoJob.cs` (`IJobComFalha`, idempotente), `Helpers/ChavesDeTemplateHelper.cs` (`desenho.json`, `logo-*.{png|jpg}`, `master.png` da versão) e `TipoJob.RenderizarDesenho` em `src/SistemaCorrecao.Compartilhado/Jobs/Jobs.cs`; recusas de uso, geração em andamento, revisão e problemas (US1.4, US2.1, US2.2, US2.3, US2.5); testes de unidade com fakes em `TU/Desenho/RenderizarDesenhoJobTestes.cs` (conclusão com avisos, falha, repetição).
- [ ] T028 [US1] `T/Application/Services/LayoutService.cs`, `ConsultaTemplates.cs` e `Extensions/DomainExtensions/`: publicação da versão desenhada exatamente como em data-model.md (promove master e posições), prévia sobre o master da versão, `avisos`/`importado`/`posicoes` na resposta (US1.5); `ModeloDeCartaoAsync` devolve o `master.png` e as posições (`desenho.json`) da versão quando o layout publicado é de origem `Desenho` (data-model.md, "Modelo de impressão"), com teste de unidade; testes dos casos de borda: uso entre renderizar e publicar, cadastro alterado, origem voltou para `Arquivo`, outro master enviado depois de publicar (a impressão não muda), rascunho antigo publicado.
- [ ] T029 [P] [US4] `T/Domain/Desenho/ConversorDeLayout.cs` (research R9) e `TU/Desenho/ConversorDeLayoutTestes.cs` sobre os 18 layouts embutidos de prova: toda bolha a ≤ 2 pontos, mesmos números, letras, flags e código, grades inferidas (menos elementos que questões), `Qr` na região do QR do layout e, em **cada um dos 18**, nenhum problema bloqueante (validador e `agrupamento` do `MotorDoDesenho`) num template com as quantidades e a versão do template de origem (US4.2, SC-004).
- [ ] T030 [US4] `DesenhoService.ImportarAsync`: copia o desenho da origem ou converte o layout publicado dela (inclusive o próprio template), `Qr` pela região do QR do layout publicado e posições gravadas só para os `CampoAluno`, `Importado` e `ImportadoDeTemplateId`, auditoria e recusas (US4.1, US4.2, US4.3, US4.5).
- [ ] T031 [US1] `T/Infra/Controllers/DesenhoController.cs` e `T/Infra/RegistroTemplates.cs`: rotas e políticas de contracts/api-desenho.md, serviços, portas, validadores e `AdicionarJob<..>(TipoJob.RenderizarDesenho, Perfil.AdminCliente)`.
- [ ] T032a [US1] [US2] [US4] `TI/DesenhoTestes.cs` e `TI/RotasTemplates.cs` (com ajuste de `TI/ApoioDeTemplates.cs`): endpoints e permissões — cada endpoint com sucesso, cada linha da tabela de erros, Operador só lê, usuário de unidade não grava, outro cliente recebe 404, auditoria (US2.1–US2.4, US4.1–US4.5, FR-017, FR-018, FR-019).
- [ ] T032b [US1] [US2] `TI/DesenhoJobEPublicacaoTestes.cs`: job concluído com versão e avisos, job que falha e é reprocessado, publicação da versão desenhada e recusas, prévia e `posicoes` da versão (US1.4, US1.5, US2.5, FR-011, FR-013).
- [ ] T033 [US1] `TI/DesenhoDePontaAPontaTestes.cs`: criar o template desenhado (sem código de deficiência) → desenhar → renderizar → publicar → ativar → prova → gerar cartões → preencher respostas e flags no cartão gerado → ler, sem divergência e com o QR identificado (US1.6). Auxiliar novo `TI/Desenho/Apoio/CartaoGeradoSintetico.cs`: rasteriza o PDF gerado pelo sistema (PDFtoImage, que vem com o motor) e pinta bolhas e flags pela geometria publicada; `Leitura/Apoio` não é reutilizado.
- [ ] T034 `docs/GUIA-MODULOS-PILOTO.md`: job `RenderizarDesenho`, porta de logos, a decisão da promoção do master e da impressão por versão, a pasta `src/Comum/` (código incluído por link, desvio da estrutura do guia) e o SQL de dados na migração `Templates_Desenho`.

**Checkpoint**: `dotnet test --solution SistemaCorrecao.slnx` verde, uma suíte por vez.

## L3 — Editor Angular (paralelo a L1 e L2, contra os contratos)

**Meta**: editor completo no modo mock. **Independente**: `npm test` e `npm run start:mock`.

- [ ] T035 `ClientApp/package.json` e `package-lock.json`: `@angular/cdk` ^22.3.
- [ ] T036 [P] [US1] `F/models/desenho.model.ts` (todos os tipos e campos de contracts/desenho-v1.md e api-desenho.md), campos novos em `F/models/templates.model.ts` e `RenderizarDesenho` em `C/shared/models/job.model.ts`.
- [ ] T037 [US1] [US4] `F/desenho/services/desenho.service.ts` e spec: os cinco endpoints.
- [ ] T038 [US1] [US2] [US4] `C/mock/piloto/desenhos.mock.ts` (novo), `index.ts`, `templates.mock.ts` e `jobs.mock.ts`: endpoints, erros, revisão, problemas principais, job de renderização, publicação da versão desenhada, recusas por origem e quantidades padrão do template desenhado.
- [ ] T039 [US3] `F/desenho/estado/editor-desenho.ts` e spec: documento imutável em signals, seleção, inserir, mover, redimensionar, duplicar, excluir, encaixe com passo em mm, zoom 25–200%, desfazer/refazer com ao menos 50 passos (US3.4, US3.5, US3.6).
- [ ] T040 [P] [US1] `F/desenho/utils/geometria.ts` e spec: mm ↔ pontos, posição das bolhas (número por linha do código vindo de `perfil.porLinha`), caixas de tinta e arredondamento iguais aos de contracts/desenho-v1.md.
- [ ] T041 [US1] [US3] `F/desenho/components/pagina-desenho/`: SVG 2480 × 3508 com todos os elementos, régua em mm, zoom, mover com CDK DragDrop e alças de redimensionamento; specs (US3.1, US3.6).
- [ ] T042 [US1] [US3] `F/desenho/components/paleta-componentes/`: os componentes de FR-006, arrastar e soltar convertendo o ponto para a página; specs (US1.3, US3.1).
- [ ] T043 [US1] [US3] `F/desenho/components/painel-propriedades/` e `F/desenho/forms/` (classes que herdam de `FormGroup`): todas as propriedades de cada tipo, em mm quando medida e gravadas em pontos inteiros, mais o raio (14..44) e o traço do cartão; specs (US1.3, US3.1).
- [ ] T044 [US2] [US3] `F/desenho/components/lista-problemas/`: problemas do servidor e destaque do componente, aviso de logo indisponível (US2.4, US3.3); specs.
- [ ] T045 [US4] `F/desenho/components/partir-de-template/`: lista templates Prova com desenho ou layout publicado (inclusive o próprio), confirma substituição quando há componentes, mostra a recusa (US4.1, US4.4, US4.5); specs.
- [ ] T046 [US1] [US2] [US3] `F/desenho/pages/editor-desenho/` e `F/templates.routes.ts` (rota `:id/desenho`): carregar, salvar com conflito, confirmar saída com alteração, prévia do servidor, "Renderizar e extrair" com acompanhamento do job e atalho para a prévia da versão, marca "importado", somente leitura para Operador; specs (US1.1, US1.3, US1.4, US3.7).

**Checkpoint**: `npm test` e `npm run build` verdes (orçamento de estilos respeitado).

## L4 — Tela do template, prévia e ponta a ponta (depende de L2 e L3)

- [ ] T047 [US1] [US5] `F/forms/template.form.ts` e `templates.forms.spec.ts`: origem do master, quantidades de flags e código, com as faixas do contrato; ao escolher `Desenho` num template novo, letras de código começam em 0 e as flags no padrão da versão.
- [ ] T048 [US1] [US4] [US5] `F/pages/template-form/`: campos novos (origem desabilitada em uso; quantidades bloqueadas como questões); criar com origem `Desenho` leva a `:id/desenho` (US1.2, US4.3, US5.4).
- [ ] T049 [US1] `F/pages/template-detalhe/` e `F/components/layout-aba/`: com origem `Desenho`, "Abrir editor" no lugar de envio de master, extração e posições manuais; com `Arquivo`, a tela de hoje. A aba de layout acompanha, além de `ExtrairLayout`, os jobs `RenderizarDesenho` (inclusive ao recarregar a página durante a geração) (US1.1, US1.4, US1.7, US1.8).
- [ ] T050 [US1] [US2] [US4] `F/components/previa-layout/` e `versoes-layout/`: origem "Desenho", avisos, marca "importado" e marcações com as `posicoes` da versão (US1.4, US2.5, US4.2); atualizar `F/pages/templates.pages.spec.ts` para T047–T050.
- [ ] T051 [US1] `ClientApp/e2e/desenho-de-cartao.e2e.ts`: criar template, arrastar os componentes obrigatórios, salvar, renderizar, publicar contra a API real (US1.1–US1.5).
- [ ] T052 Executar `quickstart.md` e anotar o resultado (SC-001 e SC-007 inclusive).

## Dependências e ordem

```text
L0 (T001–T004) ──► T017, T018
L1 (T005–T020) ──► L2 (T021–T034) ──► L4 (T047–T052)
L3 (T035–T046) ─────────────────────► L4
```

Começo: L0, L1 e L3 em paralelo (3 executores). Dentro de L1, T005–T016 não esperam L0; T017 e T018
são feitos depois de trazer o commit do submódulo (T004).

## Cobertura por história

| História | Tarefas |
|---|---|
| US1 | T001, T004, T008–T012, T015–T019, T021–T024, T026–T028, T031, T032a, T032b, T033, T036–T038, T040–T043, T046–T051 |
| US2 | T002, T013, T014, T017, T026, T027, T032a, T032b, T038, T044, T046, T050 |
| US3 | T015, T016, T025, T026, T039, T041–T044, T046 |
| US4 | T021, T029, T030, T032a, T037, T038, T045, T048, T050 |
| US5 | T007–T009, T020–T024, T047, T048 |

## Cobertura por requisito

| Requisito | Tarefas | Requisito | Tarefas |
|---|---|---|---|
| FR-001 | T008, T022, T023, T047, T048 | FR-011 | T016, T017, T027, T032b |
| FR-002 | T023, T024, T049 | FR-012 | T014, T016, T027 |
| FR-003 | T023, T024, T026, T027, T030, T049 | FR-013 | T028, T032b |
| FR-004 | T022, T026, T030 | FR-014 | T030, T045 |
| FR-005 | T010, T011 | FR-015 | T029, T030, T050 |
| FR-006 | T010, T016, T042 | FR-016 | T007, T008, T009, T019, T020, T022, T023, T024, T047 |
| FR-007 | T010, T012, T016, T043 | FR-017 | T031, T032a, T046 |
| FR-008 | T039, T041, T042, T043 | FR-018 | T019, T032a |
| FR-009 | T011, T026, T046 | FR-019 | T026, T027, T028, T030, T032a |
| FR-010 | T013, T017, T026, T027 | FR-020 | T026, T046 |

| Critério | Tarefas |
|---|---|
| SC-001 | T052 |
| SC-002, SC-003, SC-006 | T018 (e T033 para SC-003) |
| SC-004 | T029 |
| SC-005 | T013, T017, T026 |
| SC-007 | T023, T024, T052 |

**MVP**: US1 + US2 (L0, L1, a parte de L2 sem T029–T030, L3 sem T045, e L4).
