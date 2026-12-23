# Feature Specification: Editor de layout master

**Feature Branch**: `001-editor-layout-master`

**Created**: 2026-12-23

**Status**: Implemented

**Input**: User description: "Módulo de criação de Layout Master dos cartões-resposta pela própria aplicação. Nele poderemos definir: colunas, questões, textos, alternativas, inserir logo do cliente. Um editor com componentes pré-definidos que basta arrastar: QR Code, quadrado, caixa de texto com borda, linhas. Acessível na própria tela de criação/edição dos templates, mantendo a opção de upload e tendo a opção de gerar o layout próprio. Também poder escolher os layouts já existentes na aplicação e apenas editá-los para o novo template, gerando um layout master novo."

## Clarifications

### Session 2026-12-23 — decisões do orquestrador

- D1. O **desenho** (documento com a página e a lista de componentes) é a fonte única do cartão criado no sistema: o master impresso, a geometria de leitura e as posições dos campos do aluno saem dele, sem detectar círculos para obter a geometria.
- D2. A detecção do motor de leitura sobre o master gerado serve só de **conferência**: divergência vira aviso na prévia, não bloqueia.
- D3. Na tela de criar/editar template há o campo "Origem do master": "Enviar arquivo" (fluxo atual, intacto) ou "Desenhar no sistema". As duas origens não se misturam: template desenhado não aceita upload de master.
- D4. É possível partir do existente: copiar o desenho de outro template, ou importar o layout publicado de um template que só tem geometria (conversão de melhor esforço, marcada como "importado").
- D5. O editor é um canvas com paleta, arrastar e soltar, alças de redimensionamento, painel de propriedades, encaixe (snap), zoom, régua em mm, desfazer/refazer, salvar rascunho e "Renderizar e extrair".
- D6. As regras do motor de leitura viram validações do editor (bolha isolada numa linha é flag; grupo de N bolhas é questão de N alternativas; nada além de bolha pode formar anel; QR dentro da região informada).
- D7. A extração passa a respeitar as quantidades de flags e de código de deficiência cadastradas no template; a versão do txt vale só como padrão de nomes.
- D8. Desenhar e renderizar exige AdminCliente (o mesmo de extrair e publicar); visualizar exige Operador. O desenho é do cliente.
- D9. Fora de escopo: ajuste manual bolha a bolha de layouts extraídos, templates discursivos e de questionário (QSE), compartilhamento de desenho entre clientes, impressão do caderno de questões.

### Session 2026-12-23 — ambiguidades resolvidas pelo agente

- Q: O desenho vale para quais tipos de template? → A: Só `Prova`. (resolvida pelo agente, base: D9 exclui discursivo e QSE; a regra de "respostas abaixo das flags" do modo questionário, citada em D6, fica sem efeito nesta feature)
- Q: Quando o master desenhado passa a ser o master do template? → A: Na **publicação** da versão gerada pelo desenho, junto com o layout e as posições. Renderizar só cria um rascunho com arquivos próprios. A impressão de uma versão desenhada usa sempre o master e as posições da própria versão. (resolvida pelo agente, base: a impressão usa o master atual do template com a geometria de um layout já fixado; trocar o master antes de publicar imprimiria um cartão que não se lê — princípio VI da constituição)
- Q: Um template usado em prova pode ser redesenhado? → A: Não renderiza nem publica, e a origem não muda; o rascunho do desenho pode ser copiado para um template novo. (resolvida pelo agente, base: regra atual de não trocar o master de template em uso, estendida ao template em uso sem master por ser a opção conservadora)
- Q: Quais componentes são obrigatórios num desenho? → A: Exatamente um QR, exatamente um de cada campo do aluno (Nome, Matrícula, Turma, Unidade) e ao menos uma grade de questões; o código de deficiência só quando a quantidade de letras do cadastro é maior que zero. (resolvida pelo agente, base: hoje todo cartão tem as cinco posições, preenchidas por padrão quando não informadas)
- Q: As letras das alternativas são livres? → A: Não. São as primeiras N de A a J, em ordem; o que se configura é a quantidade e como aparecem (dentro da bolha, cabeçalho). (resolvida pelo agente, base: o motor de leitura atribui letras pela ordem e o gabarito só aceita essas)
- Q: As quantidades do desenho podem divergir do cadastro? → A: No rascunho sim; para renderizar, questões, alternativas, flags e código têm de bater com o cadastro. (resolvida pelo agente, base: hoje divergência entre layout e template impede a publicação)
- Q: O nome das flags é livre? → A: Não. O nome (usado na correção) vem da versão do txt, pela ordem; além dos nomes da versão, `flag{i}` a partir da primeira posição sem nome (a versão 1.1, com dois nomes, gera `flag3`, `flag4`…). O texto impresso ao lado da bolha é livre. (resolvida pelo agente, base: a correção decide quem não é corrigido pelo nome da flag)
- Q: Quais os limites das quantidades de flags e de código? → A: Flags de 0 a 8; código de deficiência de 0 a 12 (letras A a L). Sem valor = padrão da versão do txt, exceto o código de um template **criado** com origem "Desenhar no sistema", que nasce com 0 letras. (resolvida pelo agente, base: maior perfil do motor fora do discursivo; o cartão desenhado começa sem código)
- Q: Cada grade tem seu tamanho de bolha? → A: Não; raio e traço são do cartão inteiro. (resolvida pelo agente, base: os cartões em uso têm um raio só e a geometria de leitura guarda um raio)
- Q: De quem é o logo? → A: "Logo do cliente" ou "Logo da empresa", lido no momento de renderizar; depois o master não muda se o cadastro do logo mudar. Logo ausente ou em SVG impede renderizar, com orientação para enviar PNG ou JPEG. (resolvida pelo agente, base: o cadastro aceita SVG, mas desenhar SVG no servidor exigiria dependência nova e atualização da biblioteca gráfica)
- Q: "Criar a partir de outro template" e "importar layout" são duas ações? → A: Uma só para o usuário ("Partir de um template existente"): se a origem tem desenho, copia; senão, converte o layout publicado. A origem pode ser o próprio template. (resolvida pelo agente, base: D4 e menor superfície)
- Q: Importar por cima de um desenho já começado? → A: Substitui, com confirmação. (resolvida pelo agente, base: opção que não mistura dois cartões)
- Q: Há salvamento automático? → A: Não. Salvar é explícito; sair com alteração não salva pede confirmação; duas pessoas salvando: a segunda recebe conflito. Desfazer/refazer vale só na sessão de edição. (resolvida pelo agente, base: comportamento dos formulários atuais)
- Q: Quantas páginas e qual formato? → A: Uma página A4 retrato (2480 × 3508 pontos a 300 dpi). O editor mostra medidas em mm. (resolvida pelo agente, base: todos os masters atuais)
- Q: O Operador abre o editor? → A: Abre em modo somente leitura. Usuário restrito a uma unidade não altera. (resolvida pelo agente, base: D8 e a regra atual de escrita em templates)

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Desenhar e publicar um cartão próprio (Priority: P1)

O administrador do cliente cria o cartão-resposta dentro do sistema, sem programa externo: escolhe desenhar, arrasta QR, campos do aluno, grade de questões e flags, gera o cartão, confere a prévia e publica.

**Why this priority**: é o pedido central; sozinha já permite aplicar uma prova com cartão criado no sistema.

**Independent Test**: criar um template de 40 questões com origem "Desenhar no sistema" (nasce sem letras de código de deficiência), desenhar só com os componentes obrigatórios e o quadro de flags, publicar, gerar cartões de uma prova e ler um cartão preenchido.

**Acceptance Scenarios**:

1. **Given** um template do tipo Prova, com 40 questões e 4 alternativas, sem master e não usado em prova, **When** o AdminCliente escolhe "Origem do master: Desenhar no sistema" e abre o editor, **Then** vê uma página A4 com o desenho inicial (QR Code, os quatro campos do aluno, uma moldura e uma linha, que podem ser apagados: Revisão 2), a paleta de componentes, o painel de propriedades e a régua em mm, e o envio de arquivo de master deixa de ser oferecido para esse template.
2. **Given** a tela de template novo, **When** o AdminCliente escolhe "Desenhar no sistema" e salva o cadastro, **Then** é levado direto ao editor do template criado.
3. **Given** o editor aberto de um template sem letras de código (padrão de template desenhado), **When** ele arrasta da paleta um QR Code, os quatro campos do aluno, uma grade de 2 colunas com 20 questões por coluna e 4 alternativas e um quadro de flags, e salva o rascunho, **Then** o desenho é gravado e, ao reabrir o editor, os componentes aparecem nas mesmas posições e com as mesmas propriedades.
4. **Given** um desenho salvo sem problemas bloqueantes (sem código de deficiência quando o cadastro tem 0 letras), **When** ele aciona "Renderizar e extrair", **Then** um trabalho em segundo plano cria uma versão de layout em rascunho, com o master desenhado e a prévia com cada bolha sobreposta, sem alterar o master nem o layout publicado do template.
5. **Given** o rascunho gerado pelo desenho, **When** o AdminCliente o publica, **Then** o master do template passa a ser o desenhado, as posições dos campos passam a ser as do desenho, o layout publicado passa a ser o do desenho e o anterior é arquivado.
6. **Given** esse template publicado e ativado, **When** são gerados os cartões de uma prova e um cartão preenchido (sintético) é lido, **Then** a leitura identifica o QR, todas as respostas marcadas e as flags marcadas, sem divergência.
7. **Given** um template com origem "Enviar arquivo", **When** o usuário envia o master, extrai, ajusta posições e publica, **Then** o comportamento é o mesmo de antes desta feature.
8. **Given** um template com origem "Desenhar no sistema", **When** alguém tenta enviar master, extrair layout de arquivo ou gravar posições à mão, **Then** o pedido é recusado com mensagem que explica que o cartão é desenhado no sistema.

---

### User Story 2 - Não publicar um cartão que a leitura não entende (Priority: P1)

O sistema aponta, antes de gerar o cartão, o que faria a leitura errar, e avisa quando a conferência do cartão gerado não bate.

**Why this priority**: um cartão desenhado errado só é descoberto depois de impresso e aplicado.

**Independent Test**: montar desenhos com cada defeito e tentar renderizar; renderizar um desenho válido com um adorno que forma anel e ver o aviso.

**Acceptance Scenarios**:

1. **Given** um desenho sem QR, ou sem um dos quatro campos do aluno, ou sem grade de questões, **When** o usuário tenta renderizar, **Then** o sistema recusa, lista cada problema e nada é gerado.
2. **Given** um desenho cujas quantidades não batem com o cadastro (39 questões num template de 40, numeração com buraco ou repetida, 5 alternativas num template de 4, número de flags ou de letras de código diferente do cadastrado), **When** tenta renderizar, **Then** o sistema recusa dizendo o que não bate.
3. **Given** um desenho com bolhas a menos de 2,3 raios entre centros, com texto, linha ou borda a menos da folga mínima (1,6 raio) de uma bolha, com algo impresso dentro da região do QR, com uma flag na mesma linha de outra bolha (diferença vertical de até 0,6 raio), com colunas próximas demais para a leitura separar, com texto que contém caractere em forma de círculo ou com componente fora da página, **When** tenta renderizar, **Then** o sistema recusa apontando o componente.
4. **Given** um desenho com problemas, **When** o usuário salva o rascunho, **Then** o rascunho é gravado e o editor lista os problemas e destaca os componentes envolvidos.
5. **Given** um desenho que passa nas regras mas cuja conferência sobre o master gerado não bate com a geometria (anel a mais, bolha não encontrada ou centro deslocado), **When** é renderizado, **Then** o rascunho é criado com os avisos visíveis na prévia e a publicação continua permitida.

---

### User Story 3 - Compor o visual do cartão (Priority: P2)

O usuário dá identidade e instruções ao cartão: quadrados, caixas de texto com borda, linhas, textos e o logo do cliente, posicionados com precisão.

**Why this priority**: sem isso o cartão lê, mas não substitui o material gráfico que hoje vem de fora.

**Independent Test**: montar um cabeçalho com logo, título, caixa de instruções e linha separadora, e conferir o master gerado.

**Acceptance Scenarios**:

1. **Given** o editor, **When** o usuário arrasta um quadrado, uma caixa de texto com borda, uma linha, um texto e o logo do cliente, **Then** cada um aparece onde foi solto e pode ser movido, redimensionado pelas alças, duplicado e excluído, e o painel de propriedades edita posição e tamanho em mm, espessura, texto, tamanho de fonte, negrito e alinhamento.
2. **Given** um cliente com logo em PNG ou JPEG, **When** o usuário adiciona o logo do cliente e renderiza, **Then** o master mostra o logo dentro da área escolhida, sem distorção.
3. **Given** um cliente sem logo (ou só com logo em SVG), **When** o usuário adiciona o logo do cliente, **Then** o editor avisa e a renderização é recusada até haver um logo em PNG ou JPEG ou o componente ser removido.
4. **Given** o encaixe ligado com passo de 1 mm, **When** o usuário move um componente, **Then** ele encaixa em múltiplos do passo; com o encaixe desligado, a posição é livre.
5. **Given** uma sequência de inserções, movimentos e edições, **When** o usuário desfaz e refaz, **Then** os estados anteriores e posteriores voltam exatamente, em pelo menos 50 passos.
6. **Given** o zoom entre 25% e 200%, **When** o usuário muda o zoom, **Then** página e régua acompanham e as coordenadas gravadas não mudam.
7. **Given** alterações não salvas, **When** o usuário tenta sair do editor, **Then** o sistema pede confirmação.

---

### User Story 4 - Partir de um layout existente (Priority: P2)

O usuário escolhe um cartão que já existe na aplicação, edita para o template novo e gera um master novo.

**Why this priority**: a maioria dos cartões novos é variação de um já usado.

**Independent Test**: importar o layout de um template da carga inicial para um template novo com as mesmas quantidades (inclusive de letras de código), publicar e ler um cartão.

**Acceptance Scenarios**:

1. **Given** um template A com desenho, **When** no editor do template B o usuário escolhe partir do template A, **Then** B recebe uma cópia editável do desenho e alterar B não altera A.
2. **Given** um template A sem desenho, com layout publicado (carga inicial ou extração), **When** o usuário parte dele no template B, **Then** B recebe as grades, as flags, o código de deficiência (se houver), o QR na região do QR do layout publicado de A e os campos do aluno nas posições de A, com cada bolha a no máximo 2 pontos (de 2480 de largura) da original e com os mesmos números e letras, e o desenho aparece marcado como "importado", sem textos nem logos.
3. **Given** um template com origem "Enviar arquivo", layout publicado e sem uso em prova, **When** o AdminCliente muda a origem para "Desenhar no sistema" e importa o próprio layout publicado, **Then** recebe o desenho correspondente e o master e o layout publicados continuam valendo até a versão desenhada ser publicada.
4. **Given** um desenho que já tem componentes, **When** o usuário parte de outro template, **Then** o sistema pede confirmação de que o desenho atual será substituído.
5. **Given** um template de origem sem desenho e sem layout publicado, discursivo ou de questionário, **When** o usuário tenta partir dele, **Then** o sistema recusa explicando o motivo; um template de outro cliente não é encontrado.

---

### User Story 5 - Quantidades de flags e de código respeitadas (Priority: P2)

O usuário informa no cadastro quantas flags e quantas letras de código de deficiência o cartão tem, e a extração e o desenho obedecem.

**Why this priority**: defeito atual — a extração usa só a versão do txt e ignora o cadastro; o desenho depende da mesma informação.

**Independent Test**: extrair um master com 2 flags e sem código num template que declara essas quantidades.

**Acceptance Scenarios**:

1. **Given** um template versão 1.2 com 2 flags e 0 letras de código cadastradas, **When** o layout é extraído de um master enviado com 2 flags e sem código, **Then** a extração conclui sem erro de contagem e as flags levam os dois primeiros nomes da versão.
2. **Given** um template sem as quantidades informadas, **When** o layout é extraído, **Then** o resultado é o mesmo de hoje.
3. **Given** quantidades informadas e um layout em rascunho com quantidade diferente, **When** o usuário tenta publicar, **Then** o sistema recusa apontando a divergência.
4. **Given** um template já publicado ou em uso, **When** o usuário tenta mudar essas quantidades, **Then** o sistema recusa, como já faz com questões e alternativas.

### Edge Cases

- Outra pessoa salvou o desenho depois que este editor o abriu: salvar e renderizar respondem conflito, sem sobrescrever.
- O template passa a ser usado em prova entre renderizar e publicar: a publicação é recusada.
- O cadastro (questões, alternativas, flags) muda depois de renderizar: a publicação é recusada por divergência.
- Pedir outra renderização com uma em andamento: conflito (uma geração por vez por template, como na extração).
- A geração falha (arquivo, logo removido): a versão fica "Falhou" com mensagem e pode ser refeita.
- Publicar uma versão desenhada depois de voltar a origem para "Enviar arquivo": recusado.
- Voltar para "Enviar arquivo" mantém o master atual (inclusive um desenhado) até novo upload, e guarda o desenho. A versão desenhada publicada continua imprimindo com o master e as posições próprios: um master enviado depois só vale na impressão quando um layout extraído dele for publicado.
- Um rascunho de desenho antigo pode ser publicado mesmo que o desenho tenha sido editado depois: a versão é uma foto do desenho no momento da geração.
- 200 questões com 10 alternativas não cabem na página: a regra de "fora da página" recusa.
- Logo do cliente trocado depois de publicar: o master publicado não muda.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: O cadastro de template MUST ter a origem do master, "Enviar arquivo" (padrão) ou "Desenhar no sistema", escolhida ao criar e ao editar; a origem MUST NOT mudar enquanto o template estiver em uso.
- **FR-002**: Com origem "Enviar arquivo", o fluxo atual de master, extração, posições, calibração e publicação MUST continuar igual.
- **FR-003**: Com origem "Desenhar no sistema", upload de master, extração de arquivo e gravação manual de posições MUST ser recusados; com origem "Enviar arquivo", gravar, importar e renderizar desenho MUST ser recusados.
- **FR-004**: O desenho MUST ser oferecido só para templates do tipo Prova, com versão do txt de 1.0 a 1.4.
- **FR-005**: Cada template MUST ter no máximo um desenho em edição: uma página A4 retrato com uma lista de componentes, em formato com número de versão.
- **FR-006**: O editor MUST oferecer na paleta: QR Code, quadrado (retângulo), caixa de texto com borda opcional, linha, texto, logo (do cliente ou da empresa), campo do aluno (Nome, Matrícula, Turma, Unidade), grade de questões, quadro de flags e código de deficiência.
- **FR-007**: A grade de questões MUST permitir definir colunas, questões por coluna, total de questões, primeira questão, alternativas por questão (2 a 10), raio e traço da bolha (os mesmos no cartão inteiro), passos entre alternativas, questões e colunas, numeração visível, letra dentro da bolha e cabeçalho de letras. O desenho MUST aceitar mais de uma grade, com numeração continuada.
- **FR-008**: O usuário MUST poder arrastar da paleta para a página, mover, redimensionar por alças, duplicar, excluir e editar numericamente os componentes, com encaixe configurável, zoom, régua em mm e desfazer/refazer.
- **FR-009**: O usuário MUST poder salvar o rascunho mesmo com problemas de regra; a gravação MUST detectar edição concorrente, e sair com alteração não salva MUST pedir confirmação.
- **FR-010**: Antes de renderizar, o sistema MUST recusar o desenho que viole qualquer regra bloqueante: componentes obrigatórios (um QR, um de cada campo do aluno, ao menos uma grade; o código de deficiência só quando a quantidade de letras é maior que zero); questões 1..N contínuas, sem repetição, com N e alternativas iguais aos do cadastro; flags e letras de código iguais às quantidades efetivas; componentes dentro da página; centros de bolhas a pelo menos 2,3 raios, com raio e traço nos limites da leitura; folga de 1,6 raio entre o centro de uma bolha e qualquer tinta que não seja bolha; nada impresso na região do QR; cada flag sozinha na linha (nenhuma bolha a até 0,6 raio na vertical); linhas de código completas; colunas separáveis pela leitura; nenhum caractere em forma de círculo; logos disponíveis.
- **FR-011**: "Renderizar e extrair" MUST gerar em segundo plano, a partir de uma foto do desenho salvo: o master em imagem, a geometria de leitura (derivada dos componentes, não detectada), as posições do QR e dos campos do aluno, a referência de alinhamento (do próprio master) e a prévia, numa versão de layout em rascunho, sem tocar no master em uso.
- **FR-012**: O sistema MUST conferir o master gerado com a detecção do motor e registrar as divergências como avisos na versão. O master sem estrutura para o alinhamento ou com conteúdo junto à margem MUST gerar aviso. O aviso de alinhamento fraco MUST impedir a publicação (Revisão 2); os demais não a impedem.
- **FR-013**: Publicar uma versão desenhada MUST, de uma só vez, tornar o master dela o master do template, substituir as posições, publicar o layout e arquivar o anterior; a impressão com essa versão MUST usar o master e as posições guardados nela; MUST ser recusado se o template estiver em uso, se a origem não for "Desenhar no sistema" ou se houver divergência com o cadastro.
- **FR-014**: O usuário MUST poder copiar para o template o desenho de outro template do mesmo cliente.
- **FR-015**: O usuário MUST poder gerar o desenho a partir do layout publicado de um template do mesmo cliente que não tem desenho (o QR na região do layout; as posições gravadas valem só para os campos do aluno), e o resultado MUST ficar marcado como importado no editor e na prévia.
- **FR-016**: O template MUST aceitar, opcionalmente, a quantidade de flags (0 a 8) e de letras do código de deficiência (0 a 12, em linhas completas conforme a versão do txt), usadas na extração, no desenho e na conferência de divergências; sem valor, vale o padrão da versão do txt. Um template criado com origem "Desenhar no sistema" MUST nascer com 0 letras de código quando a quantidade não é informada; templates anteriores à feature (versões 1.0 a 1.4) recebem na migração as quantidades do padrão da versão.
- **FR-017**: Gravar, importar, renderizar e publicar MUST exigir AdminCliente (não restrito a unidade); ver o desenho e a prévia MUST exigir Operador.
- **FR-018**: Desenho, versões e arquivos MUST ser isolados por cliente; template de outro cliente MUST responder "não encontrado".
- **FR-019**: Gravar, importar, renderizar e publicar um desenho MUST ficar na auditoria, sem conteúdo do cartão.
- **FR-020**: O sistema MUST mostrar, a partir do rascunho salvo, a imagem do cartão como o servidor o desenharia, sem criar versão.

### Key Entities

- **Template** (existente): ganha origem do master, quantidade de flags e de letras de código.
- **Desenho de layout**: o rascunho editável de um template — página, componentes, revisão, se foi importado e de qual template.
- **Componente**: item do desenho (QR, retângulo, caixa de texto, linha, texto, logo, campo do aluno, grade de questões, quadro de flags, código de deficiência), com posição e propriedades próprias.
- **Versão de layout** (existente): ganha a origem "Desenho", os avisos da conferência e a marca de importado; guarda a foto do desenho, o master, a geometria, a referência e a prévia.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Um AdminCliente monta, gera e publica um cartão de 40 questões com QR, campos, flags e logo em até 15 minutos, sem programa externo.
- **SC-002**: Em 100% dos desenhos válidos dos testes, cada bolha do master gerado está a no máximo 2 pontos (largura 2480) da geometria publicada.
- **SC-003**: Cartões sintéticos preenchidos de pelo menos três desenhos (20 questões ABCD; 60 questões ABCDE em 3 colunas; 90 questões em 4 colunas) são lidos com 100% das respostas e flags corretas.
- **SC-004**: A importação do layout de cada um dos 18 layouts embutidos do tipo Prova reproduz todas as bolhas com erro máximo de 2 pontos e os mesmos números, letras e flags, sem nenhum problema bloqueante num template com as quantidades e a versão do de origem.
- **SC-005**: Nenhum desenho que viole uma regra bloqueante chega a gerar versão (um teste por regra).
- **SC-006**: A geração de um cartão de até 200 questões termina em até 1 minuto na máquina de desenvolvimento.
- **SC-007**: Os testes existentes do fluxo de upload continuam passando sem mudar o que verificam.

## Assumptions

- Quem desenha usa computador com tela de 1280 px ou mais; edição em celular está fora.
- O cartão é em preto e tons de cinza; a impressão continua sendo o PDF gerado pelo sistema, a partir do master do template.
- Os textos de instrução e títulos são digitados pelo usuário; não há biblioteca de modelos prontos além dos templates existentes.
- A fonte dos textos do cartão é a mesma já usada nos PDFs do sistema.
- Logos são os já cadastrados em empresa e cliente.

## Revisão 1 (2026-12-23)

Correções da revisão independente, propagadas aos demais artefatos.

| Achado | O que mudou |
|---|---|
| A1 | Mínimo entre centros de bolhas passa de 2,6R para 2,3R (1,6R só para tinta que não é bolha): quatro dos 18 layouts embutidos ficam em 2,35R e não renderizariam. A conversão dos 18 não pode ter problema bloqueante (FR-010, SC-004). |
| A2 | Template criado com origem "Desenhar no sistema" nasce com 0 letras de código; o componente de código só é obrigatório com quantidade maior que zero (FR-010, FR-016, US1). |
| A3 | Projeto de testes de unidade recebe o runtime nativo do OpenCV (T005). |
| A4 | Migração com padrões para linhas existentes, SQL de dados para as quantidades e teste sobre linha preexistente (T019, T020; constituição 1.1.0). |
| M1 | Problema novo `flag-nao-isolada` (nenhuma bolha a até 0,6R na vertical). |
| M2 | Agrupamento de conferência sem bolhas de flags e de código; problema novo `linha-de-codigo-incompleta`. |
| M3 | Traço, linha, texto, cinza, ordem de pintura, tinta de caixa de texto, números inteiros e arredondamento especificados em `desenho-v1.md`. |
| M4 | `CodigoDeficiencia.porLinha` saiu do documento; vem do perfil da versão. |
| M5 | Testes de leitura sintética com código, deslocamentos, cartão mínimo e extremos de raio e traço (T018). |
| M6 | Versão desenhada publicada imprime com o master e as posições guardados nela (FR-013; research R5). |
| M7 | Na conversão, o `Qr` vem da região do layout publicado; a posição gravada vale só para os campos do aluno (FR-015, US4.2). |
| M8 | Testes de unidade em T022, T025, T026 e T027; T032 dividida em T032a e T032b. |
| M9 | Ponta a ponta com auxiliar próprio sobre o PDF gerado pelo sistema (T033). |
| B1 | Nomes além dos da versão seguem `flag{i}` (a 1.1 gera `flag3`…). |
| B2 | `using` no gerador de PDF e registro de `src/Comum/` no guia (T005, T034). |
| B3 | A aba de layout acompanha também os jobs `RenderizarDesenho` (T049). |
| B4 | Raio máximo 44; logo gravado com a extensão do tipo (`.png` ou `.jpg`). |
| B5 | Questões ordenadas por número; `Letra` da flag `'1'+i` como no motor (T012, T017). |

## Revisão 2 (2026-12-23)

Decisões do orquestrador depois da leitura sintética do L2: um cartão só com os componentes obrigatórios alinha com
confiança 0,32 e lê questões deslocadas.

| Decisão | O que mudou |
|---|---|
| Alinhamento fraco bloqueia | O aviso `alinhamento-fraco` impede publicar a versão desenhada: ela fica em rascunho com o problema listado e `POST .../publicar` responde 409 `alinhamento-fraco` (FR-012, FR-013). Vale também para o desenho importado de um layout publicado (US4), que não traz moldura, linha nem texto: é preciso incluir um deles antes de publicar. |
| Desenho novo com moldura | O editor começa o desenho que ainda não existe com QR Code, os quatro campos do aluno, uma moldura a 10 mm da borda e uma linha horizontal abaixo do cabeçalho (US1.1). O usuário pode mover ou apagar tudo. Nada é gravado até salvar. |

## Revisão final (2026-12-23)

Achados da revisão final da feature, aplicados na versão 0.3.0.

| Achado | O que mudou |
|---|---|
| Prévia sem o master enviado depois | A prévia de uma versão não desenhada volta a usar o master do template de mesma proporção, inclusive na carga inicial sem master e no master reenviado com layout publicado (FR-002). Cai na referência quando a proporção difere ou o master do template foi promovido de outra versão desenhada. |
| Estrutura que não imprime | Caixa de texto sem borda e sem texto, texto em branco e retângulo ou linha sem traço não silenciam `alinhamento-fraco` (FR-012). |
| "Publicar" fora da versão aberta | O resumo da versão traz `bloqueios`; o botão fica desabilitado em qualquer rascunho com alinhamento fraco. |
| Ajuda do código de deficiência | No template desenhado, "Vazio = 0"; no enviado como arquivo, o padrão da versão. |
| Volta de "Desenhar no sistema" para "Enviar arquivo" | Template nunca publicado e campos não editados voltam ao padrão da versão. |
| Importado não publicava sem edição (US4) | A conversão de um layout publicado acrescenta a moldura a 10 mm e a linha do desenho novo, cada uma só se não cruzar bolha nem a região do QR. Substitui a ressalva sobre o desenho importado na Revisão 2. Nos layouts embutidos o QR começa em (100, 100): a moldura o cruzaria e fica de fora; a linha entra nos 18 de prova. |
