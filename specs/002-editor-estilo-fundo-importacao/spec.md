# Feature Specification: Estilo de texto, fundo, marca d'água e recuperação do master

**Feature Branch**: `002-editor-estilo-fundo-importacao`

**Created**: 2026-12-23

**Status**: Draft

**Input**: User description: "Nas caixas de texto, escolher tamanho, formato e estilo da letra. Permitir editar no editor um cartão cujo master foi enviado por arquivo. Permitir fundo da página (cor ou imagem) e imagem como marca d'água. Ao partir de um template existente, e ao editar o cartão enviado, tentar recuperar também as imagens e os textos do master, não só as bolhas."

Base: feature 001 (`specs/001-editor-layout-master`). Valem o vocabulário e as unidades dela: pontos do master (2480 × 3508), fonte em pt.

## Clarifications

### Session 2026-12-23 — decisões do arquiteto (não reabrir)

- D1. O documento do desenho passa a `versaoEsquema: 2`. A versão 1 continua aceita na leitura e é promovida com os padrões; a gravação é sempre na 2.
- D2. `Texto` e `CaixaDeTexto` ganham `familia` (lista fechada: DejaVu Sans, DejaVu Serif, DejaVu Sans Mono, Liberation Sans, Liberation Serif, Liberation Mono; padrão DejaVu Sans), `negrito`, `italico`, `sublinhado` e `cor` (`#rrggbb`, padrão `#000000`); `tamanhoFonte` continua 6..72. `CampoAluno` e os rótulos de grade e flags não mudam.
- D3. A página ganha `fundo` (`nenhum`, `cor` ou `imagem`) e `marcaDagua` (imagem com opacidade 0,05..0,5, padrão 0,15; escala de 10% a 100% da largura da página; rotação de −90° a 90°; centro opcional, padrão o da página).
- D4. Fundo e marca d'água **nunca pintam dentro das bolhas nem no disco de 1,6 raio + 8 pontos** ao redor de cada uma (Revisão 1): os limiares de tinta do motor são absolutos. Fundo em cor exige luminância relativa ≥ 0,85 (senão problema bloqueante `fundo-escuro`); fundo em imagem usa a opacidade informada (padrão 0,3, máximo 0,5). A conferência pelo motor continua valendo e, em desenho com fundo, marca d'água ou `Imagem`, bloqueia (Revisão 1).
- D5. Elemento novo `Imagem` e repositório de imagens por template (envio de PNG ou JPEG até 5 MB; limites na Revisão 1). Imagem referenciada ausente é o problema bloqueante `imagem-ausente`. A versão gerada guarda cópia das imagens usadas, para ser reproduzível.
- D6. Template com origem "Enviar arquivo" e versão com master ganha "Editar no sistema": muda a origem para "Desenhar no sistema" (mesmas permissões; template em uso continua bloqueado) e cria o rascunho com a geometria convertida e o conteúdo recuperado. A opção "recuperar conteúdo" também vale para "Partir de um template existente" quando a origem tem master de arquivo.
- D7. A recuperação é de melhor esforço e nunca bloqueia: bolhas e a numeração ao redor são removidas, o resto do master é segmentado em regiões; região com texto reconhecido (confiança média ≥ 80) vira `Texto`, senão vira `Imagem` com o recorte; linhas e retângulos viram `Linha` e `Retangulo`. Limite de 150 regiões. Sem o programa de reconhecimento de texto, tudo vira `Imagem`, com o aviso `ocr-indisponivel`. A resposta informa quantos textos, imagens, linhas, retângulos e ignorados.
- D8. Versão do produto 0.4.0. A constituição não muda.
- D9. Nenhum arquivo de `_dados-locais/` entra no repositório nem nos testes; os testes usam cartões sintéticos.

### Session 2026-12-23 — resolvidas pelo agente (base indicada)

- Q: A conversão para mais de uma cor muda o master? → A: O master sai colorido (RGB) somente quando o desenho usa cor de texto fora do cinza, fundo, marca d'água ou `Imagem`; senão continua em tons de cinza, idêntico ao da 0.3.0. (base: o master atual é Gray8 e sem isso a cor pedida não seria impressa; a leitura converte para cinza de qualquer forma)
- Q: O que acontece na região do QR com fundo e marca d'água? → A: Também é pintada de branco. (base: o QR é impresso ali na geração dos cartões; fundo atrás dele arriscaria a decodificação; extensão conservadora de D4)
- Q: "Editar no sistema" leva `revisao`? → A: Sim, como os demais pedidos de escrita do desenho (0 quando não há desenho). Se já existe desenho guardado, a tela pede confirmação de substituição. (base: contrato 001, controle de concorrência)
- Q: De qual master sai o conteúdo de uma versão enviada por arquivo? → A: Do master atual do template, e só quando `layout.MasterHash == template.MasterHash`; senão importa só a geometria, com o aviso `master-diferente`. (decisão do arquiteto na Revisão 1; versões de arquivo não guardam cópia do master)
- Q: E se a versão escolhida for desenhada (template que voltou para "Enviar arquivo")? → A: Restaura a foto do desenho daquela versão, sem segmentar imagem, como desenho não importado. (base: não há perda, e resolve o conflito com o "voltar para Arquivo" da 001)
- Q: Qual a regra ao voltar para "Enviar arquivo" depois de "Editar no sistema"? → A: A mesma da 001: o master e o layout publicados continuam valendo, o desenho fica guardado. "Editar no sistema" de novo substitui o desenho guardado, com confirmação. (base: 001, casos de borda)
- Q: "Editar no sistema" altera as quantidades de flags e de código? → A: Não altera as gravadas; template nunca publicado sem quantidade gravada recebe as da geometria convertida. (base: a regra de 001 para o `PUT` gravaria 0 letras de código e tornaria inválido um cartão que tem código)
- Q: A conversão continua acrescentando a moldura e a linha de alinhamento da 001? → A: Só quando a recuperação não produziu nenhum componente estrutural. (base: com o conteúdo original recuperado elas duplicariam o cartão)
- Q: Uma região recuperada que encosta nas bolhas? → A: É ignorada e contada em `ignorados`; o desenho importado nunca nasce com `folga-da-bolha`, `regiao-do-qr` ou `fora-da-pagina` causados pela recuperação. (base: D7 "nunca bloqueia")
- Q: As imagens copiadas ao partir de outro template? → A: Copiar o desenho copia também as imagens referenciadas para o repositório do template destino. (base: D5, imagens são por template)

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Editar no sistema um cartão enviado como arquivo (Priority: P1)

O administrador do cliente abre um template cujo master veio de arquivo, clica em "Editar no sistema" e passa a ter o cartão no editor, com as bolhas na mesma posição e o máximo possível dos textos e imagens originais.

**Why this priority**: hoje todos os cartões em uso vieram de arquivo; sem isso o editor só serve para cartão novo.

**Independent Test**: criar um template "Enviar arquivo" com master sintético (título, parágrafo, logo, linha, moldura, bolhas), extrair, publicar, clicar em "Editar no sistema", renderizar e publicar a versão desenhada e ler um cartão sintético.

**Acceptance Scenarios**:

1. **Given** um template Prova com origem "Enviar arquivo", layout publicado extraído do master atual e sem uso em prova, **When** o AdminCliente aciona "Editar no sistema" com "recuperar conteúdo" marcado, **Then** a origem passa a "Desenhar no sistema", o editor abre um rascunho com as bolhas a no máximo 2 pontos das do layout, os textos, imagens, linhas e retângulos recuperados, marcado como importado, com o resumo "N textos, N imagens, N linhas, N retângulos, N ignorados"; o master e o layout publicados não mudam.
2. **Given** o mesmo template, **When** ele aciona "Editar no sistema" com "recuperar conteúdo" desmarcado, **Then** o rascunho tem só grades, flags, código, QR e campos (e a moldura e a linha de alinhamento), como na conversão da 001.
3. **Given** um template usado em prova, sem permissão de escrita, discursivo, de questionário sem master ou sem versão com layout, **When** se tenta "Editar no sistema", **Then** o botão não é oferecido ou o pedido é recusado com mensagem, e a origem não muda.
4. **Given** um desenho guardado de uma edição anterior, **When** ele aciona "Editar no sistema" de novo, **Then** o sistema pede confirmação de que o desenho será substituído; toda confirmação do botão diz: "a origem muda para Desenho; se o template entrar em uso antes de publicar o desenho, a versão de arquivo publicada continua valendo e o desenho pode ser salvo e copiado, mas não gera versão".
5. **Given** o template convertido e a versão desenhada publicada, **When** um cartão sintético preenchido é lido, **Then** todas as respostas e flags são lidas sem divergência.
6. **Given** o servidor sem o programa de reconhecimento de texto, **When** se importa, **Then** os textos vêm como imagens, com o aviso `ocr-indisponivel`, e a importação conclui.
7. **Given** um template que voltou de "Desenhar no sistema" para "Enviar arquivo", com versão desenhada publicada, **When** ele aciona "Editar no sistema", **Then** o rascunho é o desenho daquela versão, não marcado como importado, reavaliado com o perfil atual (aviso `perfil-alterado` se o perfil mudou).
8. **Given** um layout publicado cujo master depois foi trocado (`MasterHash` diferente), **When** se importa com "recuperar conteúdo", **Then** vem só a geometria, com o aviso `master-diferente`.
9. **Given** uma importação em andamento no servidor, **When** outra é pedida, **Then** é recusada com `importacao-em-andamento` e nada muda.

---

### User Story 2 - Formatar os textos do cartão (Priority: P2)

O usuário escolhe família, tamanho, negrito, itálico, sublinhado e cor de cada texto e caixa de texto.

**Independent Test**: criar um texto em cada uma das seis famílias, com os estilos e uma cor, e conferir o editor, a prévia e o master.

**Acceptance Scenarios**:

1. **Given** um `Texto` ou `CaixaDeTexto` selecionado, **When** o usuário muda família, tamanho, negrito, itálico, sublinhado ou cor, **Then** o editor mostra o texto naquela família e estilo, salva, e a prévia do servidor e o master gerado o desenham igual.
2. **Given** um desenho salvo pela versão 0.3.0 (esquema 1), **When** é aberto, **Then** os textos aparecem em DejaVu Sans, pretos, sem itálico nem sublinhado, o master gerado é idêntico ao da 0.3.0 e a próxima gravação é no esquema 2.
3. **Given** um texto de cor com luminância relativa maior que 0,85 num desenho sem outra estrutura, **When** é renderizado, **Then** ele não conta como estrutura e o aviso `alinhamento-fraco` aparece.
4. **Given** uma família fora da lista ou uma cor mal formada, **When** se grava, **Then** o pedido é recusado com o caminho do campo.
5. **Given** um texto sublinhado próximo de uma bolha, **When** se tenta renderizar, **Then** o traço do sublinhado conta como tinta nas regras de folga, página e região do QR.

---

### User Story 3 - Fundo da página e marca d'água (Priority: P2)

O usuário dá ao cartão uma cor ou imagem de fundo e uma marca d'água, sem atrapalhar a leitura.

**Independent Test**: gerar um cartão com fundo em imagem na opacidade máxima e marca d'água, preencher sinteticamente e ler.

**Acceptance Scenarios**:

1. **Given** o editor sem componente selecionado, **When** o usuário escolhe fundo em cor clara, fundo em imagem ou marca d'água, **Then** o editor e a prévia os mostram atrás dos componentes, com o disco de 1,6 raio + 8 pontos sob cada bolha e a região do QR brancos.
2. **Given** um fundo em cor escura (luminância < 0,85), **When** se salva, **Then** o rascunho é gravado com o problema `fundo-escuro` e não pode ser renderizado.
3. **Given** o fundo composto mais escuro que se aceita (imagem preta a 0,2 com marca d'água preta a 0,24), **When** o cartão é preenchido e lido com deslocamento de ±4 pontos e rotação de 1°, **Then** as respostas e flags saem corretas, sem questão em revisão e sem "marca fora da bolha".
4. **Given** um fundo composto escuro (imagem preta a 0,5 com marca d'água preta a 0,5), **When** se tenta renderizar, **Then** o problema `fundo-escuro` impede.
5. **Given** um desenho com fundo, marca d'água ou `Imagem` cuja conferência aponta `bolha-nao-detectada` ou `centro-deslocado`, **When** se tenta publicar a versão, **Then** a publicação é recusada com `conferencia-reprovada` e a lista dos avisos; a tela mostra o motivo e desabilita "Publicar". Sem fundo, marca nem `Imagem`, esses avisos continuam sem bloquear.
6. **Given** uma imagem de fundo ou marca d'água apagada do repositório, **When** se tenta renderizar, **Then** o problema `imagem-ausente` impede.

---

### User Story 4 - Inserir imagens no cartão (Priority: P2)

O usuário envia imagens e as posiciona como componentes.

**Independent Test**: enviar um PNG, inseri-lo, redimensionar, renderizar e conferir o master; tentar apagar a imagem em uso.

**Acceptance Scenarios**:

1. **Given** o editor, **When** o usuário envia um PNG ou JPEG de até 5 MB e o insere, **Then** a imagem aparece, pode ser movida e redimensionada (mantendo a proporção por padrão) e ter opacidade, e sai no master.
2. **Given** um GIF, WEBP ou BMP (mesmo renomeado), um arquivo maior que 5 MB ou com lado acima de 4000 px, **When** é enviado, **Then** é recusado com mensagem; um PNG ou JPEG aceito é guardado como PNG, sem EXIF e com o lado maior de no máximo 2480 px.
3. **Given** uma imagem usada por um componente, fundo ou marca d'água do desenho salvo, **When** se tenta apagá-la, **Then** é recusado.
4. **Given** um template com 20 imagens, **When** se envia a 21ª, **Then** é recusada com `limite-imagens`; e um desenho cujas imagens distintas passam de 30 megapixels tem o problema `imagens-excessivas`.
5. **Given** o painel "Imagens do template", **When** o usuário o abre, **Then** vê cada imagem com dimensões, tamanho e se está em uso, pode reinseri-la e apagar as não usadas.
6. **Given** uma versão gerada com imagens, **When** a imagem é apagada do repositório depois, **Then** o job repetido e a impressão da versão continuam iguais.

---

### User Story 5 - Recuperar conteúdo ao partir de um template existente (Priority: P3)

Ao partir de um template que só tem arquivo, o usuário recebe também os textos e imagens do master.

**Independent Test**: partir, num template novo, de um template de arquivo com master sintético.

**Acceptance Scenarios**:

1. **Given** um template de origem com master de arquivo e layout publicado, sem desenho, **When** o usuário parte dele com "recuperar conteúdo" (padrão), **Then** recebe a geometria e o conteúdo recuperado, com o resumo.
2. **Given** um template de origem com desenho e imagens, **When** o usuário parte dele, **Then** recebe a cópia do desenho e das imagens; apagar a imagem na origem não afeta a cópia.
3. **Given** um template de origem sem master, **When** o usuário parte dele, **Then** o resultado é o da 001, com o aviso `master-indisponivel` se "recuperar conteúdo" estava marcado.

### Edge Cases

- Documento com `versaoEsquema` 3 ou ausente: recusado.
- `PUT` com `versaoEsquema: 1`: aceito e promovido; campos da versão 2 presentes são honrados e os ausentes recebem o padrão (a concorrência por revisão continua valendo).
- Marca d'água parcialmente fora da página: cortada na borda, sem problema.
- Imagem transparente (PNG com alfa): composta sobre o que está atrás; opacidade multiplica o alfa.
- Imagem com orientação EXIF: aplicada, como nos logos.
- Importação com mais de 150 regiões ou que passaria de 200 componentes: excedente (as menores) ignorado, com aviso.
- Importação com mais recortes que as vagas de imagem do template (20, descontados os recortes do desenho substituído): ficam os maiores; os demais contam em `ignorados`, com aviso `limite-imagens`. As linhas dos recortes substituídos saem na mesma transação que grava o rascunho; os arquivos só são apagados depois do commit (falha ao salvar: nada é apagado).
- Cópia de desenho ou restauração de foto que passe de 20 imagens no template: das que chegam ficam as maiores até completar 20; os componentes (ou fundo, ou marca) das demais são removidos, com aviso `limite-imagens`.
- Cópia de desenho cujo `imagemId` já existe no destino (outro template): a imagem recebe `imagemId` novo e as referências do documento copiado são reescritas.
- Texto recuperado acima de 2000 caracteres (ou 20.000 no total) é truncado; componente fora do esquema é descartado, com aviso `conteudo-descartado`.
- Imagem da origem ausente ao copiar um desenho: o componente (ou fundo, ou marca) é removido, com aviso `imagem-ausente`.
- Desfazer e refazer no editor recolocando uma imagem já apagada no servidor: aparece o problema `imagem-ausente`.
- Layout de carga inicial anterior ao envio do master não tem `MasterHash`: o master atual é conferido pelas bolhas (Revisão 3).
- Número de letras de código da geometria que o cadastro não aceita: importação recusada com `codigo-deficiencia-invalido`, sem mudar nada.
- Master só com bolhas: recuperação vazia; entram a moldura e a linha de alinhamento.
- Master fotografado ou torto: a recuperação é de melhor esforço sobre o master normalizado; o usuário corrige no editor.
- Reconhecimento de texto que passa do tempo limite: as regiões restantes viram imagem (sujeitas às vagas), com aviso `ocr-incompleto`.
- Texto reconhecido com caractere em forma de círculo: a região vira imagem.
- Falha inesperada na recuperação (imagem ilegível): a importação conclui só com a geometria e o aviso `recuperacao-falhou`.
- Duas importações simultâneas: a segunda recebe 503 `importacao-em-andamento`. (Revisão de desenho desatualizada continua sendo 409 `conflito`.)
- Template passa a ser usado em prova entre "Editar no sistema" e renderizar: valem as recusas da 001.

## Requirements *(mandatory)*

### Functional Requirements

**Esquema e texto**

- **FR-001**: O documento do desenho MUST ter `versaoEsquema` 2; a leitura MUST aceitar 1 e 2, promovendo a 1 com os padrões, e a gravação e as respostas MUST ser sempre 2.
- **FR-002**: `Texto` e `CaixaDeTexto` MUST permitir `familia` (lista fechada de D2), `negrito`, `italico`, `sublinhado`, `cor` `#rrggbb` e `tamanhoFonte` 6..72; `CampoAluno`, números, letras e rótulos MUST NOT mudar.
- **FR-003**: O editor, a prévia e o master MUST usar os mesmos arquivos de fonte; o editor MUST NOT buscar fonte em rede externa.
- **FR-004**: O sublinhado e os glifos inclinados MUST contar como tinta nas regras existentes.
- **FR-005**: Um desenho sem cor fora do cinza, fundo, marca d'água nem `Imagem` MUST gerar master em tons de cinza cujos pixels têm o mesmo SHA-256 dos gerados pelo código da 0.3.0 no mesmo ambiente (contêiner com as fontes da imagem); com algum deles, o master MUST ser colorido.

**Fundo, marca d'água e imagens**

- **FR-006**: A página MUST permitir `fundo` (`nenhum`, `cor`, `imagem` com opacidade 0..0,5, padrão 0,3, cobrindo a página sem distorcer) e `marcaDagua` (D3).
- **FR-007**: A ordem de pintura MUST ser: branco, fundo, marca d'água, limpeza branca (disco de 1,6 raio + 8 pontos sob cada bolha de questão, flag e código, e a região do QR), componentes na ordem do documento.
- **FR-008**: Fundo em cor com luminância relativa < 0,85 MUST gerar o problema bloqueante `fundo-escuro`.
- **FR-009**: O sistema MUST ter o componente `Imagem` (`imagemId`, `largura`, `altura`, `opacidade` 0,05..1 padrão 1, `manterProporcao` padrão verdadeiro), sujeito às mesmas regras de tinta dos demais; conta como estrutura de alinhamento e é excluído da conferência de anéis como o logo.
- **FR-010**: O sistema MUST receber (PNG/JPEG ≤ 5 MB, lado ≤ 4000 px, tipo conferido pela assinatura), listar, entregar e apagar imagens por template, com as permissões do desenho; apagar imagem referenciada pelo desenho salvo MUST ser recusado.
- **FR-011**: Imagem referenciada e ausente (componente, fundo ou marca d'água) MUST gerar o problema bloqueante `imagem-ausente`.
- **FR-012**: Renderizar MUST copiar para a versão as imagens usadas; o job e a impressão MUST NOT depender do repositório do template depois disso.

**Editar cartão enviado e recuperar conteúdo**

- **FR-013**: O sistema MUST oferecer "Editar no sistema" para template Prova (versões 1.0 a 1.4) com origem "Enviar arquivo", master e versão com layout: muda a origem e grava o rascunho numa só transação; falha em qualquer passo MUST deixar origem e rascunho como estavam. A confirmação MUST avisar que a origem muda para Desenho e que, se o template entrar em uso antes de publicar o desenho, a versão de arquivo publicada continua valendo e o desenho pode ser salvo e copiado, mas não gera versão.
- **FR-014**: "Editar no sistema" MUST exigir o mesmo da mudança de origem (AdminCliente não restrito a unidade; template fora de uso), usar por padrão a versão publicada, senão a mais recente do master atual, senão a mais recente com layout, e aceitar outra versão.
- **FR-015**: As quantidades de flags e de código gravadas MUST NOT mudar; sem valor gravado em template nunca publicado, MUST valer as da geometria convertida.
- **FR-016**: Quando a versão escolhida é desenhada, o sistema MUST restaurar o documento e as imagens da foto, como não importado, reavaliado com o perfil atual, com o aviso `perfil-alterado` se o perfil diferir.
- **FR-017**: "Partir de um template existente" MUST aceitar "recuperar conteúdo" (padrão verdadeiro) e, ao copiar um desenho, MUST copiar as imagens referenciadas (ausente na origem: componente removido com aviso). A moldura e a linha de alinhamento MUST seguir a mesma condição de "Editar no sistema".
- **FR-018**: A recuperação MUST remover as bolhas, a região do QR e **somente** a tinta que o documento convertido vai imprimir (numeração, letras de cabeçalho e rótulos, quando ligados), segmentar em cinza, recortar do master colorido e converter o restante em `Texto`, `Imagem`, `Linha` e `Retangulo` conforme D7, com no máximo 150 regiões e 200 componentes no total.
- **FR-019**: A recuperação MUST NOT impedir a importação, MUST NOT criar componente que viole `folga-da-bolha`, `regiao-do-qr` ou `fora-da-pagina`, e MUST informar `recuperados` (textos, imagens, linhas, retangulos, ignorados) e os avisos.
- **FR-020**: Sem o programa de reconhecimento de texto, a importação MUST concluir com as regiões como imagem e o aviso `ocr-indisponivel`.
- **FR-021**: A importação MUST ter prazo total de 60 s, com cancelamento (segmentação, reconhecimento e gravação); só uma importação com recuperação por vez no servidor (503 `importacao-em-andamento`); no estouro o processo externo e a árvore dele MUST ser mortos e os temporários apagados.

**Transversais**

- **FR-022**: Imagens, rascunhos e versões MUST ser isolados por cliente (404 para outro cliente), com as rotas novas na cobertura de isolamento.
- **FR-023**: Envio, exclusão de imagem e "Editar no sistema" MUST ficar na auditoria, sem conteúdo do cartão; texto reconhecido MUST NOT ir para log.
- **FR-024**: A imagem Docker MUST conter as fontes das seis famílias (com itálico) e o reconhecimento de texto em português.
- **FR-025**: O produto MUST passar à versão 0.4.0, com changelog e guia atualizados.

**Revisão 1**

- **FR-026**: Em documento com fundo, marca d'água ou `Imagem`, os avisos `bolha-nao-detectada` e `centro-deslocado` MUST ser gravados como bloqueantes; publicar com aviso bloqueante MUST responder 409 `conferencia-reprovada` com a lista; `alinhamento-fraco` continua sempre bloqueante.
- **FR-027**: A camada composta de fundo e marca d'água (antes dos discos e componentes) com percentil 5 do cinza abaixo de 153 (0,60) MUST gerar o problema bloqueante `fundo-escuro`.
- **FR-028**: Cada template MUST ter no máximo 20 imagens (400 `limite-imagens`); cada envio MUST ser regravado em PNG, orientado e sem EXIF, com lado maior ≤ 2480; imagens distintas de um documento acima de 30 megapixels MUST gerar o problema `imagens-excessivas`; o desenhista MUST reduzir a imagem à caixa de destino.
- **FR-029**: O editor MUST listar as imagens do template (dimensões, tamanho, em uso), permitir reutilizar e apagar as não usadas, e usar o mesmo envio para componente, fundo e marca d'água.
- **FR-030**: Desfazer e refazer MUST cobrir fundo e marca d'água; o envio de imagem MUST NOT entrar no histórico; imagem apagada recolocada MUST aparecer como `imagem-ausente`.
- **FR-031**: O texto recuperado MUST passar pela conferência do esquema antes de gravar (truncar e descartar, com aviso); texto reconhecido e saída de erro do processo externo MUST NOT ir para log nem para a resposta de erro.
- **FR-032**: Depois de "Editar no sistema", os rascunhos de layout MUST ser reavaliados como na alteração do cadastro; código de deficiência incompatível MUST responder 400 `codigo-deficiencia-invalido`.
- **FR-033**: Texto de cor com luminância relativa acima de 0,85 MUST NOT contar como tinta nas regras nem como estrutura de alinhamento.

### Key Entities

- **Desenho de layout** (existente): documento agora no esquema 2, com fundo e marca d'água na página e o componente `Imagem`.
- **Imagem do template** (nova): registro e arquivo PNG de um template, identificado por `imagemId`, com largura, altura, tamanho e marca de recorte recuperado.
- **Versão de layout** (existente): guarda também as cópias das imagens usadas.
- **Resultado da recuperação**: contagens e avisos de uma importação; não é gravado.

## Success Criteria *(mandatory)*

- **SC-001**: Da aba Layout de um template elegível, o AdminCliente chega ao editor com o cartão convertido em no máximo 2 cliques (botão e confirmação), sem programa externo; medido pelo vitest do painel (T037).
- **SC-002**: Nos masters sintéticos de teste, 100% das bolhas convertidas ficam a no máximo 2 pontos e nenhum componente recuperado gera problema bloqueante.
- **SC-003**: Num master sintético a 300 dpi com 10 linhas de texto em DejaVu Sans e Liberation Sans de 10 a 14 pt, 2 logos, 3 linhas e 2 retângulos, o texto recuperado acerta pelo menos 90% dos caracteres (distância de Levenshtein, comparando em maiúsculas, espaços colapsados, sem acentos nem pontuação) e vêm as 2 imagens, as 3 linhas e os 2 retângulos.
- **SC-004**: Com o fundo composto mais escuro aceito, deslocamento de ±4 pontos e rotação de 1°, os três desenhos de referência são lidos com 100% das respostas e flags, zero questão em revisão e zero marca fora da bolha.
- **SC-005**: `referencia-basico`, `referencia-grade-dupla` e `referencia-flags-codigo` (dos fixtures da 001) geram, no contêiner, pixels com o mesmo SHA-256 da 0.3.0.
- **SC-006**: A importação do master sintético `referencia-grade-dupla` responde em até 60 s na máquina do CI.
- **SC-007**: A imagem Docker cresce no máximo 80 MB (descompactada) em relação à 0.3.0.
- **SC-008**: Os testes das features anteriores passam, mudando só o que verificava `versaoEsquema` 1 ou a ausência de conteúdo recuperado.

## Assumptions

- Os textos do cartão estão em português; o reconhecimento usa só o idioma português.
- A recuperação não tenta descobrir família, cor ou estilo originais: usa DejaVu Sans, preto, à esquerda.
- O fundo original de um master enviado não é recuperado como `fundo`; o que sobrar vira componente ou é ignorado.
- Imagens enviadas e não usadas ficam (contam no limite de 20 e podem ser apagadas no painel); só os recortes de um rascunho substituído são apagados sozinhos.
- Fora de escopo: fundo e marca d'água em `CampoAluno` ou cartões impressos já publicados, gradientes, cor de linhas e retângulos, fontes enviadas pelo usuário, SVG, recorte de imagem no editor.

## Revisão 1 (2026-12-23)

Revisão independente (24 achados, 5 altos). Decisões do arquiteto, aplicadas nos artefatos.

| Achado | O que mudou |
|---|---|
| 1 (alto) | Conferência bloqueia em documento com fundo, marca d'água ou `Imagem`; aviso com `bloqueante`; 409 `conferencia-reprovada` (FR-026, US3.5) |
| 2 (alto) | Escurecimento composto: percentil 5 do cinza < 153 → `fundo-escuro` (FR-027, US3.4) |
| 3 (alto) | Disco branco de 1,6R + 8 pontos; leitura com ±4 pontos e 1° (US3.3, SC-004) |
| 4 (alto) | 20 imagens por template, regravação em PNG ≤ 2480, 30 MP por documento, redução à caixa (FR-028, US4.4) |
| 5 (alto) | Recuperação só com `MasterHash` igual; senão `master-diferente` (US1.8) |
| 6 | `DesenhoJobEPublicacaoTestes.cs` na tarefa que muda o desenhista; checkpoint do L1 compila a solução |
| 7 | Rota de lista e painel "Imagens do template"; mesmo envio para fundo e marca (FR-029, US4.5) |
| 8 | `Imagem` em `geometria.ts` e `primitivas.ts` |
| 9 | Desfazer e refazer com imagens (FR-030) |
| 10 | API serve `/fontes/*.ttf` dos arquivos que o servidor usa; `@font-face` em `styles.scss`; `/fontes` no proxy |
| 11 | Segmentar em cinza, recortar do colorido (FR-018) |
| 12 | Máscara só do que o documento convertido imprime (FR-018) |
| 13 | Texto recuperado conferido pelo esquema (FR-031) |
| 14 | Prazo de 60 s, uma importação por vez, árvore do processo morta (FR-021, US1.9) |
| 15 | Aviso da mudança de origem na confirmação (FR-013, US1.4); D6 mantida |
| 16 | Reavaliar rascunhos; 400 `codigo-deficiencia-invalido` (FR-032) |
| 17 | Texto quase branco não é tinta (FR-033, US2.3) |
| 18 | Critério único de identidade do master (FR-005, SC-005) |
| 19 | SC-001, SC-003 e SC-006 com medida definida |
| 20 | Rota `{imagemId:guid}` e limite de corpo explícitos no contrato |
| 21 | Coberto pela regravação; recusa de GIF, WEBP e BMP pela assinatura (US4.2) |
| 22 | Texto do OCR e stderr fora de log e erro; temporário apagado no estouro (FR-031) |
| 23 | Moldura e linha condicionais também em `importar-de`; imagem ausente na cópia removida; campos v2 em documento v1 honrados |
| 24 | Restauração da foto como não importada, reavaliada, com `perfil-alterado` (FR-016) |

Consequência dos achados 4 e 7: as imagens passam a ter tabela própria (`template_imagem`) e migração, porque o
armazenamento não lista arquivos. Substitui a decisão anterior do agente de não ter migração.

## Revisão 2 (2026-12-23)

Re-revisão aprovada com ressalvas.

| Item | O que mudou |
|---|---|
| R1 | Template em uso: o desenho pode ser salvo e copiado, mas não gera versão (FR-013, US1.4, T037), como na 001 |
| R2 | Vagas descontam os recortes substituídos; linhas saem na transação do salvar e arquivos só após o commit; cópia e restauração acima de 20 mantêm as maiores (`limite-imagens`); `imagemId` repetido no destino é trocado (data-model, plan, T023, T024) |
| R3 | Importações simultâneas: 503 `importacao-em-andamento`; semáforo singleton no processo (T023, T025) |
| R4 | `familias-de-fonte.json` nasce no L3 em `ClientApp/src/assets/`; o teste .NET fica no L4 (T039) |
| R5 | Testes com marca d'água a 0,24; guia avisa que o fundo deve ser claro (US3.3, T014, T015, T041) |
| R6 | CHK012 aponta T008 |

## Revisão 3 (0.4.1)

Defeito no piloto: o "Cartão 32" teve o master enviado depois da carga inicial. A versão publicada não tem
`MasterHash`, e a importação avisava `master-diferente` e trazia só a geometria.

A regra do item 5 da Revisão 1 (e a resposta "de qual master sai o conteúdo") passa a ser:

- `layout.MasterHash` igual ao do template: recupera, sem detecção.
- Nulo ou diferente: o motor detecta as bolhas do master atual. Com pelo menos 98% das bolhas do layout (questões,
  flags e código) a até 0,5 raio de um anel detectado, recupera e avisa `master-conferido` (informativo).
- Senão: só a geometria, com `master-diferente` e a orientação de extrair e publicar uma versão do master atual.

A detecção vale para as duas rotas de importação, só com "recuperar conteúdo", e conta no prazo total de 60 s.
Falha na detecção conta como não conferido. Os anéis do master sem bolha no layout não podem passar de 10% do total
de bolhas dele: um master de 44 ou 50 questões contém as bolhas do layout de 32 e não pode conferir. Limitação:
layouts quase iguais (37 e 38 questões) conferem entre si.

**Fidelidade da grade.** O cartão recuperado saía sem a aparência do impresso. A grade ganha `fundoNumeracao`,
`corBolha` e `corNumeracao` (flags e código, `corBolha`), a recuperação passa a preencher esses campos e
`letraNaBolha`, e o editor os expõe. Os campos, a folga de 1,2R do fundo, o problema `cor-bolha-clara` e a
referência de alinhamento (o próprio master) estão em `contracts/desenho-v2.md`, "0.4.1".

- A leitura de um desenho com bolha azul, letra e fundo cinza fecha sem revisão no cartão sintético digitalizado
  em retícula. No cartão pequeno de teste, em branco e no canto extremo do alcance de busca (100 pontos com 0,5°),
  o alinhamento falha com ou sem os campos novos.
- Limitações: uma cor de número por grade; números e faixa saem nas posições do sistema, não nas do impresso; cor
  clara abaixo do limite de luminância pode não ser detectada pela conferência, que então bloqueia a publicação.

## Desvios e decisões

- `GET /fontes/{arquivo}.ttf` fica **fora de `/api/v1`** por ser arquivo estático do mesmo host, como o SPA.
  Desvio consciente da restrição "rotas sob `/api/v1`" da constituição, documentado no guia (T041).
- FR-033, precisão: o texto quase branco só deixa de contar como **estrutura de alinhamento**
  (`alinhamento-fraco`). Ele continua sujeito à folga das bolhas (`folga-da-bolha`), porque pintado sobre a bolha
  ou o anel também apaga o que a leitura precisa ver.
- Prazo da importação e detecção de bolhas (0.4.1): o motor não aceita cancelamento. No estouro dos 60 s a
  importação responde no prazo, mas a detecção já iniciada segue em segundo plano até terminar, sem gravar nada.
