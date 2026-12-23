# Data Model: Editor de layout master

Tudo no módulo `Templates`. Uma migração, `Templates_Desenho`, gerada em
`src/SistemaCorrecao.Infra.Dados/Migracoes/Templates/`; a única edição à mão é o acréscimo do SQL de dados
abaixo (constituição V), sem mexer nas operações de esquema. Esquema do JSON do desenho em
[contracts/desenho-v1.md](./contracts/desenho-v1.md).

## Enums

| Enum | Onde | Valores | Gravação |
|---|---|---|---|
| `OrigemDoMaster` (novo) | `Templates.Domain/Enums.cs` | `Arquivo`, `Desenho` | texto, máx. 20 |
| `OrigemLayout` (existente) | idem | `Extracao`, `CargaInicial`, **`Desenho`** | texto, máx. 20 |
| `SituacaoLayout` (existente) | idem | sem valor novo: `Extraindo` cobre "gerando" | |
| `TipoJob` (existente) | `Compartilhado/Jobs/Jobs.cs` | **`RenderizarDesenho`** | texto |

## `template` (alterada)

| Coluna | Tipo | Nulo | Padrão | Regra |
|---|---|---|---|---|
| `origem_master` | `varchar(20)` | não | `'Arquivo'` (`HasDefaultValue(OrigemDoMaster.Arquivo)`) | `Template.OrigemMaster` |
| `qtd_flags` | `int` | sim | linhas existentes: SQL abaixo | `Template.QtdFlags`, 0..8; nulo = padrão da versão |
| `qtd_codigo_deficiencia` | `int` | sim | linhas existentes: SQL abaixo | `Template.QtdCodigoDeficiencia`, 0..12, múltiplo do número por linha da versão; nulo = padrão da versão |

SQL de dados na migração, depois de criar as colunas (só versões `1.0` a `1.4`; `discursivo-1.0` e
`questionario-1.0` continuam nulas, como o domínio exige; nulo em `versao_txt` é a `1.2`):

```sql
UPDATE template SET
  qtd_flags = CASE COALESCE(versao_txt, '1.2') WHEN '1.1' THEN 2 ELSE 4 END,
  qtd_codigo_deficiencia = CASE COALESCE(versao_txt, '1.2') WHEN '1.2' THEN 10 WHEN '1.3' THEN 12 ELSE 0 END
WHERE COALESCE(versao_txt, '1.2') IN ('1.0', '1.1', '1.2', '1.3', '1.4');
```

Os valores são os do perfil da versão (os mesmos que a extração já usa), então os layouts existentes,
inclusive os da carga inicial, continuam consistentes.

Regras de domínio (`Template`):

- Novo método `ConfigurarCartao(origemMaster, qtdFlags, qtdCodigoDeficiencia, emUso)` (o `Atualizar` não
  muda de assinatura). Mudar `origemMaster` é permitido após a publicação e recusado se o template estiver em
  uso.
- Quantidades, comparadas sempre pelo valor **efetivo** (nulo ≡ padrão da versão, como na versão do txt):
  - template nunca publicado e fora de uso: grava o informado (o pedido substitui; nulo = padrão da versão).
    Com origem `Desenho`, `qtdCodigoDeficiencia` não informado grava **0**: o template desenhado nasce sem
    código e o usuário pode informar outro valor; `qtdFlags` nulo vale o do perfil da versão;
  - publicado ou em uso: quantidade não informada mantém a gravada (inclusive ao mudar a origem); informada
    com valor efetivo diferente → `estado-invalido`.
- `ConfigurarCartao` recusa (400 `validacao`) origem `Desenho` em template que não seja do tipo `Prova`
  com versão txt efetiva de `1.0` a `1.4`, inclusive quando é o tipo ou a versão que muda.
- `ExigirOrigem(OrigemDoMaster)`: `estado-invalido` quando a operação não é a da origem do template.
- Valores efetivos: `PerfilEfetivo` (abaixo).

## `template_desenho` (nova)

Entidade `DesenhoLayout : EntidadeDeTenant`, `EhDeTenant("template_desenho")`, `ComTokenDeConcorrencia()`.
Uma linha por template.

| Coluna | Campo | Tipo | Nulo | Regra |
|---|---|---|---|---|
| `id`, `public_id`, `tenant_id`, `criado_em`, `atualizado_em` | herdados | padrão | não | `EhDeTenant` |
| `template_id` | `DesenhoLayout.TemplateId` | `bigint` | não | `ReferenciaNoTenant<DesenhoLayout, Template>`; índice único `(template_id)` |
| `documento` | `DesenhoLayout.Documento` | `jsonb` | não | `DocumentoDesenho` serializado |
| `versao_esquema` | `DesenhoLayout.VersaoEsquema` | `int` | não | `1` |
| `revisao` | `DesenhoLayout.Revisao` | `int` | não | começa em 1; +1 a cada gravação |
| `importado` | `DesenhoLayout.Importado` | `boolean` | não | `true` quando o documento veio de `ConversorDeLayout`; a cópia herda o valor da origem |
| `importado_de_template_id` | `DesenhoLayout.ImportadoDeTemplateId` | `bigint` | sim | `ReferenciaNoTenant` para `template` (template de onde veio a cópia ou a conversão) |

`DesenhoLayout.Salvar(documento, revisaoEsperada)`: `conflito` (409) se `revisaoEsperada != Revisao`.
`Substituir(documento, importado, origemTemplateId, revisaoEsperada)`: idem. Para criar, `revisaoEsperada = 0`.

## `template_layout` (alterada)

| Coluna | Tipo | Nulo | Padrão | Regra |
|---|---|---|---|---|
| `avisos` | `jsonb` | não | `'[]'` (`HasDefaultValueSql("'[]'::jsonb")`) | `VersaoLayout.Avisos`: lista de `AvisoDeLayout(Codigo, Mensagem, ElementoId?, X?, Y?)` |
| `importado` | `boolean` | não | `false` (`HasDefaultValue(false)`) | `VersaoLayout.Importado`: copiado de `DesenhoLayout.Importado` ao renderizar |
| `desenho_revisao` | `int` | sim | | `VersaoLayout.DesenhoRevisao`: revisão fotografada; só origem `Desenho` |

Regras de domínio (`VersaoLayout`):

- `VersaoLayout.Desenho(templateId, versao, motivo, qr, desenhoRevisao, importado)` → situação
  `Extraindo`, origem `Desenho`.
- `ConcluirExtracao` recebe também os avisos (vazio na extração de arquivo).
- `Divergencias(template)` passa a comparar também `QtdFlags` e `QtdCodigoDeficiencia`: nas versões de
  origem `Desenho`, contra o valor efetivo; nas demais, só quando o template tem o valor informado.
- `Publicar` exige o alinhamento (`ExigirAlinhamento`): versão com o aviso `alinhamento-fraco` fica em
  rascunho (409 `alinhamento-fraco`) e o resumo da versão a informa em `bloqueios`. Para origem `Desenho` o
  serviço define antes o master do template (abaixo), e a conferência `MasterHash == template.MasterHash`
  passa.
- Os índices `ix_template_layout_publicada` e `ix_template_layout_extraindo` já garantem uma publicada e
  uma geração por vez.

## Perfil de flags e código (`PerfilDeVersao`, `Templates.Domain`)

Tabela fixa por `VersaoTxtEfetiva`, igual a `OpcoesAgrupamento.ParaVersao` do motor (teste de unidade
compara as duas):

| Versão txt | Flags (ordem) | Letras de código | Por linha |
|---|---|---|---|
| `1.0` | `ausente`, `presenteNaoRespondeu`, `respondeuNaoCartao`, `professorTransferido` | 0 | 5 |
| `1.1` | `ausente`, `presenteNaoRespondeu` | 0 | 5 |
| `1.2` | `ausente`, `deficiente`, `abandono`, `transferido` | 10 | 5 |
| `1.3` | idem 1.2 | 12 | 6 |
| `1.4` | `ausente`, `laudadoNaoRealizou`, `laudadoRealizou`, `transferido` | 0 | 5 |

`PerfilEfetivo(versaoTxt, qtdFlags?, qtdCodigo?)`:

- flags: os primeiros `qtdFlags` nomes da versão; faltando nomes, `flag{i}` (i = posição, a partir de 1);
- código: letras `"ABCDEFGHIJKL"[..qtdCodigo]`, `por linha` = o da versão;
- sem valor informado: o da versão;
- `qtdCodigo` tem de ser múltiplo de `por linha` (o agrupamento do motor só reconhece linhas completas).

As versões `discursivo-1.0` e `questionario-1.0` continuam com o perfil do motor; para elas o template só
aceita as quantidades nulas (400 `validacao` caso contrário).

## Documento do desenho (objetos de valor, `Templates.Domain/Desenho/`)

`DocumentoDesenho(VersaoEsquema, Pagina, Bolha, Elementos)` com os elementos `ElementoQr`,
`ElementoRetangulo`, `ElementoCaixaDeTexto`, `ElementoLinha`, `ElementoTexto`, `ElementoLogo`,
`ElementoCampoAluno`, `ElementoGradeDeQuestoes`, `ElementoQuadroDeFlags`,
`ElementoCodigoDeficiencia`. Campos e limites em [contracts/desenho-v1.md](./contracts/desenho-v1.md).
Coordenadas, medidas e tamanhos de fonte são inteiros; `ElementoCodigoDeficiencia` não tem `porLinha` (vem do
perfil efetivo).

Derivações puras, sem motor nem SkiaSharp:

- `GeometriaDoDesenho.Bolhas(documento, perfil)` → `GeometriaGerada(Questoes, Flags, Codigo, Qr)`;
- `GeometriaDoDesenho.Posicoes(documento)` → as cinco `Posicao` (Qr + quatro `ElementoCampoAluno`);
- `ValidadorDeDesenho.Validar(documento, template, perfil, caixasDeTexto)` → `IReadOnlyList<ProblemaDeDesenho>`
  (`Codigo`, `Mensagem`, `ElementoId?`); `caixasDeTexto` são as caixas de glifos por linha, medidas pela porta
  `IDesenhistaDeMaster` (o domínio não mede fonte);
- `ConversorDeLayout.Converter(geometria, posicoes)` → `DocumentoDesenho` (a `GeometriaGerada` traz os
  nomes das flags e a região do QR do layout; a leitura de um `layout.json` para ela é da porta
  `IMotorDeDesenho`). O `Qr` sai da região do layout; `posicoes` vale só para os `CampoAluno`.

## Arquivos por versão de origem `Desenho`

Chaves novas em `ChavesDeTemplateHelper`, sob `clientes/{cliente}/templates/{template}/layouts/v{n}/`:

| Arquivo | Conteúdo |
|---|---|
| `desenho.json` | foto do documento usado na geração (torna o job repetível) |
| `perfil.json` | flags e letras do código validados em `renderizar`; é o perfil que o job desenha |
| `logo-cliente.{png\|jpg}`, `logo-empresa.{png\|jpg}` | logos usados, quando há elemento de logo (foto); extensão conforme o tipo do logo, para o tipo de conteúdo sair coerente |
| `master.png` | master 2480 × 3508 |
| `layout.json`, `ref.png`, `previa.png` | como nas demais versões |

Esses arquivos são imutáveis depois que a versão é concluída: a impressão de uma versão desenhada os usa
enquanto ela estiver publicada ou fixada numa prova.

## Publicação de uma versão de origem `Desenho`

Na mesma transação de `LayoutService.PublicarAsync`:

1. exigir `template.OrigemMaster == Desenho`, template **fora de uso** e versão sem `alinhamento-fraco`;
2. ler `desenho.json` da versão e derivar as posições;
3. validar as posições contra a geometria da versão (`RegrasPosicao.Validar`);
4. `template.DefinirMaster(chave de master.png da versão, layout.Largura, layout.Altura, layout.MasterHash)`;
5. substituir as linhas de `template_posicao`;
6. arquivar a publicada anterior e `layout.Publicar`;
7. arquivar os rascunhos de outras origens cujo `MasterHash` deixou de valer (`SuperadoPeloMaster`) e
   apagar as prévias das versões que não são `Desenho` (são refeitas sob demanda).

## Modelo de impressão (`ConsultaTemplates.ModeloDeCartaoAsync`)

Para o layout publicado de origem `Desenho`, o modelo devolve o `master.png` **da versão** e as posições
derivadas do `desenho.json` **da versão** (`GeometriaDoDesenho.Posicoes`), sem olhar `template.ArquivoMaster`
nem `template_posicao`. Para as demais origens, continua como hoje (master e posições do template).
`Avaliacoes` não muda. Consequência aceita: depois de voltar a origem para `Arquivo`, um master novo só muda
a impressão quando um layout extraído dele for publicado (research R5).

## Transições

```text
DesenhoLayout:  (nenhum) --salvar/importar--> revisão 1 --salvar/importar--> revisão n+1
VersaoLayout (Desenho):  Extraindo --job--> Rascunho --publicar--> Publicada --nova publicada--> Arquivada
                         Extraindo --job falha--> Falhou --reprocessar--> Extraindo
```
