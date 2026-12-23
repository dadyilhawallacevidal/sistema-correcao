# Desvios e limites do lote L4 (integração do editor)

Nenhum endpoint nem campo novo. Um código de erro novo, da Revisão 2: 409 `alinhamento-fraco`.

## Decisões do orquestrador (Revisão 2)

- **Alinhamento fraco bloqueia.** A versão desenhada com o aviso `alinhamento-fraco` fica em rascunho e não é
  publicada (`VersaoLayout.ExigirAlinhamento`, 409 `alinhamento-fraco`). A tela desabilita "Publicar" e explica o
  motivo. Isso fecha o "A decidir" de `desvios-l2.md`. Versões já publicadas não são afetadas.
- **Desenho novo nasce com moldura.** O editor começa o desenho sem documento (revisão 0) com QR, os quatro campos,
  uma moldura a 10 mm da borda (traço de 4 pontos) e uma linha em y = 800. Nada é gravado até salvar. O QR entra em
  (150, 150), e não na posição padrão da paleta (100, 100), porque ali ficaria sob a moldura (`regiao-do-qr`). Um
  cartão só com essa estrutura é lido sem divergência (`DesenhoDePontaAPontaTestes`).

## Consequências a decidir

- **Desenho importado não publica direto (US4).** A conversão de um layout publicado não traz moldura, linha nem
  texto. O rascunho não tem problema bloqueante (SC-004 continua valendo), mas a versão gerada recebe
  `alinhamento-fraco` e a publicação é recusada até o usuário incluir um desses componentes (passo 5 do
  `quickstart-resultado.md`). Opção: a conversão no servidor também acrescentar a moldura e a linha, conferindo que
  não invadem bolhas dos layouts convertidos.
- **O aviso continua com a mesma definição.** Qualquer retângulo, caixa de texto, linha, texto ou logo o silencia,
  inclusive um texto mínimo, que pode não bastar para o alinhamento. Não foi medido qual é a estrutura mínima.

## Editor e telas

- O retângulo sem preenchimento só é selecionado e arrastado pelo contorno (faixa de 48 pontos): sem isso a moldura
  capturava todo clique na área vazia da página.
- Ctrl+S e "Ver prévia" também gravam o desenho que ainda não existe (revisão 0).
- "Partir de um template" não pede confirmação quando o desenho é o inicial, nunca gravado e sem alteração.
- A tabela de perfil por versão do `.txt` saiu do mock para `features/templates/utils/perfil.ts` (o cadastro e o mock
  usam a mesma).
- `shared/forms/erros.ts`: `mensagemErro` aceita também a chave `mensagem`, para os validadores com texto próprio.

## Vistos no roteiro, sem mudança

- Na prévia do servidor, os números de questão da conferência (vermelhos) se sobrepõem aos impressos no cartão
  desenhado. A prévia é do L2.
- O login tem teto de 20 tentativas por IP a cada 15 minutos: rodar o e2e várias vezes seguidas exige
  `Seguranca__TentativasPorIp` maior na API local (registrado no `ClientApp/README.md`, onde "MySQL" também foi
  corrigido para PostgreSQL).

## Revisão de código do backend (L2), aplicada neste lote

A revisão terminou "aprovada com correções". O achado do alinhamento fraco é a decisão da Revisão 2, acima.

- **Perfil da geração.** O perfil validado em `renderizar` é guardado com a foto da versão
  (`layouts/v{n}/perfil.json`) e é o que o job desenha. Versão gerada sem essa foto falha; não há versões antigas,
  porque a funcionalidade ainda não foi publicada.
- **Rascunho desenhado e origem `Arquivo`.** Deixou de ser a referência de posições e do QR.
- **Corridas.** Renderizações simultâneas respondem 409 `estado-invalido`; as duas primeiras gravações, 409
  `conflito`.
- **Importação.** Layout publicado ilegível ou que não passa no esquema do desenho: 409 `estado-invalido`.
- **Prévia.** Mesmo teto de 6000 bolhas do validador. A prévia de uma versão não desenhada só usa o master do
  template se ele for o do layout; senão, a referência.
- **Publicação.** A auditoria é gravada antes de apagar as prévias antigas.
- **Sem mudança de comportamento.** Faixas e mensagens das regras do cartão em `RegrasTemplate.ValidarCartao`;
  substituição das posições em `PosicoesHelper`.

## Pendência

- **Versão presa em `Extraindo`.** Sem job ativo (processo encerrado entre a gravação e o enfileiramento, ou job
  perdido), a versão continua `Extraindo` e barra novas gerações e extrações do template; arquivar não a aceita. A
  extração não tem tratamento para isso (só a falha ao enfileirar e o `AoFalharAsync` do job), e nada foi criado
  aqui. Vale resolver para os dois caminhos juntos.

## Revisão final (versão 0.3.0)

Um campo novo: `bloqueios[]` em cada item de `GET /templates/{id}/layouts`.

- **Importação com estrutura (decisão do orquestrador, US4).** Fecha o "Desenho importado não publica direto":
  `ConversorDeLayout` acrescenta a moldura e a linha do desenho novo quando não cruzam bolha nem a região do QR.
  Nos layouts embutidos a região do QR começa em (100, 100) e a moldura, a 118 pontos, a cruzaria: entra só a
  linha. Os 18 de prova convertidos são renderizados e lidos (cartão sintético inclinado) sem divergência
  (`ConversorDeLayoutTestes`), e um template da carga inicial importado publica sem edição
  (`DesenhoDePontaAPontaTestes`). Para a moldura também entrar, a importação teria de recuar o QR para
  (150, 150), como o desenho novo; isso não foi feito, porque o contrato mantém a região do QR do layout.
- **Prévia.** Substitui o "só usa o master do template se ele for o do layout": a referência só é usada quando a
  proporção difere ou o master do template foi promovido de outra versão desenhada.
- **Alinhamento.** Só conta o componente que imprime algo. Continua não medido qual é a estrutura mínima.
