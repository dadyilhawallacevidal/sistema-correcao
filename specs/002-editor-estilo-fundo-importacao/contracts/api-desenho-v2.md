# Contrato: API do desenho, feature 002 (só o novo e o alterado)

Base: [api-desenho.md](../../001-editor-layout-master/contracts/api-desenho.md). Mesmas convenções e políticas
(escrita: `AdminCliente` sem restrição de unidade; leitura: `Operador`).

## Novos

| Método e rota | Perfil | Sucesso |
|---|---|---|
| `GET /templates/{id}/desenho/imagens` | Operador | 200 `ImagemDoDesenhoResponse[]` |
| `POST /templates/{id}/desenho/imagens` | AdminCliente | 201 `ImagemDoDesenhoResponse` + `Location` |
| `GET /templates/{id}/desenho/imagens/{imagemId:guid}` | Operador | 200 `image/png`, `private` |
| `DELETE /templates/{id}/desenho/imagens/{imagemId:guid}` | AdminCliente | 204 |
| `POST /templates/{id}/desenho/importar-de-arquivo` | AdminCliente | 200 `DesenhoResponse` |
| `GET /fontes/{arquivo}.ttf` (fora de `/api/v1`: arquivo estático, desvio registrado) | anônimo | 200 `font/ttf`; só os 24 nomes de research R2, senão 404 |

`POST imagens` tem `[RequestSizeLimit(5 MB + 64 KB)]`: o arquivo é limitado a 5 MB e a margem é a do envelope
multipart, como no envio de master.

```jsonc
// ImagemDoDesenhoResponse (POST devolve um; GET, a lista)
{ "imagemId": "7b1c9c0e-…", "largura": 800, "altura": 400, "bytes": 51234, "referenciada": false }

// POST imagens: multipart/form-data, parte "arquivo", PNG ou JPEG (pela assinatura), até 5 MB, lado até 4000 px

// POST importar-de-arquivo
{ "revisao": 0,                 // 0 = não há desenho
  "versaoLayout": 3,            // opcional: publicada, senão a mais recente do master atual, senão a mais recente com layout
  "recuperarConteudo": true }   // opcional, padrão true
```

| Situação | Status e `codigo` |
|---|---|
| imagem: não é PNG nem JPEG (GIF, WEBP, BMP…) | 415 `tipo-nao-suportado` |
| imagem: acima de 5 MB | 413 |
| imagem: ilegível ou lado fora de 1..4000 | 400 `validacao` (`errors.arquivo`) |
| imagem: 21ª do template | 400 `limite-imagens` |
| imagem: template com origem `Arquivo` ou não desenhável (envio e exclusão) | 409 `estado-invalido` |
| `DELETE` de imagem referenciada pelo desenho salvo | 409 `estado-invalido` |
| imagem inexistente; template de outro cliente | 404 `nao-encontrado` |
| importar: origem já é `Desenho`; template em uso; sem master; não é Prova 1.0–1.4 | 409 `estado-invalido` |
| importar: `versaoLayout` inexistente | 404 `nao-encontrado` |
| importar: versão `Extraindo`/`Falhou` ou sem layout; ou nenhuma serve | 409 `estado-invalido` |
| importar: layout que não vira desenho válido | 409 `estado-invalido` |
| importar: letras de código da geometria incompatíveis com o cadastro | 400 `codigo-deficiencia-invalido` |
| importar: `revisao` diferente | 409 `conflito` |
| importar (também `importar-de` com recuperação): outra importação em andamento | 503 `importacao-em-andamento` |
| importar (as duas rotas): passou do prazo total de 60 s (nada é gravado) | 503 `importacao-expirou` |
| publicar: aviso `alinhamento-fraco` (001) | 409 `alinhamento-fraco` |
| publicar: outro aviso com `bloqueante` | 409 `conferencia-reprovada` (`errors.avisos`) |

`GET` de imagem não depende da origem do template.

## Alterados

| Rota | Mudança |
|---|---|
| Respostas com `DesenhoResponse` | `documento` sempre v2; `problemas` ganha `fundo-escuro`, `imagem-ausente`, `imagens-excessivas` |
| `PUT /templates/{id}/desenho` | aceita v1 e v2 ([desenho-v2.md](./desenho-v2.md)) |
| `GET …/desenho/previa` | imagem ausente sai como caixa vazia (fundo/marca ausente: nada); colorida quando usa cor |
| `POST …/desenho/renderizar` | copia as imagens para a versão |
| `POST …/desenho/importar-de/{origemTemplateId}` | corpo ganha `recuperarConteudo` (padrão `true`); copia as imagens; moldura e linha só sem estrutural recuperado |
| `GET /templates/{id}/layouts/{v}` | cada item de `avisos[]` ganha `bloqueante` |
| `GET /templates/{id}/layouts` | `bloqueios[]` passa a incluir os códigos dos avisos bloqueantes |
| `POST …/publicar` | recusa conforme a tabela acima |

`DesenhoResponse` ganha, preenchidos só nas duas rotas de importação (`null`/vazio nas demais):

```jsonc
"recuperados": { "textos": 9, "imagens": 2, "linhas": 3, "retangulos": 1, "ignorados": 0 },  // null se nada foi segmentado
"avisos": [ { "codigo": "ocr-indisponivel", "mensagem": "…" } ]
```

Avisos sobre o master (com `recuperarConteudo`), pelo `MasterHash` da versão em relação ao do template:

| `codigo` | Quando | Conteúdo |
|---|---|---|
| (nenhum) | hash igual | recuperado |
| `master-conferido` (informativo, 0.4.1) | hash nulo ou diferente, e ≥ 98% das bolhas do layout a até 0,5 raio de um anel do master, com os anéis que sobram em no máximo 10% do total do layout | recuperado |
| `master-diferente` | hash nulo ou diferente, sem essa correspondência (ou a detecção falhou) | só a geometria |
| `master-indisponivel` | a origem não tem master | só a geometria |

## Auditoria

`Alteracao`: `template {codigoQr}: imagem enviada | imagem apagada | cartão de arquivo levado ao editor,
layout {v}`. Sem nome de arquivo e sem texto do cartão.
