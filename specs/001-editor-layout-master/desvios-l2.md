# Desvios do lote L2 (T021 a T034)

Os contratos e o `data-model.md` não foram alterados. O que segue é o que a implementação fez de diferente
ou além deles, para o L3/L4 e para a revisão.

## Fora de `Templates` e alterações no que veio do L1

- **`TipoJob.RenderizarDesenho`** em `src/SistemaCorrecao.Compartilhado/Jobs/Jobs.cs` (a tarefa T027 pede; a coluna
  `job.tipo` comporta o nome, sem migração).
- **`DesenhoLayout.ExigirRevisao` passou a público:** o serviço confere a revisão antes de validar e de gerar.
- **`VersaoLayout.SuperadoPeloMaster` ignora versões de origem `Desenho`:** um rascunho desenhado tem o próprio
  master e continua publicável depois de outro master ser promovido (caso de borda "rascunho antigo").

## Comportamento que o contrato não detalha

- **Template sem desenho possível** (não é `Prova` ou versão sem perfil): **todos** os endpoints de desenho
  respondem 409 `estado-invalido`, inclusive `GET /desenho` e `GET /desenho/previa`.
- **Ordem das recusas ao renderizar:** template em uso, revisão, geração ou extração em andamento, problemas.
- **`PUT /desenho` com o template em uso** é aceito (o contrato só recusa `renderizar`); nada impresso muda.
- **Publicar versão desenhada** confere também os **nomes** das flags, além das quantidades: se o cadastro mudou
  depois da geração, responde 409 com "O cadastro mudou depois desta geração.".
- **Gravação na renderização:** a versão é salva primeiro (é o que trava a segunda geração) e só então vão a foto
  do desenho, os logos e o job. Se o job não puder ser criado, a versão fica `Falhou`.
- **`qtdFlags` e `qtdCodigoDeficiencia` nas respostas** são os valores gravados (podem ser nulos), não os
  efetivos da versão.
- **Extração com quantidades informadas:** os nomes de flags e as letras do código só substituem os da versão
  quando a quantidade foi informada; sem ela, o pedido ao motor é o de antes.

## Conversão de layout (R9)

- O `Qr` é a região do layout, limitada a 300–1200 pontos; o raio, a 14–44.
- Quando o número da questão ou o rótulo de uma flag invadiria a folga de uma bolha, o QR ou a borda da página, a
  numeração da grade é desligada e o rótulo é estreitado (ou fica vazio). Sem isso o desenho importado nasceria
  com problema bloqueante.

## Leitura de cartão desenhado só com os componentes obrigatórios

No teste de ponta a ponta, um cartão com QR, campos, uma grade 2 × 10 em (400, 1600) e o quadro de flags, **sem
moldura, linha ou texto**, rasterizado do PDF gerado sem rotação nem deslocamento, alinhou com confiança 0,32 e
leu as questões deslocadas em três linhas. O cartão ficou em `RequerRevisao` (nada foi corrigido sozinho). Com
título, linha, moldura e instrução, o mesmo cartão é lido sem divergência, e é o que o teste usa
(`Desenhos.Adornos`).

O cartão mínimo do T018 (outra geometria) passa, então o resultado depende da posição das bolhas. O aviso
`alinhamento-fraco` cobre o caso, mas não impede publicar. **A decidir:** exigir alguma estrutura (tornar o aviso
bloqueante), o editor já criar o desenho com uma moldura, ou tratar no motor.

## Testes

- Os testes de integração do desenho estão em `tests/SistemaCorrecao.Testes.Integracao/Templates/`.
- Em US5.1, o "arquivo enviado" com 2 flags e sem código é um cartão desenhado e publicado no próprio teste.
- `CartaoGeradoSintetico` preenche e devolve o PDF com SkiaSharp, sem reusar `Leitura/Apoio`.
