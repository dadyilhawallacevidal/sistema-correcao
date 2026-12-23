# Changelog

## 0.3.0 (2026-12-23)

Editor de layout master (`specs/001-editor-layout-master`).

- Template com origem do master "Desenhar no sistema": editor com componentes arrastáveis (QR Code, campos do aluno,
  grades de questões, flags, código de deficiência, textos, formas e logos), prévia, geração em segundo plano e
  publicação que promove o master e as posições.
- Partir de um template existente: cópia do desenho ou conversão do layout publicado, já com a estrutura de
  alinhamento.
- Motor OMR 0.3.0 (referência de alinhamento e detecção de bolhas do master gerado).
- Alinhamento fraco bloqueia a publicação da versão desenhada.
- Quantidades de flags e de letras do código de deficiência no cadastro do template, respeitadas na extração.
- A prévia volta a usar o master enviado depois da carga inicial ou reenviado.

## 0.2.1 (2026-12-22)

Correções da revisão final do piloto.

- Encerrar o simulado com leitura em andamento não apaga notas.
- Usuário de unidade: unidades do simulado, resumo sem participantes e estado do lote.
- Lote: falha ao enfileirar a leitura é compensada e página que não renderiza não muda o total.
- Cartão que nasce em revisão recebe a correção.

## 0.2.0 (2026-12-22)

Piloto do sistema novo.

- Identidade e acesso multi-tenant: empresas, clientes, unidades, usuários e vínculos.
- Módulos Cadastros, Templates, Avaliações, Leitura (motor OMR 0.2.0) e Resultados.
- ClientApp Angular alinhado à API, sobre PostgreSQL.
