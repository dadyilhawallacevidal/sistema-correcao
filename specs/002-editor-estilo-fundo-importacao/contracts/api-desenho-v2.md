# Contrato: API do desenho, feature 002 (só o novo e o alterado)

Base: [api-desenho.md](../../001-editor-layout-master/contracts/api-desenho.md). Mesmas convenções e políticas
(escrita: `AdminCliente` sem restrição de unidade; leitura: `Operador`).

## Novos

| Método e rota | Perfil | Sucesso |
|---|---|---|
| `POST /templates/{id}/desenho/imagens` | AdminCliente | 201 `ImagemDoDesenhoResponse` + `Location` |
| `GET /templates/{id}/desenho/imagens/{imagemId}` | Operador | 200 bytes (`image/png` ou `image/jpeg`), `private` |
| `DELETE /templates/{id}/desenho/imagens/{imagemId}` | AdminCliente | 204 |
| `POST /templates/{id}/desenho/importar-de-arquivo` | AdminCliente | 200 `DesenhoResponse` |

```jsonc
// POST imagens: multipart/form-data, parte "arquivo", PNG ou JPEG, até 5 MB, lado até 4000 px
{ "imagemId": "7b1c9c0e-…", "largura": 800, "altura": 400 }

// POST importar-de-arquivo
{ "revisao": 0,                 // 0 = não há desenho
  "versaoLayout": 3,            // opcional: publicada, senão a mais recente com master
  "recuperarConteudo": true }   // opcional, padrão true
```

| Situação | Status e `codigo` |
|---|---|
| imagem: não é PNG nem JPEG | 415 `tipo-nao-suportado` |
| imagem: acima de 5 MB | 413 |
| imagem: ilegível ou lado fora de 1..4000 | 400 `validacao` (`errors.arquivo`) |
| imagem: template com origem `Arquivo` ou não desenhável (envio e exclusão) | 409 `estado-invalido` |
| `DELETE` de imagem referenciada pelo desenho salvo | 409 `estado-invalido` |
| `GET`/`DELETE` de imagem inexistente; template de outro cliente | 404 `nao-encontrado` |
| importar: origem já é `Desenho`; template em uso; não é Prova 1.0–1.4 | 409 `estado-invalido` |
| importar: `versaoLayout` inexistente | 404 `nao-encontrado` |
| importar: versão `Extraindo`/`Falhou`, sem layout ou sem master; ou nenhuma serve | 409 `estado-invalido` |
| importar: layout que não vira desenho válido | 409 `estado-invalido` |
| importar: `revisao` diferente | 409 `conflito` |

`GET` de imagem não depende da origem do template.

## Alterados

| Rota | Mudança |
|---|---|
| `GET /templates/{id}/desenho` e respostas com `DesenhoResponse` | `documento` sempre v2; `problemas` ganha `fundo-escuro` e `imagem-ausente` |
| `PUT /templates/{id}/desenho` | aceita v1 e v2 ([desenho-v2.md](./desenho-v2.md)) |
| `GET …/desenho/previa` | imagem ausente sai como caixa vazia (fundo/marca ausente: nada); colorida quando o documento usa cor |
| `POST …/desenho/renderizar` | copia as imagens para a versão |
| `POST …/desenho/importar-de/{origemTemplateId}` | corpo ganha `recuperarConteudo` (opcional, padrão `true`); copia as imagens do desenho de origem |

`DesenhoResponse` ganha dois campos, presentes só nas duas rotas de importação (`null` nas demais):

```jsonc
"recuperados": { "textos": 9, "imagens": 2, "linhas": 3, "retangulos": 1, "ignorados": 0 },
"avisos": [ { "codigo": "ocr-indisponivel", "mensagem": "…" } ]
```

`recuperados` é `null` quando nada foi segmentado (cópia de desenho, `recuperarConteudo: false`, sem master).

## Auditoria

`Alteracao`: `template {codigoQr}: imagem enviada | imagem apagada | cartão de arquivo levado ao editor,
layout {v}`. Sem nome de arquivo e sem texto do cartão.
