# Data Model: feature 002

Uma migração, `Templates_ImagensDoDesenho` (tabela `template_imagem`), gerada pelo módulo `Templates`, sem SQL
de dados. O documento continua em `jsonb`; `template_desenho.versao_esquema` passa a ser gravada com `2`.

## Documento do desenho (`Templates.Domain/Desenho/`)

Contrato em [contracts/desenho-v2.md](./contracts/desenho-v2.md).

| Tipo | Mudança |
|---|---|
| `DocumentoDesenho` | `VersaoAtual = 2`; aceita 1 e 2 |
| `PaginaDoDesenho` | `+ FundoDaPagina? Fundo`, `+ MarcaDagua? MarcaDagua` |
| `FundoDaPagina` (novo) | `Tipo` (`nenhum`, `cor`, `imagem`), `Cor?`, `ImagemId?`, `Opacidade?` |
| `MarcaDagua` (novo) | `ImagemId`, `Opacidade` 0,15, `Escala`, `Rotacao`, `Centro?` |
| `ElementoTexto`, `ElementoCaixaDeTexto` | `+ Familia`, `Italico`, `Sublinhado`, `Cor` |
| `ElementoImagem` (novo) | `ImagemId`, `Largura`, `Altura`, `Opacidade` 1, `ManterProporcao` true |
| `FamiliasDeFonte` (novo) | a lista fechada de D2 (igual a `ClientApp/src/assets/familias-de-fonte.json`, conferido no L4) |

Derivações: `ImagensReferenciadas()`, `UsaCor()`, `ExigeConferenciaBloqueante()` (fundo ≠ `nenhum`, marca
d'água ou algum `ElementoImagem`).

## `template_imagem` (nova)

Entidade `ImagemDeTemplate : EntidadeDeTenant`, `EhDeTenant("template_imagem")`.

| Coluna | Campo | Tipo | Regra |
|---|---|---|---|
| herdadas | | | `id`, `public_id`, `tenant_id`, datas |
| `template_id` | `TemplateId` | `bigint` | `ReferenciaNoTenant<ImagemDeTemplate, Template>` |
| `imagem_id` | `ImagemId` | `uuid` | único com `template_id`; a cópia o mantém, salvo se já existir no destino (então gera outro) |
| `largura`, `altura` | | `int` | 1..2480 (depois da regravação) |
| `bytes` | `Bytes` | `bigint` | tamanho do PNG guardado |
| `recuperada` | `Recuperada` | `boolean` | recorte criado por uma importação |

Regras: no máximo 20 linhas por template (400 `limite-imagens`; contagem antes de inserir); apagar só a não
referenciada pelo desenho salvo.

Ao substituir o desenho por uma importação (de arquivo ou `importar-de`):

- **recortes substituídos** = linhas `recuperada` referenciadas pelo desenho que sai e não pelo que entra;
- as **vagas** são `20 − (linhas do template − recortes substituídos)`;
- as linhas dos recortes substituídos são removidas na **mesma transação** do `SalvarAsync` que grava o
  rascunho e insere as novas; os **arquivos** só são apagados **depois do commit**. Falha ao salvar: nada é
  apagado (arquivos novos ficam órfãos);
- cópia ou restauração que não caiba: das imagens que chegam ficam as maiores (pixels) até completar 20; as
  referências às demais são removidas, com aviso `limite-imagens`;
- cópia de outro template com `imagemId` já existente no destino: gera `imagemId` novo e reescreve as
  referências no documento copiado; a linha copiada mantém `recuperada`. Na restauração da foto de uma versão do
  próprio template, o `imagemId` existente é a mesma imagem e é reaproveitado, sem ocupar vaga.

## Arquivos

| Chave | Uso |
|---|---|
| `clientes/{c}/templates/{t}/desenho/imagens/{imagemId:N}.png` | repositório do template |
| `…/templates/{t}/layouts/v{n}/img-{imagemId:N}.png` | foto da versão (imutável), ao lado de `desenho.json` |

No envio: assinatura PNG ou JPEG, ≤ 5 MB, lado ≤ 4000; aplica a orientação EXIF, reduz o lado maior a 2480 e
grava PNG sem metadados.

## `AvisoDeLayout` e `VersaoLayout`

- `AvisoDeLayout` ganha `bool Bloqueante = false` (no `jsonb` de `avisos`; linhas antigas leem `false`).
  `ConferenciaDoDesenho` marca `bolha-nao-detectada` e `centro-deslocado` quando
  `ExigeConferenciaBloqueante()`.
- `VersaoLayout.Bloqueios` = códigos dos avisos com `Bloqueante` ou `alinhamento-fraco`.
- `ExigirSemBloqueios()` (substitui `ExigirAlinhamento()`): 409 `alinhamento-fraco` quando ele existe; senão
  409 `conferencia-reprovada` (`Erro.ConferenciaReprovada`, `errors.avisos` = mensagens).

## Portas (`Templates.Application/Portas/`)

- `ImagemDoDesenho(byte[] Conteudo, int Largura, int Altura)`; `ImagensDoDesenho` = mapa por `imagemId`.
- `IDesenhistaDeMaster`: `Desenhar`/`MedirTextos` recebem `ImagensDoDesenho?`; novo
  `MedirFundo(documento, imagens)` → percentil 5 do cinza da camada de fundo (255 sem fundo nem marca).
- `ValidadorDeDesenho.Validar` recebe, opcionais, as dimensões das imagens existentes (nulo = nenhuma) e a
  medida do fundo (nulo = não medida).
- `IImagemDeTemplateRepositorio` (domínio).
- `IRecuperadorDeConteudo.RecuperarAsync(master, documentoConvertido, geometria, vagasDeImagem, ct)` →
  `ConteudoRecuperado(Elementos, Recortes, Contagem, Avisos)`; `geometria` é a do layout: dá as bolhas impressas
  (as do código dependem do perfil e não saem só do documento).
- `ITratadorDeImagem.Normalizar(bytes)` → `ImagemDoDesenho?` (envio de imagem).
- `IReconhecedorDeTexto.ReconhecerAsync(png, ct)` → `(Texto, ConfiancaMedia)?`; indica indisponível.

## Resultado da importação (só na resposta)

`recuperados`: `textos`, `imagens`, `linhas`, `retangulos`, `ignorados`. Avisos: `ocr-indisponivel`,
`ocr-incompleto`, `master-indisponivel`, `master-diferente`, `regioes-excedentes`, `limite-imagens`,
`conteudo-descartado`, `recuperacao-falhou`, `imagem-ausente`, `perfil-alterado`.

## Problemas novos do desenho

| `codigo` | Condição |
|---|---|
| `fundo-escuro` | cor de fundo com luminância < 0,85, ou percentil 5 da camada composta < 153 |
| `imagem-ausente` | referência sem imagem no template |
| `imagens-excessivas` | imagens distintas referenciadas > 30.000.000 pixels |

`folga-da-bolha`, `regiao-do-qr`, `fora-da-pagina` e `perto-da-margem` veem `Imagem` e o sublinhado.
`alinhamento-fraco` conta `Imagem`; não conta texto de luminância > 0,85.

## `Template` e `DesenhoLayout`

Sem campo novo. "Editar no sistema": `ConfigurarCartao(Desenho, qtdFlags, qtdCodigo, emUso)` com as gravadas,
ou as da geometria em template nunca publicado (número de letras incompatível → 400
`codigo-deficiencia-invalido`), `Reavaliar` nos rascunhos de layout e `DesenhoLayout.Substituir`, num só salvar.
`Importado = true` na conversão; `false` na restauração da foto de versão desenhada.
