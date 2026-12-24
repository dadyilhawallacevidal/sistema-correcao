# Implementation Plan: Estilo de texto, fundo, marca d'água e recuperação do master

**Branch**: `002-editor-estilo-fundo-importacao` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

## Summary

O documento do desenho passa à versão 2 (estilo de texto, fundo, marca d'água, componente `Imagem`), o
desenhista SkiaSharp aprende as seis famílias e passa a limpar de branco as bolhas sobre o fundo, a API ganha
um repositório de imagens por template e "Editar no sistema", que converte a geometria do layout (reuso de
`ConversorDeLayout`) e recupera o conteúdo do master com OpenCV e Tesseract. O editor Angular ganha os
controles correspondentes. Uma migração (tabela `template_imagem`) e sem mudança no motor OMR.

## Technical Context

**Language/Version**: C# / .NET 10; TypeScript / Angular 22

**Primary Dependencies**: as da 001; novo na imagem: `tesseract-ocr`, `tesseract-ocr-por`, `fonts-liberation`,
`fonts-dejavu-extra` (pacotes Ubuntu noble). Nenhum pacote NuGet ou npm novo.

**Storage**: PostgreSQL (tabela nova `template_imagem`) e `IArmazenamentoArquivos`

**Testing**: xunit.v3 + NSubstitute; integração com PostgreSQL em contêiner; vitest; Playwright (local)

**Target Platform**: imagem única linux/amd64 sobre `aspnet:10.0` (Ubuntu 24.04)

**Project Type**: monólito modular (API) + SPA

**Performance Goals**: importação em até 60 s no CI (SC-006); geração como na 001

**Constraints**: proxy com tempo limite de 60 s; corpo JSON de 256 KB; máquina de 7 GB (até 3 executores,
uma suíte de integração por vez); `_dados-locais/` não é lido

**Scale/Scope**: 5 endpoints novos na API, a rota de fontes e rotas do desenho alteradas; até 200 componentes e 150 regiões por importação

## Constitution Check

| Princípio | Situação |
|---|---|
| I. Módulos e portas | OK: tudo em `Templates`; OCR e segmentação atrás de portas do módulo; `Comum/Fontes` segue o mecanismo existente |
| Restrição técnica: rotas sob `/api/v1` | Desvio consciente: `/fontes` é arquivo estático do mesmo host, sem dado de cliente; registrado na spec e no guia (T041) |
| II. Isolamento | OK: imagens sob a chave do cliente, tabela `EhDeTenant`, template resolvido por `AcessoTemplates`, 5 rotas em `RotasTemplates` com teste de outro cliente e de unidade |
| III. Testes | OK: ver "Estratégia de testes" |
| IV. Dados pessoais | OK: masters sintéticos; texto reconhecido não vai para log nem auditoria; temporários do OCR apagados |
| V. Banco | OK: uma migração `Templates_ImagensDoDesenho` sem SQL à mão; `xmin` do desenho continua; job idempotente lê só a foto da versão |
| VI. Impressão e leitura | OK: "Editar no sistema" não toca master, layout nem posições; fundo nunca pinta sob as bolhas |
| VII. Dependências | OK com registro: Tesseract (R3); tabela nova justificada (R8) |

Reavaliado depois do desenho dos contratos: sem violação; a constituição não muda (1.1.0).

## Project Structure

### Documentation

```text
specs/002-editor-estilo-fundo-importacao/
├── spec.md  plan.md  research.md  data-model.md  quickstart.md  tasks.md
├── contracts/{desenho-v2.md, api-desenho-v2.md}
└── checklists/{requirements.md, leitura-e-recuperacao.md}
```

### Source Code

```text
Dockerfile, .github/workflows/ci.yml                      # L0
src/Comum/Fontes/FontesDejaVu.cs                          # L0
src/SistemaCorrecao.Api/Inicializacao/FontesDoCartao.cs   # L0 (rota /fontes)
T.Domain (ImagemDeTemplate), T.Infra/Persistencia, migração   # L0
T.Application/Helpers/ChavesDeTemplateHelper.cs           # L0
T.Application/Portas/Desenho.cs                           # L0 (tipos de imagem e portas novas)
T.Application/Helpers/ImagensDoDesenhoHelper.cs           # L0 (novo: gravar, ler, copiar, apagar)
T.Domain/Desenho/*                                        # L1
T.Infra/Desenho/DesenhistaDeMaster.cs, LogoHelper.cs      # L1
T.Application/Services/DesenhoService.cs, Jobs/…          # L2
T.Application/Extensions, Validators; T.Contracts         # L2
T.Infra/Desenho/Recuperacao/                              # L2 (segmentação, Tesseract)
T.Infra/Controllers/DesenhoController.cs, RegistroTemplates.cs   # L2
ClientApp/src/{styles,app/features/templates,app/mock}    # L3
ClientApp/e2e, docs, CHANGELOG.md, versões                # L4
tests/**                                                  # junto de cada lote
```

`T.` = `src/Modulos/Templates/SistemaCorrecao.Templates.`

**Structure Decision**: estende o módulo `Templates` e a feature `templates`; nenhum projeto novo.

## Fluxos

**Editar no sistema**: semáforo e prazo de 60 s → acesso e escrita → origem `Arquivo`, desenhável, fora de uso,
revisão → escolher a versão → versão desenhada: foto + imagens, não importado; senão: `ConversorDeLayout` (sem
moldura/linha) e, se `MasterHash` igual, `IRecuperadorDeConteudo` → sem estrutural recuperado, moldura e linha →
contar as vagas descontando os recortes do desenho substituído, gravar os arquivos novos → `ConfigurarCartao` +
`Reavaliar` + `Substituir` + inserção das linhas novas e remoção das antigas num único `SalvarAsync` → só depois
do commit apagar os arquivos antigos → auditar. `importar-de` segue a mesma regra de imagens.

**Publicar**: `ExigirSemBloqueios` (alinhamento fraco; conferência bloqueante).

**Renderizar**: como na 001, mais a cópia de cada imagem referenciada para `layouts/v{n}/`.

**Prévia**: lê as imagens do repositório; ausente vira caixa vazia.

## Editor (L3)

- Painel de propriedades: família, tamanho, N/I/S, cor (`input type=color` + hex) para `Texto`/`CaixaDeTexto`;
  opacidade e "manter proporção" para `Imagem`; sem seleção, as seções "Fundo da página" e "Marca d'água".
- Painel "Imagens do template" (lista, envio, reutilizar, apagar não usadas), usado pela paleta, pelo fundo e
  pela marca d'água, com o mesmo componente de envio.
- Desfazer/refazer: URLs `blob:` vivem até sair do editor; `fundo` e `marcaDagua` passam por `aplicar`; o envio
  não entra no histórico; referência a imagem fora da lista vira problema `imagem-ausente`.
- Versões e prévia: avisos `bloqueante` desabilitam "Publicar" com o motivo.
- Canvas: fundo, marca d'água, discos brancos e região do QR na mesma ordem do servidor; imagens carregadas
  pelo `HttpClient` (com token) como `blob:` URL, liberadas ao sair.
- `layout-aba`: "Editar no sistema" com a caixa "Recuperar textos e imagens do cartão" e confirmação; depois,
  navega ao editor, que mostra o resumo `recuperados` e os avisos. `partir-de-template` ganha a mesma caixa.

## Lotes e paralelismo

| Lote | Conteúdo | Depende de |
|---|---|---|
| L0 | Dockerfile, CI, fontes e rota `/fontes`, portas, tabela e chaves de imagem | — |
| L1 | Esquema v2, domínio, validador, desenhista, testes de unidade | L0 |
| L2 | API de imagens, importar-de-arquivo, recuperação, job, testes | L1 |
| L3 | Editor Angular e mock | contratos |
| L4 | Ponta a ponta, e2e, guia, changelog, versão | L2, L3 |

L0 e L3 começam juntos; L1 depois de L0 (ainda em paralelo com L3); L2 depois de L1. Lotes simultâneos não
compartilham arquivos.

## Estratégia de testes

- **Unidade**: promoção v1→v2; esquema (cada campo novo); avisos bloqueantes; `fundo-escuro` (inclusive composto), `imagem-ausente`, sublinhado na
  folga; hash dos pixels dos três desenhos de referência no contêiner (SC-005, referência gerada **antes** de mudar o desenhista); pixels do
  disco branco; leitura sintética no fundo composto mais escuro aceito, com ±4 pontos e 1° (SC-004); prazo, semáforo e 150 regiões; segmentação com OCR falso;
  adaptador do Tesseract com e sem binário; serviço e job com portas falsas.
- **Integração**: cada endpoint e linha de erro; outro cliente e unidade; transação de "Editar no sistema";
  ponta a ponta arquivo → editor → publicar → cartões → leitura (US1.5).
- **vitest**: estado, formulários, canvas, envio, confirmação, resumo, mock.
- **Playwright (local)**: enviar master sintético, "Editar no sistema", ajustar, publicar.

## Riscos

| Risco | Mitigação |
|---|---|
| Recuperação ruim em master digitalizado | melhor esforço; `recuperarConteudo` desligável; o master publicado não muda |
| Layouts de carga inicial anteriores ao master não recuperam conteúdo | aviso `master-diferente`; extrair e publicar de novo |
| Fundo atrapalhando alinhamento ou leitura | disco 1,6R + 8, limites individuais e composto, testes com ±4 pontos e 1°; conferência bloqueante |
| Texto quase branco, fora das regras de tinta, pintado sobre uma bolha | a conferência aponta a bolha; só bloqueia com fundo, marca ou `Imagem` |
| Importação acima do prazo | 45 s de OCR, 50 s de recuperação, 60 s no total; uma por vez |
| Memória com imagens grandes | PNG ≤ 2480, 30 MP por documento, redução à caixa, decodificação única |
| Editor diferente do master | mesmos arquivos de fonte; prévia do servidor |
| Imagens enviadas e não usadas | limite de 20 e painel para apagar |

## Complexity Tracking

Um desvio de restrição técnica da constituição, sem mudar princípio: `GET /fontes/{arquivo}.ttf` fica fora de
`/api/v1` por ser arquivo estático do mesmo host (como o SPA). A constituição aceita desvio registrado no guia
ou na spec.
