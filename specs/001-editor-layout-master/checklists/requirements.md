# Requirements Quality Checklist: Editor de layout master

**Purpose**: conferir se os requisitos estão completos, claros, consistentes e verificáveis antes da implementação

**Created**: 2026-12-23

**Feature**: [spec.md](../spec.md)

**Defaults assumidos na geração** (sem perguntas ao usuário): foco = **requisitos**; profundidade =
**padrão**; audiência = **desenvolvedores**. Marcação feita pelo agente autor após a verificação cruzada;
o revisor pode desmarcar.

## Completude

- [x] CHK001 Toda história tem prioridade, teste independente e cenários Given/When/Then [spec US1–US5]
- [x] CHK002 Cada componente pedido (QR, quadrado, caixa de texto com borda, linhas, logo, colunas, questões, textos, alternativas) tem requisito e campos no contrato [FR-006, FR-007, desenho-v1]
- [x] CHK003 Os dois caminhos de origem do master (upload mantido e desenho) têm regra de convivência [FR-001–FR-003]
- [x] CHK004 Reaproveitamento de layouts existentes cobre desenho e geometria sem desenho [FR-014, FR-015]
- [x] CHK005 Permissão, isolamento e auditoria estão especificados [FR-017–FR-019]

## Clareza e medida

- [x] CHK006 Limites numéricos definidos (quantidades, faixas, folgas, tolerâncias) [desenho-v1, api-desenho]
- [x] CHK007 "Componentes obrigatórios" e "problema bloqueante" × "aviso" estão enumerados [desenho-v1 Regras, api-desenho Avisos]
- [x] CHK008 Critérios de sucesso têm número e forma de verificação [SC-001–SC-007]
- [x] CHK009 Unidade de coordenadas e a relação com mm estão definidas [desenho-v1]

## Consistência

- [x] CHK010 Nomes de campos, códigos de erro e enums iguais entre spec, data-model, contratos e tarefas
- [x] CHK011 Momento em que o master desenhado passa a valer é o mesmo em todos os artefatos [Clarifications, research R5, data-model, FR-013]
- [x] CHK012 Decisões do orquestrador e do agente estão separadas e com base [spec Clarifications]

## Cobertura de exceções

- [x] CHK013 Concorrência, template em uso, falha do job e cadastro alterado depois de renderizar estão especificados [Edge Cases]
- [x] CHK014 Ausência de logo e formato não suportado têm comportamento definido [US3.3]
- [x] CHK015 Cada requisito funcional aparece em ao menos uma tarefa [tasks Cobertura]

## Pendências de decisão do usuário (não bloqueiam)

- Logo só em SVG: exigir PNG/JPEG (adotado) ou aceitar SVG com dependência nova.
- Todos os quatro campos do aluno obrigatórios (adotado) ou permitir cartão sem algum deles.
- Letras das alternativas sempre A.. (adotado) ou rótulos diferentes.
