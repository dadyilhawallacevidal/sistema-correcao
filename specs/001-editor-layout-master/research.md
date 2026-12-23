# Research: Editor de layout master

Citações no formato `caminho:símbolo`, conferidas por busca no código (`sistema` em `719e7b1`, submódulo
`externos/omr-engine` em `b71fdb8`, v0.2.0). Prefixos usados:

- `T/` = `src/Modulos/Templates/SistemaCorrecao.Templates.`
- `E/` = `externos/omr-engine/src/OmrEngine/`

## R1. Fonte da geometria (decisão do orquestrador D1/D2)

- **Decision**: o documento do desenho gera diretamente o `TemplateLayout`
  (`E/Contracts/TemplateLayout.cs:TemplateLayout`), serializado por
  `E/Layouts/TemplateLayoutJson.cs:TemplateLayoutJson`. A detecção sobre o master é só conferência.
- **Rationale**: a geometria desenhada é exata; extrair de novo introduz erro e falha em cartões que a
  heurística de agrupamento não entende (`E/Layouts/AgrupadorBolhas.cs:Agrupar` lança quando as contagens
  não batem).
- **Alternatives**: renderizar e usar `T/Infra/Motor/MotorDeLayout.cs:Extrair` como hoje — rejeitada: perde a
  informação que já se tem (nomes, numeração, várias grades) e transforma divergência em falha.

## R2. Onde e com quê desenhar o master

- **Decision**: no servidor, com SkiaSharp, num renderizador em `T/Infra/Desenho/`.
- **Rationale**: SkiaSharp já é dependência (`Directory.Packages.props`), já desenha os documentos
  (`src/Modulos/Avaliacoes/SistemaCorrecao.Avaliacoes.Infra/Documentos/GeradorDeDocumentosPdf.cs:GeradorDeDocumentosPdf`)
  e roda na imagem Docker; o resultado não depende do navegador.
- **Alternatives**: OpenCvSharp (`Cv2.PutText` só tem fontes Hershey, sem acentos); SVG no navegador
  exportado para PNG (resultado varia por máquina e o servidor teria de confiar no cliente); SVG gerado no
  servidor e rasterizado com `Svg.Skia` (dependência nova, exige subir o SkiaSharp de 4.150.1 para 4.151.1).

## R3. Fontes

- **Decision**: mesmas fontes DejaVu dos PDFs. `FontesDejaVu`
  (`src/Modulos/Avaliacoes/SistemaCorrecao.Avaliacoes.Infra/Documentos/FontesDejaVu.cs:FontesDejaVu`) é
  interna ao Avaliacoes: o arquivo passa para `src/Comum/Fontes/FontesDejaVu.cs` e os dois projetos `Infra`
  o incluem por `<Compile Include=... Link=...>`, sem projeto novo nem cópia.
- **Alternatives**: copiar o arquivo (duplicação, contra o princípio I); referência
  `Templates.Infra → Avaliacoes.Infra` (proibida); projeto novo só para isso (mais estrutura que o problema).

## R4. Referência de alinhamento e detecção para conferência

- **Fato**: a referência é `TemplateLayout.ReferenciaPng`, o master normalizado reduzido por 4, gerada por
  `E/Layouts/ExtratorLayoutCirculos.cs:GerarReferenciaPng`; a detecção é
  `E/Layouts/ExtratorLayoutCirculos.cs:DetectarCirculosDetalhados`. A classe é **internal**: a API pública
  é só `E/Layouts/ExtratorLayout.cs:Extrair`, que falha quando o agrupamento não fecha. Não há hoje como
  obter a referência nem os anéis sem extrair.
- **Decision**: motor **0.3.0** com dois métodos públicos em `ExtratorLayout`:
  `GerarReferencia(Stream master) → byte[]` e
  `DetectarBolhas(Stream master) → IReadOnlyList<CirculoDetectado>` (`E/Layouts/CirculoDetectado.cs:CirculoDetectado`),
  ambos sobre o master já normalizado internamente, como `Extrair`. Mudança pequena, aditiva, no repositório
  do motor, seguida da atualização do submódulo.
- **Alternatives**: reproduzir a redução no `sistema` (duas definições da mesma referência, que podem
  divergir); chamar `Extrair` só para obter a referência (falharia em desenho que o agrupamento não entende,
  contrariando D2); `E/Imaging/ReferenciaSintetica.cs:ReferenciaSintetica` (só anéis; o próprio motor avisa
  que o alinhamento tende a não convergir).

## R5. Quando o master desenhado vira o master do template

- **Fato**: a impressão usa o **master atual** do template com a geometria do layout **fixado na prova**
  (`T/Application/Services/ConsultaTemplates.cs:ModeloDeCartaoAsync`;
  `src/Modulos/Avaliacoes/SistemaCorrecao.Avaliacoes.Application/Jobs/GerarDocumentosJob.cs:CarregarModeloAsync`).
- **Decision**: renderizar grava arquivos por versão; o master do template só muda na publicação, na mesma
  transação de posições e layout, e só com o template fora de uso.
- **Alternatives**: trocar o master ao renderizar (imprimiria o desenho novo com a geometria antiga até a
  publicação — princípio VI); guardar chave de master por versão e mudar a impressão para usá-la (mudança em
  `Avaliacoes` sem necessidade no escopo).
- **Consequência**: `T/Domain/VersaoLayout.cs:Publicar` continua exigindo `MasterHash == template.MasterHash`;
  o serviço chama `T/Domain/Template.cs:DefinirMaster` antes, com o arquivo da versão.

## R6. Editor no navegador

- **Decision**: SVG desenhado pelo Angular (viewBox 2480 × 3508) e **Angular CDK DragDrop**
  (`@angular/cdk` ^22.3, MIT, `peerDependencies` Angular ^22) para inserir e mover; alças de
  redimensionamento com eventos de ponteiro. `@angular/cdk` **não** está em `ClientApp/package.json`: entra
  como dependência.
- **Rationale**: o CDK 22.3 trata elemento SVG como raiz do arraste, convertendo o ponteiro para as
  coordenadas do SVG (`getScreenCTM`), então os deslocamentos já saem em pontos do master; a paleta é HTML e
  o ponto de soltura é convertido pelo editor com o `getScreenCTM` do canvas. O SVG usa as mesmas caixas de
  tinta do contrato, e a prévia do servidor (`GET /desenho/previa`) mostra o resultado exato.
- **Alternatives**: `fabric`/`konva` (canvas próprio, pesado, com um segundo modelo de objetos a manter em
  sincronia com os signals); HTML5 drag and drop nativo (ruim com SVG e toque); ponteiro feito à mão também
  para a paleta (mais código que o CDK).

## R7. Desfazer e refazer

- **Decision**: o documento é imutável num signal; um histórico guarda até 100 estados anteriores e os
  refeitos. Um arraste conta como um passo (grava no fim do gesto).
- **Alternatives**: comandos com operação inversa (mais código, mesmo resultado para documentos de até
  200 elementos).

## R8. Formato do documento

- **Decision**: JSON versionado ([desenho-v1.md](./contracts/desenho-v1.md)), elementos polimórficos pelo
  campo `tipo` (`JsonPolymorphic`/`JsonDerivedType`). Como o PostgreSQL `jsonb` reordena chaves, o
  desserializador do módulo liga `AllowOutOfOrderMetadataProperties`; a API recebe o documento como
  `JsonElement` e o módulo o interpreta com as próprias opções, sem mudar as opções JSON globais
  (`src/SistemaCorrecao.Api/Program.cs`).
- **Unidade**: pontos do master (o mesmo espaço de `layout.json` e das posições); mm é só na tela.
- **Raio e traço únicos por cartão**: os 18 layouts embutidos de prova usam um raio só, e
  `TemplateLayout.RaioBolha` é único.
- **Alternatives**: uma tabela por tipo de elemento (sem consulta que precise disso); SVG como formato
  (perde a semântica de grade e flag).

## R9. Converter um `TemplateLayout` em desenho

- **Decision** (`ConversorDeLayout`, domínio, puro):
  1. `bolha.raio` = `RaioBolha` (limitado a 14..45), `espessura` = 3;
  2. questões em ordem de número; cada sequência com a mesma quantidade de alternativas, mesmo X inicial e
     passo vertical constante (desvio ≤ 2 pontos pelo ajuste linear) vira um segmento de coluna;
  3. segmentos de mesma quantidade de linhas (o último pode ter menos), mesmo Y inicial, mesmo passo e
     espaçamento de coluna constante viram uma grade de várias colunas, com numeração consecutiva;
  4. os passos são a reta de mínimos quadrados dos centros, com uma casa decimal; se algum centro
     reconstruído ficar a mais de 2 pontos do original, a grade é dividida (até grade 1 × 1 no pior caso);
  5. flags: um quadro por sequência de passo constante, na ordem de Y, com os nomes do layout e rótulo
     derivado do nome e `larguraRotulo` reduzida quando 500 invadiria a folga de uma bolha; código: um
     elemento com `porLinha` do perfil;
  6. `Qr` = região do layout (ampliada a 300 se menor); `CampoAluno` = posições gravadas do template de
     origem, completadas por `T/Domain/Posicoes.cs:Completar`.
- **Rationale**: nos layouts embutidos o passo entre linhas alterna 84/85 e o passo entre colunas varia até
  2 pontos; a reta ajustada reconstrói dentro de 2 pontos, e a divisão garante o limite nos demais casos.
- **Alternatives**: um elemento por bolha (desenho impossível de editar); exigir grade exata (recusaria os
  próprios cartões em uso).

## R10. Quantidades de flags e de código (D7)

- **Fato**: `T/Infra/Motor/MotorDeLayout.cs:Extrair` monta as opções só por
  `E/Layouts/OpcoesAgrupamento.cs:ParaVersao` e a quantidade de alternativas. O template
  (`T/Domain/Template.cs:Template`) **não tem** quantidade de flags nem de código; só a versão de layout
  tem (`T/Domain/VersaoLayout.cs:VersaoLayout`). Os campos precisam ser criados.
- **Decision**: `QtdFlags` e `QtdCodigoDeficiencia` opcionais no template; perfil padrão por versão no
  domínio, comparado ao motor por teste (mesmo padrão de
  `tests/SistemaCorrecao.Testes.Unidade/Templates/PadroesDoMotorTestes.cs:PadroesDoMotorTestes`).
- **Nomes das flags importam**: `src/Modulos/Resultados/SistemaCorrecao.Resultados.Application/Services/CorretorDeCartao.cs:FlagsQueImpedem`
  decide quem não é corrigido pelo nome; por isso o nome vem da versão e só o rótulo é livre.

## R11. Regras de leitura que viram regras do desenho (D6)

- A leitura mede o miolo a 0,70 R (`E/Imaging/OpcoesLeitura.cs:FatorRaioMedicao`) e procura marca fora da
  bolha até 1,6 R (`E/Imaging/OpcoesLeitura.cs:AnelRaioExterno`): daí a folga de 1,6 R entre o centro e
  qualquer tinta, e 2,6 R entre centros.
- A detecção considera anel componentes quase quadrados de raio 14..45 com área de traço entre 10% e 45%
  do disco (`E/Layouts/ExtratorLayoutCirculos.cs:DetectarCirculosDetalhados`): daí `espessura/raio` entre
  0,06 e 0,25 e a proibição de caracteres circulares. Letras grandes em textos podem parecer anéis, mas não
  afetam a leitura (a geometria não vem da detecção); por isso o aviso ignora o que está dentro de caixas
  de texto e logo.
- Agrupamento: em vez de reescrever a heurística, a regra `agrupamento` aplica
  `E/Layouts/AgrupadorBolhas.cs:Agrupar` (público) aos centros do desenho.
- A regra de respostas abaixo das flags é do modo questionário
  (`E/Layouts/AgrupadorQuestionario.cs:AgrupadorQuestionario`), fora do escopo (só `Prova`).
- **Risco**: letra dentro da bolha conta como tinta no miolo (limiar adaptativo em
  `E/Imaging/OmrReader.cs`). Mitigação: letra cinza claro e pequena, e teste de leitura com cartão em branco
  e preenchido com a opção ligada. Se a leitura sintética falhar, a opção sai da versão 1.

## R12. Logos

- **Fato**: `src/Modulos/Tenancy/SistemaCorrecao.Tenancy.Contracts/Contratos.cs:ILogoService` devolve os
  bytes e o tipo; o cadastro aceita PNG, JPEG e SVG.
- **Decision**: o desenho usa PNG ou JPEG; SVG conta como logo indisponível, com orientação.
- **Alternatives**: `Svg.Skia` (ver R2) — pode entrar depois se os clientes só tiverem SVG.
