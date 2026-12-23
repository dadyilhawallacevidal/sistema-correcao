# Leitura e recuperação — Checklist de qualidade dos requisitos

**Purpose**: revisar se os requisitos que protegem a leitura e os da recuperação estão claros e completos
**Created**: 2026-12-23
**Feature**: [spec.md](../spec.md)

Respostas assumidas (subagente sem usuário): foco em leitura do cartão e importação; profundidade padrão;
audiência: revisor de pares. **Review Ownership**: artefato do revisor; marcar `[x]` só na revisão.

## Proteção da leitura

- [ ] CHK001 A ordem de pintura define sem ambiguidade o que a limpeza branca cobre e o que não cobre? [Clarity, Spec §FR-007]
- [ ] CHK002 O raio da limpeza (1,6R) está consistente com `folga-da-bolha` e com o anel do motor? [Consistency, Spec §D4, Research §R5]
- [ ] CHK003 A luminância mínima do fundo tem fórmula definida? [Measurability, Contrato desenho-v2]
- [ ] CHK004 Há critério para a opacidade máxima da imagem de fundo se a leitura sintética falhar? [Gap, Plan §Riscos]
- [ ] CHK005 Está definido se a conferência bloqueia a publicação com fundo ou marca d'água? [Ambiguity, Spec §D4]
- [ ] CHK006 Fundo e marca d'água estão fora das regras de tinta e de `alinhamento-fraco` de forma explícita? [Completeness, Research §R5]

## Recuperação

- [ ] CHK007 As áreas removidas antes da segmentação estão todas enumeradas? [Completeness, Spec §FR-018]
- [ ] CHK008 "Versão com master" está definida para cada origem de versão? [Clarity, Spec §Clarifications]
- [ ] CHK009 O comportamento de cada falha (sem OCR, tempo esgotado, excedente, erro) tem aviso próprio? [Coverage, Data model]
- [ ] CHK010 O limite de 150 regiões e o de 200 componentes têm critério de qual fica? [Clarity, Research §R9]
- [ ] CHK011 SC-003 define o que conta como texto correto? [Measurability, Spec §SC-003]

## Compatibilidade

- [ ] CHK012 "Idêntico ao da 0.3.0" diz o que é comparado (pixels) e quando a referência é gerada? [Measurability, Tasks T006]
- [ ] CHK013 A promoção v1→v2 cobre rascunhos, fotos de versões e clientes antigos? [Coverage, Research §R7]

## Revisão 1

- [ ] CHK014 A regra de bloqueio diz para quais documentos e quais avisos vale, e onde o campo é decidido? [Clarity, Spec §FR-026]
- [ ] CHK015 A medida do escurecimento composto define a conversão para cinza, o percentil e o limite? [Measurability, Contrato desenho-v2]
- [ ] CHK016 Os limites de imagens têm erro ou problema próprio e teste do pior caso? [Coverage, Spec §FR-028]
- [ ] CHK017 Prazo, concorrência e limpeza da importação têm teste? [Coverage, Spec §FR-021, §FR-031]

CHK004 e CHK005 foram respondidos pela Revisão 1 (FR-027 e FR-026); a marcação é do revisor.
