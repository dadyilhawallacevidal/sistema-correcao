# Desvios do lote L1 (T005 a T020)

Os contratos e o `data-model.md` não foram alterados. O que segue é o que a implementação fez de diferente
ou além deles, para o L2 e para a revisão.

## Leitura sintética (T018)

Os três desenhos de SC-003, o código de deficiência, o cartão mínimo, os extremos de raio e traço e a letra na
bolha passam. Nenhum limite do contrato foi estreitado. O que não passou é do alinhamento do motor 0.3.0
(vale para qualquer template, não só o desenhado):

1. **Deslocamento de ±150 pontos não é garantido.** A busca inicial do motor varre ±14 pixels a 1/8 da
   resolução (cerca de 110 pontos, já somado o que a escala desloca). Os testes usam ±100 pontos.
2. **Cartão em branco com escala entre duas candidatas** (0,98 ou 1,02; o motor testa de 4 em 4 %) pode não
   alinhar. O cartão preenchido alinha nessas escalas.
3. **Extremos de raio (14 e 44):** pouca estrutura para o alinhamento. Os testes usam scan reto, giro de
   0,2 grau e folha a 40 pontos; em deslocamentos de 100 pontos apareceram falhas isoladas. Raios 18 a 23
   passaram nas mesmas condições em que 14, 20, 36 e 44 falharam uma vez: não há um corte de raio que resolva.

Em todos os casos observados a leitura veio com confiança baixa (o cartão vai para revisão), não como resposta
errada silenciosa. Sugestão para uma próxima versão do motor: ampliar a janela inicial e incluir 0,98 e 1,02
nas escalas candidatas (ou começar a pirâmide pelo afim).

## Esquema e validação

- **Tetos que o contrato não traz** (entrada absurda dá erro por campo em vez de estourar conta ou memória):
  coordenadas de −10000 a 10000, passos de 0 a 10000, lados de 1 a 10000; `id` de elemento com até 40
  caracteres; `nome` de flag com até 60.
- **Desenho muito além do possível:** com mais de 6000 bolhas em grades o validador não faz as conferências de
  geometria (quadráticas), e com mais de 1000 questões não monta a lista de numeração. As regras de quantidade
  e numeração continuam acusando.

## Renderização e conferência

- **`IDesenhistaDeMaster.MedirTextos(documento, logos = null)`** ganhou o parâmetro opcional `logos`: com ele a
  tinta do logo é a imagem encaixada; sem ele, a caixa do elemento.
- **Master em tons de cinza:** o logo do cliente ou da empresa sai sem cor.
- **Anel sobre bolha de questão dentro de caixa de texto ou logo** continua no agrupamento da conferência; só
  os anéis soltos dentro dessas caixas são ignorados.
- **`GeometriaGerada.RaioBolha`:** campo a mais, para o `TemplateLayout` levar o raio do desenho.
