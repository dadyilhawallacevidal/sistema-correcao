# Requirements Quality Checklist: Editor de layout master

**Purpose**: conferir se os requisitos estão completos, claros, consistentes e verificáveis antes da implementação

**Created**: 2026-12-23

**Feature**: [spec.md](../spec.md)

**Spec auditado**: `spec.md` na versão de 2026-12-23 08:35 -03 (com a Revisão 1)

**Defaults assumidos na geração** (sem perguntas ao usuário): foco = **requisitos**; profundidade =
**padrão**; audiência = **desenvolvedores**. Marcação feita pelo agente autor após a verificação cruzada;
o revisor pode desmarcar.

## Completude

- [x] CHK001 Toda história tem prioridade, teste independente e cenários Given/When/Then [spec US1–US5]
- [x] CHK002 Cada componente pedido (QR, quadrado, caixa de texto com borda, linhas, logo, colunas, questões, textos, alternativas) tem requisito e campos no contrato [FR-006, FR-007, desenho-v1]
- [x] CHK003 Os dois caminhos de origem do master (upload mantido e desenho) têm regra de convivência, inclusive na impressão depois de trocar a origem [FR-001–FR-003, FR-013, Edge Cases]
- [x] CHK004 Reaproveitamento de layouts existentes cobre desenho e geometria sem desenho, com a origem da região do QR e das posições [FR-014, FR-015]
- [x] CHK005 Permissão, isolamento e auditoria estão especificados [FR-017–FR-019]
- [x] CHK006 Valores iniciais das quantidades estão definidos para template desenhado, enviado e preexistente [FR-016, data-model]

## Clareza e medida

- [x] CHK007 Limites numéricos definidos (quantidades, faixas, distâncias, folgas, tolerâncias) [desenho-v1, api-desenho]
- [x] CHK008 "Componentes obrigatórios" (inclusive quando o código é obrigatório) e "problema bloqueante" × "aviso" estão enumerados [desenho-v1 Regras, api-desenho Avisos]
- [x] CHK009 Critérios de sucesso têm número e forma de verificação [SC-001–SC-007]
- [x] CHK010 Unidade, números inteiros, arredondamento, traço, texto, cinza, ordem de pintura e o que conta como tinta estão definidos [desenho-v1]

## Consistência

- [x] CHK011 Nomes de campos, códigos de erro e enums iguais entre spec, data-model, contratos e tarefas
- [x] CHK012 Momento em que o master desenhado passa a valer e o master usado na impressão são os mesmos em todos os artefatos [Clarifications, research R5, data-model, FR-013]
- [x] CHK013 Os limites do desenho admitem os layouts em uso: os 18 embutidos de prova convertem sem problema bloqueante [research R9 e R11, SC-004]
- [x] CHK014 A migração gerada com SQL de dados está de acordo com a constituição [data-model, constituição V 1.1.0]
- [x] CHK015 Decisões do orquestrador e do agente estão separadas e com base [spec Clarifications]

## Cobertura de exceções

- [x] CHK016 Concorrência, template em uso, falha do job e cadastro alterado depois de renderizar estão especificados [Edge Cases]
- [x] CHK017 Ausência de logo e formato não suportado têm comportamento definido [US3.3]
- [x] CHK018 Cada requisito funcional aparece em ao menos uma tarefa [tasks Cobertura]

## Pendências de decisão do usuário (não bloqueiam)

- Logo só em SVG: exigir PNG/JPEG (adotado) ou aceitar SVG com dependência nova.
- Todos os quatro campos do aluno obrigatórios (adotado) ou permitir cartão sem algum deles.
- Letras das alternativas sempre A.. (adotado) ou rótulos diferentes.
