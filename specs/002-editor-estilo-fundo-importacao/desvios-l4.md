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

- **Numeração duplicada.** Nos masters reais o número fica a mais de um passo e meio da bolha, numa faixa cinza. A
  faixa examinada tem 2,5 passos (ou 9 raios) à esquerda e sobra 0,75 passo de questão acima e abaixo; dentro dela
  saem só o bloco cinza estreito (até 5 raios de largura, achado pelo tom, à parte do preto) e os componentes com até
  1,8 raio de altura e 5 de largura. Linhas, molduras, figuras e textos maiores ficam.
- **Faixas cinzas viravam riscos.** A detecção de linhas fatiava o bloco preenchido em colunas. Bloco mais grosso que
  um traço e com 60% de tinta ou mais sai antes, como `Imagem`, sem OCR. O piso do limiar subiu de 180 para 190,
  porque o cinza dos cartões (179) ficava encostado nele.
- **Rótulos das flags saíam com o nome padrão.** A faixa à direita de cada bolha é lida por OCR (recorte em preto e
  branco: sobre o cinza o colorido não era lido) e vira o `rotulo` da flag; vai até onde a tinta acaba, com vão
  máximo de 16 px, para pegar rótulo comprido e o resto da linha cinza.

## Arquivos além dos citados nas tarefas

- `ClientApp/e2e/apoio.ts` (novo): o que os dois e2e de desenho compartilham; `desenho-de-cartao.e2e.ts` passou a
  usá-lo.
- `tests/…Integracao/Templates/ApoioDePontaAPonta.cs` (novo): leitura e jobs comuns aos dois testes de ponta a ponta.
- O mock não simula `importacao-expirou`; a mensagem é coberta por specs com o serviço substituído.

## Limitações conhecidas (não tratadas)

- **Texto dentro de bloco preenchido** vem como parte da imagem, sem edição.
- **Vão largo no meio de um rótulo** (mais de 16 px) corta o rótulo ali, e o resto vira um `Texto` solto.
- **Faixa da numeração:** letra solta, sinal ou bloco cinza estreito que não seja número, ali dentro, também se
  perde.
- **Região do QR:** o texto e a moldura vizinhos podem sair sobrepostos no cartão 1.1.
- **Extração do master enviado** conta letras redondas como bolha isolada: nos cartões reais 1.1, o "O" de um título
  vira uma terceira flag e a extração falha com o padrão de 2. Comportamento do motor, anterior a esta feature. Com 3
  flags a falsa recebe o rótulo lido ao lado dela ("DE", do título).
- **Bloco escuro maciço** num cartão desenhado (um logo quadrado preto) pode desalinhar a leitura; o cartão vai para
  revisão.
- **Caixa de texto baixa demais** não imprime a linha que não cabe (aviso `texto-cortado`, não bloqueante).
- O e2e da feature 002 não preenche nem lê cartões; a leitura é coberta pela integração.
