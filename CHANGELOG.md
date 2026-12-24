# Changelog

## 0.4.1 (2026-12-23)

### Adicionado

- A grade de questões tem fundo cinza atrás dos números, cor das bolhas e cor dos números; flags e código de
  deficiência têm cor das bolhas. Cor clara demais é recusada (`cor-bolha-clara`).
- "Editar no sistema" e "Partir de um template existente" recuperam do master a letra dentro da bolha, o fundo da
  numeração e as cores.

### Corrigido

- "Editar no sistema" e "Partir de um template existente" voltam a recuperar o conteúdo quando o master foi enviado
  depois da versão (carga inicial) ou reenviado: o master é conferido pelas bolhas do layout (`master-conferido`).
  Só um master de outro cartão fica com `master-diferente`, agora com a orientação do que fazer.
- A grade não perde mais a numeração (nem o fundo cinza) quando a bolha A de um trecho do layout está um ponto fora
  do passo, como na última coluna de um cartão de 40 questões com alternativas diferentes.

## 0.4.0 (2026-12-23)

Estilo de texto, fundo, marca d'água e recuperação do master (`specs/002-editor-estilo-fundo-importacao`).

- Textos com família (DejaVu e Liberation), tamanho, negrito, itálico, sublinhado e cor, desenhados no editor com as
  mesmas fontes do cartão impresso.
- Fundo da página (cor ou imagem) e marca d'água, com limpeza branca em volta das bolhas e conferência que bloqueia a
  publicação quando a leitura ficaria comprometida.
- Imagens do template: enviar, inserir, usar como fundo ou marca d'água e apagar as que não estão em uso.
- "Editar no sistema": o cartão enviado como arquivo vai para o editor com bolhas, textos, imagens, linhas e
  retângulos recuperados (melhor esforço, com OCR em português). "Partir de um template existente" também recupera.
- Documento de desenho na versão 2; os desenhos da 0.3.0 abrem e geram o mesmo master.

### Limitações conhecidas

- O fundo precisa ser claro: cor com luminância a partir de 0,85; imagem preta com as opacidades padrão é recusada
  (`fundo-escuro`).
- Cartões da versão 1.1: a extração do master enviado pode ler o "O" de "FOLHA" como bolha e criar uma flag falsa
  (comportamento do motor anterior a esta versão).
- Na recuperação, texto dentro de faixa preenchida vem como imagem, sem edição, e texto pode sair sobreposto a
  molduras e linhas vizinhas.
- Na faixa à esquerda das colunas numeradas, o que tiver tamanho de número (inclusive letras soltas e blocos cinza
  estreitos) é tratado como numeração e não é recuperado.
- `GET /fontes/{arquivo}.ttf` fica fora de `/api/v1` e é anônimo, porque o CSS não manda o token.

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
