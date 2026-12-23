# Desvios e limites do lote L3 (editor em Angular)

Nenhum campo ou endpoint foi criado fora de `contracts/desenho-v1.md` e `contracts/api-desenho.md`.

## Infraestrutura compartilhada tocada

- `ClientApp/src/app/mock/apoio-mock.ts` e `mock-api.ts`: `PedidoPiloto` ganhou `logos()`, usado pelo mock para
  preencher `DesenhoResponse.logos`.
- `ClientApp/src/app/mock/piloto/`: os helpers de PNG e o desenho do cartão foram para arquivos próprios
  (`png.mock.ts`, `desenho-png.mock.ts`, `problemas-desenho.mock.ts`, `perfil.mock.ts`, `desenhos.mock.ts`).
- `ClientApp/package.json`: `@angular/cdk` ^22.3.4.

## O mock é mais simples que o contrato (o servidor real decide)

- Problema `agrupamento` não é calculado (depende do agrupamento do motor).
- Avisos que dependem de detecção de anéis não são emitidos: `bolha-nao-detectada`, `centro-deslocado`,
  `anel-nao-previsto` e `quantidades-da-deteccao`. Saem `alinhamento-fraco`, `perto-da-margem` e `texto-cortado`.
- A prévia e o master do mock não têm fontes: textos aparecem como barras cinza e os logos como regiões vazias.
- `importar-de` de um layout publicado é aproximado: não garante a tolerância de 2 pontos por bolha (US4.2), que é
  responsabilidade do servidor.
- Um job de renderização com "falhar" no motivo termina em `Falhou` (só no mock, para exercitar a tela).

## Editor: escolhas de interface

- A quebra de linha dos textos na tela é estimada (sem métricas de fonte do servidor); a prévia do servidor é a
  referência visual.
- Medidas em mm no painel, inclusive raio e traço da bolha; só o campo alterado é convertido para pontos, para a
  ida e volta não mudar valores que ninguém editou.
- As alças de grade, quadro de flags e código alteram os passos entre bolhas (não o raio nem as quantidades).

## Fica para o L4

- O editor só é alcançado pela URL `/templates/{id}/desenho` até o botão "Abrir editor" (T049) e o redirecionamento
  do cadastro (T048).
- A lista de versões ainda rotula a origem `Desenho` como "Extração" (T050).
