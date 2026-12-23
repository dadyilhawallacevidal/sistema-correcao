# Resultado do quickstart (2026-12-23)

Ambiente: API em Development na porta 5000, com os jobs ligados; PostgreSQL 16 num contêiner próprio (porta 55432,
removido ao final); `ng serve` na 4200; Chromium do Playwright, janela de 1600 px. Todos os dados são fictícios.

Como foi feito: o passo 1 é o `ClientApp/e2e/desenho-de-cartao.e2e.ts`, versionado. Os passos 2 a 6 e 8 rodaram num
roteiro Playwright descartável (tela e API reais), não versionado.

## Preparação

`git submodule update --init`, `dotnet build` (sem avisos), testes de unidade e de integração, `npm ci`, `npm test`
e `npm run build`: verdes.

## Roteiro

| Passo | Resultado |
|---|---|
| 1. US1: criar, desenhar, publicar, ativar | **Passou.** Template de 40 × 4 com "Desenhar no sistema" leva direto ao editor, com 0 letras de código e as flags do padrão da versão (4). Os componentes obrigatórios foram apagados do desenho inicial e arrastados de novo, com o logo do cliente; salvar e recarregar mantém posições e tamanhos; a versão 1 nasce em rascunho sem mudar o master; publicar promove master e posições; ativar funciona. |
| 2. US1.8: enviar master | **Passou.** `PUT master` e `POST layouts` respondem 409 `estado-invalido` ("O cartão deste template é desenhado no sistema."); a tela não oferece envio nem extração. |
| 3. US2: texto sobre bolha | **Passou.** O salvar lista `folga-da-bolha` e destaca o texto; "Renderizar e extrair" recusa apontando "Texto" e nenhuma versão é criada; "Desfazer" e salvar zeram os problemas. |
| 4. US3: visual, zoom, encaixe, desfazer | **Passou.** Logo do cliente, caixa de texto, linha e retângulo arrastados; zoom 60% → 85% → 60%; encaixe de 5 mm (retângulo em X 124,98 mm, Y 75,02 mm); desfazer e refazer; versão gerada sem avisos. |
| 5. US4: partir da carga inicial | **Passou, com ressalva.** Carga `semed-manaus` (7 templates, sem masters); novo template com as quantidades do 32 (32 × 4, 4 flags, 10 letras) recebeu o desenho marcado "Importado de 32", sem problema bloqueante. **A versão gerada recebe `alinhamento-fraco` e não publica** (409, Revisão 2), porque o importado não traz moldura, linha nem texto; com uma linha incluída, publicou (200). |
| 6. US5: 1.2 com 2 flags e 0 de código | **Passou.** O master de um cartão desenhado com essas quantidades foi enviado como arquivo num template novo; a extração concluiu consistente, sem divergência, com 40 questões, 2 flags e 0 letras, e publicou. |
| 7. Imprimir, preencher, digitalizar e ler | **Não executado**: exige impressora e scanner. A leitura só está coberta por imagens sintéticas (`DesenhoDePontaAPontaTestes`, inclusive só com a moldura e a linha do desenho novo). |
| 8. Voltar para "Enviar arquivo" | **Passou.** Template publicado por desenho, sem uso em prova: origem trocada para arquivo, outro master (cinza liso) enviado e cartões de uma prova gerados. O PDF, conferido visualmente, sai com o cartão desenhado. |

## Critérios de sucesso

- **SC-001** (montar, gerar e publicar em até 15 minutos): **o tempo de uma pessoa não foi medido.** O fluxo
  automatizado leva cerca de 25 s, preparação dos dados incluída, o que só mostra que o sistema não é o gargalo.
  Falta um teste com usuário.
- **SC-007** (testes do fluxo de upload sem mudar o que verificam): **atendido.** As linhas alteradas em testes
  existentes são todas do fluxo desenhado; nenhuma verificação de upload, extração ou posições mudou.

## Capturas

Em `$HOME/.cache/l4-capturas/` (fora do repositório): `01-cadastro-desenhar-no-sistema`, `02-editor`,
`03-previa-com-bolhas`, `04-versao-publicada`, `05-recusa-texto-sobre-bolha`, `06-componentes-visuais`,
`07-importado`, `08-publicacao-barrada-alinhamento`.
