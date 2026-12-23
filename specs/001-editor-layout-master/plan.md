# Implementation Plan: Editor de layout master

**Branch**: `001-editor-layout-master` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

## Summary

Um desenho por template (documento JSON de componentes) passa a ser a fonte do master impresso, da
geometria de leitura e das posições dos campos. O backend valida o desenho, desenha o master com SkiaSharp,
gera o `TemplateLayout` direto dos componentes e usa a detecção do motor só como conferência; a versão
desenhada entra no ciclo de versões que já existe e promove o master na publicação. O frontend ganha um
editor SVG com Angular CDK DragDrop, acessível pela tela do template. O cadastro passa a ter as quantidades
de flags e de código, que a extração também passa a respeitar.

## Technical Context

**Language/Version**: C# / .NET 10; TypeScript / Angular 22 (standalone, signals)

**Primary Dependencies**: ASP.NET Core, EF Core 10 (PostgreSQL), FluentValidation, SkiaSharp 4.150.1,
motor OMR (submódulo, **0.3.0**); novo no frontend: `@angular/cdk` ^22.3 (MIT)

**Storage**: PostgreSQL (tabela nova `template_desenho`, colunas em `template` e `template_layout`) e
`IArmazenamentoArquivos` (arquivos por versão)

**Testing**: xunit.v3 + NSubstitute; integração com PostgreSQL em contêiner; vitest; Playwright (local). O
projeto de unidade passa a referenciar o runtime nativo do OpenCV (hoje só a API o referencia)

**Target Platform**: API e Angular na mesma imagem linux/amd64 (fontes DejaVu já instaladas)

**Project Type**: monólito modular (API) + SPA

**Performance Goals**: geração de um cartão de até 200 questões em até 1 minuto (SC-006)

**Constraints**: corpo de requisição de 256 KB; máquina de desenvolvimento com 7 GB (no máximo 3
executores em paralelo, nunca duas suítes de integração juntas)

**Scale/Scope**: dezenas de templates por cliente; até 200 componentes por desenho; 1 tela nova (editor) e alterações na tela de template

## Constitution Check

| Princípio | Situação |
|---|---|
| I. Módulos e portas | OK: tudo em `Templates`; logos por `Tenancy.Contracts` (`ILogoService`, `IClienteService`) atrás de uma porta do módulo; uso em prova pela porta que já existe |
| II. Isolamento | OK: `EhDeTenant`, `ReferenciaNoTenant`, rotas novas em `RotasTemplates`, arquivos sob a chave do cliente |
| III. Testes | OK: ver "Estratégia de testes" |
| IV. Dados pessoais | OK: o desenho não tem dado de aluno; testes com cartões sintéticos; layouts embutidos são só geometria |
| V. Banco | OK: uma migração `Templates_Desenho` com SQL de dados acrescentado (exceção da versão 1.1.0 da constituição); `xmin` no desenho; job `RenderizarDesenho` idempotente |
| VI. Impressão e leitura | OK: master só troca na publicação, com template fora de uso; a versão desenhada imprime com o próprio master (research R5) |
| VII. Dependências | OK com registro: `@angular/cdk` (R6); motor 0.3.0 é aditivo (R4) |

Reavaliado depois do desenho dos dados e contratos: sem violação.

## Decisões técnicas (autoria)

Do orquestrador: desenho como fonte única (D1), conferência sem bloqueio (D2), SkiaSharp no backend,
editor SVG com CDK DragDrop e sem biblioteca de canvas (D5), tabela própria e `OrigemLayout.Desenho`.
Do agente: as de [research.md](./research.md) (R3 a R12), com destaque para a promoção do master na
publicação (R5) e a API nova no motor (R4).

## Project Structure

### Documentation (this feature)

```text
specs/001-editor-layout-master/
├── spec.md
├── plan.md
├── research.md
├── data-model.md
├── quickstart.md
├── contracts/
│   ├── api-desenho.md
│   └── desenho-v1.md
├── checklists/requirements.md
└── tasks.md
```

### Source Code (repository root)

```text
externos/omr-engine/                     # L0: API pública de referência e detecção (0.3.0)
src/Comum/Fontes/FontesDejaVu.cs         # L1: movido do Avaliacoes, incluído por link (desvio no guia)
src/Modulos/Templates/
├── *.Domain/
│   ├── Desenho/                         # L1: documento, elementos, DesenhoLayout, geometria, caixas, validador
│   │                                    # L2: ConversorDeLayout
│   ├── PerfilDeVersao.cs                # L1
│   └── Template.cs, VersaoLayout.cs, Enums.cs, Repositorios.cs          # L1
├── *.Contracts/                         # L2: Desenho.cs; Templates.cs e Layouts.cs alterados
├── *.Application/
│   ├── Portas/Desenho.cs                # L1: IMotorDeDesenho, IDesenhistaDeMaster, ILogosDoCliente
│   ├── Services/DesenhoService.cs       # L2
│   ├── Jobs/RenderizarDesenhoJob.cs     # L2
│   ├── Services/ConsultaTemplates.cs    # L2: master e posições por versão desenhada
│   └── Services/, Helpers/, Factories/, Validators/, Extensions/        # L2 (alterados)
└── *.Infra/
    ├── Desenho/                         # L1: desenhista (SkiaSharp) e motor do desenho
    │                                    # L2: LogosDoCliente
    ├── Persistencia/                    # L1
    ├── Controllers/DesenhoController.cs # L2
    └── Motor/MotorDeLayout.cs, RegistroTemplates.cs                     # L2
src/SistemaCorrecao.Compartilhado/Jobs/Jobs.cs                           # L2: TipoJob.RenderizarDesenho
src/SistemaCorrecao.Infra.Dados/Migracoes/                               # L1: Templates_Desenho

ClientApp/src/app/
├── features/templates/desenho/          # L3: editor (página, canvas, paleta, propriedades, estado, serviço)
├── features/templates/{templates.routes.ts,models,services}             # L3
├── features/templates/{pages,components,forms}                          # L4
├── shared/models/job.model.ts           # L3
└── mock/piloto/{desenhos.mock.ts,templates.mock.ts,index.ts}            # L3
ClientApp/e2e/desenho-de-cartao.e2e.ts   # L4

tests/SistemaCorrecao.Testes.Unidade/SistemaCorrecao.Testes.Unidade.csproj # L1: runtime nativo do OpenCV
tests/SistemaCorrecao.Testes.Unidade/Templates/Desenho/                  # L1, L2
tests/SistemaCorrecao.Testes.Integracao/Templates/                       # L1 (migração), L2
```

**Structure Decision**: estende o módulo `Templates` e a feature `templates` do frontend; nenhum módulo
ou projeto novo.

## Fluxos principais

**Renderizar** (`POST /desenho/renderizar`): conferir origem, tipo, uso, revisão, geração em andamento e
problemas → gravar `VersaoLayout` (`Extraindo`, origem `Desenho`), `desenho.json`, `perfil.json` e a foto dos logos →
salvar → enfileirar `RenderizarDesenho` (falhou o enfileiramento: versão `Falhou`, como na extração).

**Job**: ler a foto → desenhar `master.png` → `ref.png` (motor) → `layout.json` (geometria do desenho) →
conferência (detecção e agrupamento, este sem flags e código) → `previa.png` → `ConcluirExtracao` com os avisos. Repetível: as
entradas são a foto e os arquivos são sobrescritos.

**Publicar**: ver [data-model.md](./data-model.md#publicação-de-uma-versão-de-origem-desenho).

**Imprimir**: `ModeloDeCartaoAsync` entrega o master e as posições da versão quando o layout publicado é
desenhado (data-model.md, "Modelo de impressão"); `Avaliacoes` não muda.

## Lotes e paralelismo

| Lote | Conteúdo | Depende de | Arquivos |
|---|---|---|---|
| L0 | Motor 0.3.0 e submódulo | — | repositório OMR-Engine e o ponteiro `externos/omr-engine` |
| L1 | Domínio, geometria, regras, desenho do master, persistência, migração | L0 (só o motor do desenho) | `Domain`, `Application/Portas/Desenho.cs`, `Infra/Desenho`, `Infra/Persistencia`, `.csproj`, `src/Comum`, `GeradorDeDocumentosPdf` (`using`), testes de unidade e o teste da migração |
| L2 | API, serviços, job, conversão, quantidades na extração, impressão por versão | L1 | `Contracts`, `Application`, `Infra` (controllers, registro, motor), `Compartilhado/Jobs`, testes, guia |
| L3 | Editor Angular e mock | contratos (nada de código) | `ClientApp` (desenho, rotas, modelos, serviços, mock, `package.json`) |
| L4 | Tela do template, prévia, ponta a ponta | L2 e L3 | `ClientApp` (páginas, componentes e formulários existentes, `e2e`) |

L0, L1 e L3 podem começar juntos (3 executores). L2 começa ao fim de L1; L4, ao fim de L2 e L3. Lotes
simultâneos não compartilham arquivos.

## Estratégia de testes

- **Unidade**: geometria gerada a partir do desenho; uma prova por regra de problema (SC-005); perfil por
  versão igual ao do motor; conversão dos 18 layouts embutidos de prova com erro ≤ 2 pontos e sem problema
  bloqueante (SC-004); master desenhado conferido pela detecção (≤ 2 pontos, SC-002) e lido pelo `OmrReader`
  com marcas sintéticas nos três desenhos de referência (SC-003), com e sem letra na bolha, com código de
  deficiência, com deslocamento, num cartão mínimo e nos extremos de raio, traço e passo; validadores, logos,
  serviço do desenho e job com portas falsas.
- **Integração**: cada endpoint (sucesso, erros do contrato, permissão, outro cliente, usuário de unidade);
  job; publicação promovendo master e posições; impressão com a versão desenhada depois de trocar o master;
  bloqueios por origem; ponta a ponta desenho → prova → cartões → leitura (US1.6), pintando o PDF gerado pelo
  próprio sistema; migração sobre linha preexistente; testes atuais de upload sem mudança no que verificam
  (SC-007).
- **vitest**: estado do editor (inserir, mover, redimensionar, encaixe, desfazer/refazer), conversão
  px/mm, propriedades, problemas destacados, saída com alteração pendente, somente leitura do Operador,
  serviço contra o mock.
- **Playwright (local, fora do CI)**: criar template, arrastar componentes, renderizar, publicar.

## Riscos

| Risco | Mitigação |
|---|---|
| Alinhamento fraco em cartão com pouca estrutura | aviso `alinhamento-fraco`, que bloqueia a publicação (Revisão 2); leitura sintética com rotação, escala, deslocamento de ±100 pontos e cartão mínimo; SC-003 |
| Limites de raio, traço ou passo não lerem na prática | T018 cobre os extremos; se falhar, o limite é estreitado no contrato e registrado |
| Voltar para `Arquivo` e subir outro master não muda o cartão impresso de uma versão desenhada publicada | comportamento documentado (research R5); muda ao publicar um layout extraído do novo master |
| Letra dentro da bolha gerar dúvida na leitura | teste específico; a opção sai da versão 1 se falhar (R11) |
| Diferença visual entre o SVG do editor e o master | mesmas caixas de tinta do contrato nos dois lados; prévia do servidor no editor |
| Motor 0.3.0 é outro repositório (tag e CI) | L0 primeiro; o submódulo aponta para commit publicado; CI usa `MinVerSkip` |
| Clientes com logo só em SVG | mensagem clara; decisão do usuário sobre `Svg.Skia` |
| Impressão em escala diferente de 100% | a leitura já corrige escala pelo alinhamento (mesma condição dos masters enviados) |
| Arquivos órfãos de versões com falha | mesmo comportamento da extração atual |

## O que fica para depois

Ajuste bolha a bolha de layouts extraídos; discursivo e questionário; mais de uma página; logo em SVG;
modelos prontos compartilhados entre clientes; impressão do caderno de questões; edição por toque.

## Complexity Tracking

Sem violações da constituição a justificar.
