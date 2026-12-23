# Desvios do lote L3 (frontend)

## Arquivos fora do touch-list

| Arquivo | Motivo |
|---|---|
| `ClientApp/src/app/mock/piloto/imagens.mock.ts` | Imagens dos mocks, para não inflar `desenhos.mock.ts` |
| `desenho/estado/imagens-do-editor.ts` | Lista e URLs `blob:` compartilhadas pela paleta, painel, página e lista de problemas |
| `features/templates/services/importacao-recente.ts` | O `GET` do desenho não repete `recuperados` nem avisos: leva o resumo do "Editar no sistema" até o editor |
| `ClientApp/src/assets/familias-de-fonte.json`, `ClientApp/tsconfig.json` | Lista fechada de famílias e `resolveJsonModule` |
| `desenho/utils/elementos.ts` | Também em T029/T030 (famílias, imagens referenciadas) |

Os mocks ficam em `src/app/mock/piloto/`, não em `core/mock/piloto/`.

## O que o mock não simula

- Não mede a camada composta: `fundo-escuro` só pela cor de fundo.
- Não procura anel impresso nem lê bolhas: texto do desenho com "conferir" gera um aviso
  `bolha-nao-detectada` (bloqueante quando há fundo, marca ou imagem).
- A recuperação é fixa (2 textos, 1 linha, 1 retângulo, 1 imagem, 1 ignorado), sem OCR.
- 503 `importacao-em-andamento` não é simulado (coberto por spec com o serviço substituído).

## Editor

- A tinta da `Imagem` usada no encaixe e nos contornos é a caixa toda, sem ajustar à proporção.
- "Editar no sistema" não envia `versaoLayout`: vale o padrão do servidor (publicada, senão a mais recente).
- `ng lint` não existe no projeto: `npm run lint` não foi rodado.

## Revisão do lote

- `master-diferente` no mock é uma marca na versão (`masterTrocado`), posta ao enviar outro master ou ao
  publicar um desenho; não há comparação de hash.
- `desenho/utils/igualdade.ts` (novo): comparação de documento que ignora a ordem das chaves.
