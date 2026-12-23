# Contrato: API do desenho de layout

Acrescenta ao contrato do piloto. Mesmas convenções: `/api/v1`, cliente ativo obrigatório
(`[ExigeClienteAtivo]`), problem details, 404 para recurso de outro cliente. Escrita: política
`AdminCliente` e sem restrição de unidade. Leitura: política `Operador`.

## Endpoints novos

| Método e rota | Perfil | Sucesso |
|---|---|---|
| `GET /templates/{id}/desenho` | Operador | 200 `DesenhoResponse` |
| `PUT /templates/{id}/desenho` | AdminCliente | 200 `DesenhoResponse` |
| `GET /templates/{id}/desenho/previa` | Operador | 200 `image/png` (largura 1240), `private, no-store` |
| `POST /templates/{id}/desenho/renderizar` | AdminCliente | 202 `ExtracaoAceitaResponse` + `Location: /api/v1/jobs/{jobId}` |
| `POST /templates/{id}/desenho/importar-de/{origemTemplateId}` | AdminCliente | 200 `DesenhoResponse` |

```jsonc
// DesenhoResponse
{
  "revisao": 3,                       // 0 = ainda não há desenho (documento vazio)
  "documento": { /* desenho-v1.md */ },
  "importado": false,
  "importadoDe": { "id": "…", "codigoQr": 32, "nome": "…" },   // ou null
  "atualizadoEm": "2026-12-23T12:00:00Z",                       // ou null
  "perfil": { "flags": ["ausente", "deficiente"], "letrasCodigo": "ABCDEFGHIJ", "porLinha": 5 },
  "logos": { "cliente": true, "empresa": false },               // há logo em PNG ou JPEG
  "problemas": [ { "codigo": "folga-da-bolha", "mensagem": "…", "elementoId": "t1" } ]  // elementoId pode ser null
}

// PUT /desenho
{ "revisao": 3, "documento": { } }      // revisao = a que o editor leu (0 na primeira gravação)

// POST /desenho/renderizar
{ "revisao": 3, "motivo": "Cartão do 2º bimestre" }          // motivo: 3..300

// POST /desenho/importar-de/{origemTemplateId}
{ "revisao": 3 }
```

`GET /desenho/previa` desenha o rascunho salvo, mesmo com problemas (logo indisponível vira uma caixa
vazia). Sem desenho, devolve a página em branco.

`GET /desenho` e a prévia respondem 409 `estado-invalido` quando o template não pode ter desenho (não é do tipo
`Prova`, ou a versão do txt não é de `1.0` a `1.4`). A origem `Arquivo` não impede a leitura.

`PUT /desenho` é aceito com o template em uso: o desenho continua editável, para ser copiado para um template
novo. Só `renderizar` e `publicar` são recusados.

A geração usa o perfil (flags e letras do código) validado em `renderizar`. Se o cadastro mudar antes de o job
rodar, a versão sai como foi validada, fica inconsistente com o cadastro e não é publicada.

`importar-de`: se o template de origem tem desenho, copia o documento; senão, converte o layout publicado
dele: o `Qr` recebe a **região do QR desse layout** (no espaço 2480 × 3508), e as posições gravadas,
completadas pelas padrão, valem só para os `CampoAluno`. O documento convertido recebe também a estrutura de
alinhamento do desenho novo: a moldura (`Retangulo` a 118 pontos, 10 mm, da borda, traço 4) e a linha horizontal
em `y = 800`, da largura da moldura. Cada uma é omitida se cruzar uma bolha (folga de 1,6 raio) ou a região do QR;
sem nenhuma, a versão gerada recebe `alinhamento-fraco`.
`origemTemplateId` pode ser o próprio `{id}`. Substitui o documento atual.

### Erros

| Situação | Status e `codigo` |
|---|---|
| corpo fora do esquema, `motivo` inválido | 400 `validacao` (`errors` por caminho) |
| template (ou origem) inexistente ou de outro cliente | 404 `nao-encontrado` |
| `revisao` diferente da gravada | 409 `conflito` |
| template com origem `Arquivo` (`PUT`, `renderizar`, `importar-de`) | 409 `estado-invalido` |
| template que não é do tipo `Prova`, inclusive como origem | 409 `estado-invalido` |
| `renderizar` com template em uso | 409 `estado-invalido` |
| `renderizar` com outra geração ou extração em andamento | 409 `estado-invalido` |
| `renderizar` com problemas no desenho | 409 `estado-invalido`, `errors` = `{ "elementos.{id}" \| "documento": [mensagens] }` |
| `importar-de` de origem sem desenho e sem layout publicado | 409 `estado-invalido` |
| `importar-de` de um layout publicado que não vira um desenho válido | 409 `estado-invalido` |
| duas primeiras gravações do desenho ao mesmo tempo (a segunda) | 409 `conflito` |
| prévia do desenho com mais de 6000 bolhas nas grades | 409 `estado-invalido`, `errors.documento` |
| `publicar` versão desenhada cujos nomes de flag não são mais os do cadastro (mudou a versão do txt) | 409 `estado-invalido` |
| `publicar` versão desenhada com o aviso `alinhamento-fraco` (Revisão 2) | 409 `alinhamento-fraco` |

## Endpoints alterados

| Rota | Mudança |
|---|---|
| `POST /templates`, `PUT /templates/{id}` | campos opcionais `origemMaster` (`"Arquivo"` \| `"Desenho"`; omitido no `POST` = `Arquivo`, omitido no `PUT` = mantém), `qtdFlags` (0..8) e `qtdCodigoDeficiencia` (0..12, múltiplo do número por linha da versão). Antes da primeira publicação e sem uso, omitido ou null = padrão da versão (o `PUT` substitui o valor), exceto `qtdCodigoDeficiencia` com origem `Desenho`, que é gravado como 0; depois, omitido ou null mantém o gravado, e um valor efetivo diferente → 409 `estado-invalido`. `Desenho` só com tipo `Prova` e versão txt de `1.0` a `1.4` (400). Trocar a origem com o template em uso → 409 `estado-invalido`. Quantidades não nulas com versão `discursivo-1.0` ou `questionario-1.0` → 400 |
| `GET /templates`, `GET /templates/{id}` | respostas ganham `origemMaster`, `temDesenho`, `qtdFlags`, `qtdCodigoDeficiencia` |
| `PUT /templates/{id}/master`, `POST /templates/{id}/layouts`, `PUT /templates/{id}/posicoes` | 409 `estado-invalido` se `origemMaster = Desenho` |
| `GET /templates/{id}`, `PUT /templates/{id}/posicoes` | com `origemMaster = Arquivo`, o rascunho desenhado não é a referência do QR nem das bolhas |
| `GET /templates/{id}/layouts` | cada item ganha `bloqueios[]`: códigos dos avisos que impedem publicar (`alinhamento-fraco`); vazio nas demais |
| `GET /templates/{id}/layouts/{v}` | `origem` pode ser `"Desenho"`; ganha `avisos[]`, `importado` e `posicoes` (as da versão desenhada; `null` nas demais) |
| `GET /templates/{id}/layouts/{v}/previa` | versão desenhada: sobre o master da própria versão. Demais: sobre o master do template de mesma proporção, salvo se ele foi promovido de outra versão desenhada; senão, sobre a referência |
| `POST /templates/{id}/layouts/{v}/publicar` | versão desenhada: também exige origem `Desenho`, template fora de uso e ausência do aviso `alinhamento-fraco`; promove o master e as posições. A impressão com essa versão usa o master e as posições guardados nela |
| `GET /jobs` | tipo `RenderizarDesenho`, `referenciaId` = id do template |

## Avisos

`avisos[]` de `LayoutResponse`: `{ "codigo", "mensagem", "elementoId"?, "x"?, "y"? }`.

Os avisos não impedem publicar, com uma exceção (Revisão 2): `alinhamento-fraco` bloqueia a publicação. A versão
fica em `Rascunho`, com o aviso na lista, até ser gerada outra a partir de um desenho com estrutura.

| `codigo` | Condição |
|---|---|
| `bolha-nao-detectada` | bolha do desenho sem anel detectado no master a até 6 pontos |
| `centro-deslocado` | anel detectado com centro a mais de 2 pontos, ou raio a mais de 3 pontos, do previsto |
| `anel-nao-previsto` | anel detectado fora das bolhas e fora das caixas de `Texto`, `CaixaDeTexto` e `Logo` |
| `quantidades-da-deteccao` | o agrupamento dos anéis detectados (sem os que casam com bolhas de flags e de código, nem os que caem dentro de `Texto`, `CaixaDeTexto` e `Logo`) dá quantidades de questões ou alternativas diferentes das do desenho |
| `alinhamento-fraco` | desenho sem nenhum `Retangulo`, `CaixaDeTexto`, `Linha`, `Texto` ou `Logo` que imprima algo (caixa sem borda e sem texto, texto em branco e traço 0 não contam) |
| `perto-da-margem` | tinta a menos de 60 pontos (≈ 5 mm) da borda |
| `texto-cortado` | texto que não coube na caixa |

## Auditoria

`PUT /desenho`, `importar-de` e `renderizar` registram `TiposAuditoria.Alteracao`
(`template {codigoQr}: desenho salvo | importado | renderizado, layout {v}`); publicar mantém
`PublicacaoDeLayout`. Sem texto do cartão.
