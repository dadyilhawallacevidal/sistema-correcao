# Implementation Plan: Estilo de texto, fundo, marca d'água e recuperação do master

**Branch**: `002-editor-estilo-fundo-importacao` | **Date**: 2026-12-23 | **Spec**: [spec.md](./spec.md)

## Summary

O documento do desenho passa à versão 2 (estilo de texto, fundo, marca d'água, componente `Imagem`), o
desenhista SkiaSharp aprende as seis famílias e passa a limpar de branco as bolhas sobre o fundo, a API ganha
um repositório de imagens por template e "Editar no sistema", que converte a geometria do layout (reuso de
`ConversorDeLayout`) e recupera o conteúdo do master com OpenCV e Tesseract. O editor Angular ganha os
controles correspondentes. Sem migração de banco e sem mudança no motor OMR.

## Technical Context

**Language/Version**: C# / .NET 10; TypeScript / Angular 22

**Primary Dependencies**: as da 001; novo na imagem: `tesseract-ocr`, `tesseract-ocr-por`, `fonts-liberation`,
`fonts-dejavu-extra` (pacotes Ubuntu noble). Nenhum pacote NuGet ou npm novo.

**Storage**: PostgreSQL (sem mudança de esquema) e `IArmazenamentoArquivos`

**Testing**: xunit.v3 + NSubstitute; integração com PostgreSQL em contêiner; vitest; Playwright (local)

**Target Platform**: imagem única linux/amd64 sobre `aspnet:10.0` (Ubuntu 24.04)

**Project Type**: monólito modular (API) + SPA

**Performance Goals**: importação em até 45 s (SC-006); geração como na 001

**Constraints**: proxy com tempo limite de 60 s; corpo JSON de 256 KB; máquina de 7 GB (até 3 executores,
uma suíte de integração por vez); `_dados-locais/` não é lido

**Scale/Scope**: 4 endpoints novos, rotas do desenho alteradas; até 200 componentes e 150 regiões por importação

## Constitution Check

| Princípio | Situação |
|---|---|
| I. Módulos e portas | OK: tudo em `Templates`; OCR e segmentação atrás de portas do módulo; `Comum/Fontes` segue o mecanismo existente |
| II. Isolamento | OK: imagens sob a chave do cliente, template resolvido por `AcessoTemplates`, 4 rotas em `RotasTemplates` com teste de outro cliente e de unidade |
| III. Testes | OK: ver "Estratégia de testes" |
| IV. Dados pessoais | OK: masters sintéticos; texto reconhecido não vai para log nem auditoria; temporários do OCR apagados |
| V. Banco | OK: sem migração; `xmin` do desenho continua; job idempotente lê só a foto da versão |
| VI. Impressão e leitura | OK: "Editar no sistema" não toca master, layout nem posições; fundo nunca pinta sob as bolhas |
| VII. Dependências | OK com registro: Tesseract (R3); sem tabela nova (R8) |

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

**Editar no sistema**: acesso e escrita → origem `Arquivo`, desenhável, fora de uso, revisão → escolher a
versão e conferir o master → versão desenhada: foto + imagens; senão: `ConversorDeLayout` (sem moldura/linha) +
`IRecuperadorDeConteudo` sobre o master normalizado → sem estrutural recuperado, moldura e linha → gravar
imagens → `ConfigurarCartao` + `Substituir` num único `SalvarAsync` → auditar.

**Renderizar**: como na 001, mais a cópia de cada imagem referenciada para `layouts/v{n}/`.

**Prévia**: lê as imagens do repositório; ausente vira caixa vazia.

## Editor (L3)

- Painel de propriedades: família, tamanho, N/I/S, cor (`input type=color` + hex) para `Texto`/`CaixaDeTexto`;
  opacidade e "manter proporção" para `Imagem`; sem seleção, as seções "Fundo da página" e "Marca d'água".
- Paleta: "Imagem" abre o envio; as imagens já usadas no desenho podem ser reinseridas.
- Canvas: fundo, marca d'água, discos brancos e região do QR na mesma ordem do servidor; imagens carregadas
  pelo `HttpClient` (com token) como `blob:` URL, liberadas ao sair.
- `layout-aba`: "Editar no sistema" com a caixa "Recuperar textos e imagens do cartão" e confirmação; depois,
  navega ao editor, que mostra o resumo `recuperados` e os avisos. `partir-de-template` ganha a mesma caixa.

## Lotes e paralelismo

| Lote | Conteúdo | Depende de |
|---|---|---|
| L0 | Dockerfile, CI, fontes, chaves e portas de imagem | — |
| L1 | Esquema v2, domínio, validador, desenhista, testes de unidade | L0 |
| L2 | API de imagens, importar-de-arquivo, recuperação, job, testes | L1 |
| L3 | Editor Angular e mock | contratos |
| L4 | Ponta a ponta, e2e, guia, changelog, versão | L2, L3 |

L0 e L3 começam juntos; L1 depois de L0 (ainda em paralelo com L3); L2 depois de L1. Lotes simultâneos não
compartilham arquivos.

## Estratégia de testes

- **Unidade**: promoção v1→v2; esquema (cada campo novo); `fundo-escuro`, `imagem-ausente`, sublinhado na
  folga; master v1 byte a byte igual (SC-005, referência gerada **antes** de mudar o desenhista); pixels do
  disco branco; leitura sintética com fundo e marca d'água no máximo (SC-004); segmentação com OCR falso;
  adaptador do Tesseract com e sem binário; serviço e job com portas falsas.
- **Integração**: cada endpoint e linha de erro; outro cliente e unidade; transação de "Editar no sistema";
  ponta a ponta arquivo → editor → publicar → cartões → leitura (US1.5).
- **vitest**: estado, formulários, canvas, envio, confirmação, resumo, mock.
- **Playwright (local)**: enviar master sintético, "Editar no sistema", ajustar, publicar.

## Riscos

| Risco | Mitigação |
|---|---|
| Recuperação ruim em master digitalizado | melhor esforço; `recuperarConteudo` desligável; o master publicado não muda |
| Fundo ou marca d'água atrapalhando o alinhamento ou a leitura digitalizada | disco 1,6R, opacidade ≤ 0,5, testes com deslocamento; conferência e `alinhamento-fraco` |
| Importação acima de 60 s | orçamento de 45 s, 2 processos, sobra vira imagem |
| Editor diferente do master (fontes em dev sem `/fontes`) | `local()` e prévia do servidor |
| Fundo escuro em imagem (preto a 0,5 = cinza 127, tinta para o motor) derrubar alinhamento ou leitura | T012 usa o pior caso; se falhar, reduzir o máximo de opacidade é decisão do usuário (D4), registrada antes de mudar |
| Imagens órfãs no armazenamento | aceito; registrado no guia |
| Memória com várias imagens 4000 × 4000 | decodificar uma vez por desenho, como os logos; teste com o caso máximo de uma imagem |

## Complexity Tracking

Sem violações a justificar.
