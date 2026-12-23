# Desvios e decisões — lote L4 (integração L2 + L3, ponta a ponta e release)

## Itens da revisão do L2 aplicados neste lote

| # | Item | Onde |
|---|---|---|
| 1 | A compensação de falha ao salvar só apaga arquivos de `imagemId` novo da requisição; toda gravação de imagem toma a trava do template | `TravasPorTemplate.cs` (novo), `ImportacaoDeDesenho.cs`, `DesenhoService.cs`, `ImagensService.cs` |
| 2 | Estouro dos 60 s vira 503 `importacao-expirou` | `Erros.cs`, `DesenhoService.cs`, `api-desenho-v2.md`, `importacao-recente.ts`, `editar-no-sistema` e `partir-de-template` |
| 3 | Contagem de imagens rechecada dentro da trava | `ImagensService.cs`, `ImportacaoDeDesenho.cs` |
| 4 | Apagar arquivo depois do commit é melhor esforço, com aviso no log e auditoria gravada | `ImagensDoDesenhoHelper.cs`, `DesenhoService.cs`, `ImagensService.cs` |
| 5 | Restaurar versão desenhada não toma o semáforo do OCR | `DesenhoService.cs` |
| 6 | Repetir a cópia da mesma origem reaproveita a imagem quando os bytes são iguais (SHA-256) | `DesenhoService.cs` |
| 7 | Integração: 409 (`Extraindo`, `Falhou`, layout que não vira desenho, template não desenhável), 503 determinístico, falha ao salvar e `perfil-alterado` | `ImportarDeArquivoTestes.cs` |

## Achados da integração

- **O editor cortava palavras que o servidor imprime na mesma linha.** A quebra usava largura média de caractere;
  aparecia nos textos recuperados, de caixa justa. Agora mede com a fonte do cartão (`desenho/utils/geometria.ts`).
- **Nos masters reais, a recuperação perdia quase todo o texto.** Caixas que se cruzavam se uniam em cadeia numa
  região do tamanho da página, que encostava nas bolhas e era descartada inteira. A união agora para em 400 px de
  altura (`SegmentadorDeMaster.cs`, com teste que falha sem a correção). Os masters sintéticos não pegavam isso.

## Arquivos além dos citados nas tarefas

- `ClientApp/e2e/apoio.ts` (novo): o que os dois e2e de desenho compartilham; `desenho-de-cartao.e2e.ts` passou a
  usá-lo.
- `tests/…Integracao/Templates/ApoioDePontaAPonta.cs` (novo): leitura e jobs comuns aos dois testes de ponta a ponta.
- O mock não simula `importacao-expirou`; a mensagem é coberta por specs com o serviço substituído.

## Limitações conhecidas (não tratadas)

- **Bloco preenchido** (faixa cinza de cabeçalho ou de numeração) vira um conjunto de `Linha`s pretas, e o texto
  dentro dele se perde.
- **Numeração fora da faixa mascarada** é recuperada como imagem e duplica a que a grade imprime.
- **Rótulos das flags** saem com os nomes padrão, não com os do cartão enviado.
- **Extração do master enviado** conta letras redondas como bolha isolada: nos cartões reais 1.1, o "O" de um título
  vira uma terceira flag e a extração falha com o padrão de 2. Comportamento do motor, anterior a esta feature.
- **Bloco escuro maciço** num cartão desenhado (um logo quadrado preto) pode desalinhar a leitura; o cartão vai para
  revisão.
- **Caixa de texto baixa demais** não imprime a linha que não cabe (aviso `texto-cortado`, não bloqueante).
- O e2e da feature 002 não preenche nem lê cartões; a leitura é coberta pela integração.
