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
- D4. Fundo e marca d'água **nunca pintam dentro das bolhas nem no anel de 1,6 raio** ao redor de cada uma: os limiares de tinta do motor são absolutos. Fundo em cor exige luminância relativa ≥ 0,85 (senão problema bloqueante `fundo-escuro`); fundo em imagem usa a opacidade informada (padrão 0,3, máximo 0,5). A conferência pelo motor continua valendo.
- D5. Elemento novo `Imagem` e repositório de imagens por template (PNG ou JPEG até 5 MB). Imagem referenciada ausente é o problema bloqueante `imagem-ausente`. A versão gerada guarda cópia das imagens usadas, para ser reproduzível.
- D6. Template com origem "Enviar arquivo" e versão com master ganha "Editar no sistema": muda a origem para "Desenhar no sistema" (mesmas permissões; template em uso continua bloqueado) e cria o rascunho com a geometria convertida e o conteúdo recuperado. A opção "recuperar conteúdo" também vale para "Partir de um template existente" quando a origem tem master de arquivo.
- D7. A recuperação é de melhor esforço e nunca bloqueia: bolhas e a numeração ao redor são removidas, o resto do master é segmentado em regiões; região com texto reconhecido (confiança média ≥ 80) vira `Texto`, senão vira `Imagem` com o recorte; linhas e retângulos viram `Linha` e `Retangulo`. Limite de 150 regiões. Sem o programa de reconhecimento de texto, tudo vira `Imagem`, com o aviso `ocr-indisponivel`. A resposta informa quantos textos, imagens, linhas, retângulos e ignorados.
- D8. Versão do produto 0.4.0. A constituição não muda.
- D9. Nenhum arquivo de `_dados-locais/` entra no repositório nem nos testes; os testes usam cartões sintéticos.

### Session 2026-12-23 — resolvidas pelo agente (base indicada)

- Q: A conversão para mais de uma cor muda o master? → A: O master sai colorido (RGB) somente quando o desenho usa cor de texto fora do cinza, fundo, marca d'água ou `Imagem`; senão continua em tons de cinza, idêntico ao da 0.3.0. (base: o master atual é Gray8 e sem isso a cor pedida não seria impressa; a leitura converte para cinza de qualquer forma)
- Q: O que acontece na região do QR com fundo e marca d'água? → A: Também é pintada de branco. (base: o QR é impresso ali na geração dos cartões; fundo atrás dele arriscaria a decodificação; extensão conservadora de D4)
- Q: "Editar no sistema" leva `revisao`? → A: Sim, como os demais pedidos de escrita do desenho (0 quando não há desenho). Se já existe desenho guardado, a tela pede confirmação de substituição. (base: contrato 001, controle de concorrência)
- Q: Qual é o "master" de uma versão enviada por arquivo? → A: Versão desenhada tem o próprio `master.png`; as demais usam o master atual do template quando ele tem a mesma proporção e não foi promovido de outra versão desenhada (a mesma regra da prévia). (base: versões de arquivo não guardam cópia do master)
- Q: E se a versão escolhida for desenhada (template que voltou para "Enviar arquivo")? → A: Restaura a foto do desenho daquela versão, sem segmentar imagem. (base: não há perda, e resolve o conflito com o "voltar para Arquivo" da 001)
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

1. **Given** um template Prova com origem "Enviar arquivo", layout publicado, master e sem uso em prova, **When** o AdminCliente aciona "Editar no sistema" com "recuperar conteúdo" marcado, **Then** a origem passa a "Desenhar no sistema", o editor abre um rascunho com as bolhas a no máximo 2 pontos das do layout, os textos, imagens, linhas e retângulos recuperados, marcado como importado, com o resumo "N textos, N imagens, N linhas, N retângulos, N ignorados"; o master e o layout publicados não mudam.
2. **Given** o mesmo template, **When** ele aciona "Editar no sistema" com "recuperar conteúdo" desmarcado, **Then** o rascunho tem só grades, flags, código, QR e campos (e a moldura e a linha de alinhamento), como na conversão da 001.
3. **Given** um template usado em prova, sem permissão de escrita, discursivo, de questionário ou sem nenhuma versão com master, **When** se tenta "Editar no sistema", **Then** o botão não é oferecido ou o pedido é recusado com mensagem, e a origem não muda.
4. **Given** um desenho guardado de uma edição anterior, **When** ele aciona "Editar no sistema" de novo, **Then** o sistema pede confirmação de que o desenho será substituído.
5. **Given** o template convertido e a versão desenhada publicada, **When** um cartão sintético preenchido é lido, **Then** todas as respostas e flags são lidas sem divergência.
6. **Given** o servidor sem o programa de reconhecimento de texto, **When** se importa, **Then** os textos vêm como imagens, com o aviso `ocr-indisponivel`, e a importação conclui.
7. **Given** um template que voltou de "Desenhar no sistema" para "Enviar arquivo", com versão desenhada publicada, **When** ele aciona "Editar no sistema", **Then** o rascunho é o desenho daquela versão, sem perda.

---

### User Story 2 - Formatar os textos do cartão (Priority: P2)

O usuário escolhe família, tamanho, negrito, itálico, sublinhado e cor de cada texto e caixa de texto.

**Independent Test**: criar um texto em cada uma das seis famílias, com os estilos e uma cor, e conferir o editor, a prévia e o master.

**Acceptance Scenarios**:

1. **Given** um `Texto` ou `CaixaDeTexto` selecionado, **When** o usuário muda família, tamanho, negrito, itálico, sublinhado ou cor, **Then** o editor mostra o texto naquela família e estilo, salva, e a prévia do servidor e o master gerado o desenham igual.
2. **Given** um desenho salvo pela versão 0.3.0 (esquema 1), **When** é aberto, **Then** os textos aparecem em DejaVu Sans, pretos, sem itálico nem sublinhado, o master gerado é idêntico ao da 0.3.0 e a próxima gravação é no esquema 2.
3. **Given** uma família fora da lista ou uma cor mal formada, **When** se grava, **Then** o pedido é recusado com o caminho do campo.
4. **Given** um texto sublinhado próximo de uma bolha, **When** se tenta renderizar, **Then** o traço do sublinhado conta como tinta nas regras de folga, página e região do QR.

---

### User Story 3 - Fundo da página e marca d'água (Priority: P2)

O usuário dá ao cartão uma cor ou imagem de fundo e uma marca d'água, sem atrapalhar a leitura.

**Independent Test**: gerar um cartão com fundo em imagem na opacidade máxima e marca d'água, preencher sinteticamente e ler.

**Acceptance Scenarios**:

1. **Given** o editor sem componente selecionado, **When** o usuário escolhe fundo em cor clara, fundo em imagem ou marca d'água, **Then** o editor e a prévia os mostram atrás dos componentes, com as bolhas, o anel de 1,6 raio e a região do QR brancos.
2. **Given** um fundo em cor escura (luminância < 0,85), **When** se salva, **Then** o rascunho é gravado com o problema `fundo-escuro` e não pode ser renderizado.
3. **Given** um cartão com fundo em imagem a 0,5 e marca d'água a 0,5 sobre toda a área das grades, **When** é renderizado, publicado, preenchido e lido, **Then** as respostas e flags são lidas sem divergência e as bolhas não marcadas medem como em branco.
4. **Given** uma imagem de fundo ou marca d'água apagada do repositório, **When** se tenta renderizar, **Then** o problema `imagem-ausente` impede.

---

### User Story 4 - Inserir imagens no cartão (Priority: P2)

O usuário envia imagens e as posiciona como componentes.

**Independent Test**: enviar um PNG, inseri-lo, redimensionar, renderizar e conferir o master; tentar apagar a imagem em uso.

**Acceptance Scenarios**:

1. **Given** o editor, **When** o usuário envia um PNG ou JPEG de até 5 MB e o insere, **Then** a imagem aparece, pode ser movida e redimensionada (mantendo a proporção por padrão) e ter opacidade, e sai no master.
2. **Given** um arquivo de outro tipo, maior que 5 MB ou com lado acima de 4000 px, **When** é enviado, **Then** é recusado com mensagem.
3. **Given** uma imagem usada por um componente, fundo ou marca d'água do desenho salvo, **When** se tenta apagá-la, **Then** é recusado.
4. **Given** uma versão gerada com imagens, **When** a imagem é apagada do repositório depois, **Then** o job repetido e a impressão da versão continuam iguais.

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
- `PUT` com `versaoEsquema: 1` sobre um desenho v2 gravado: aceito e promovido; os campos v2 não enviados voltam ao padrão (a concorrência por revisão continua valendo).
- Marca d'água parcialmente fora da página: cortada na borda, sem problema.
- Imagem transparente (PNG com alfa): composta sobre o que está atrás; opacidade multiplica o alfa.
- Imagem com orientação EXIF: aplicada, como nos logos.
- Importação com mais de 150 regiões ou que passaria de 200 componentes: excedente (as menores) ignorado, com aviso.
- Master só com bolhas: recuperação vazia; entram a moldura e a linha de alinhamento.
- Master fotografado ou torto: a recuperação é de melhor esforço sobre o master normalizado; o usuário corrige no editor.
- Reconhecimento de texto que passa do tempo limite: as regiões restantes viram imagem, com aviso `ocr-incompleto`.
- Texto reconhecido com caractere em forma de círculo: a região vira imagem.
- Falha inesperada na recuperação (imagem ilegível): a importação conclui só com a geometria e o aviso `recuperacao-falhou`.
- Duas importações simultâneas: a segunda recebe conflito de revisão.
- Template passa a ser usado em prova entre "Editar no sistema" e renderizar: valem as recusas da 001.

## Requirements *(mandatory)*

### Functional Requirements

**Esquema e texto**

- **FR-001**: O documento do desenho MUST ter `versaoEsquema` 2; a leitura MUST aceitar 1 e 2, promovendo a 1 com os padrões, e a gravação e as respostas MUST ser sempre 2.
- **FR-002**: `Texto` e `CaixaDeTexto` MUST permitir `familia` (lista fechada de D2), `negrito`, `italico`, `sublinhado`, `cor` `#rrggbb` e `tamanhoFonte` 6..72; `CampoAluno`, números, letras e rótulos MUST NOT mudar.
- **FR-003**: O editor, a prévia e o master MUST usar os mesmos arquivos de fonte; o editor MUST NOT buscar fonte em rede externa.
- **FR-004**: O sublinhado e os glifos inclinados MUST contar como tinta nas regras existentes.
- **FR-005**: Um desenho sem cor fora do cinza, fundo, marca d'água nem `Imagem` MUST gerar master em tons de cinza igual ao da 0.3.0; com algum deles, o master MUST ser colorido.

**Fundo, marca d'água e imagens**

- **FR-006**: A página MUST permitir `fundo` (`nenhum`, `cor`, `imagem` com opacidade 0..0,5, padrão 0,3, cobrindo a página sem distorcer) e `marcaDagua` (D3).
- **FR-007**: A ordem de pintura MUST ser: branco, fundo, marca d'água, limpeza branca (disco de 1,6 raio sob cada bolha de questão, flag e código, e a região do QR), componentes na ordem do documento.
- **FR-008**: Fundo em cor com luminância relativa < 0,85 MUST gerar o problema bloqueante `fundo-escuro`.
- **FR-009**: O sistema MUST ter o componente `Imagem` (`imagemId`, `largura`, `altura`, `opacidade` 0,05..1 padrão 1, `manterProporcao` padrão verdadeiro), sujeito às mesmas regras de tinta dos demais; conta como estrutura de alinhamento e é excluído da conferência de anéis como o logo.
- **FR-010**: O sistema MUST receber (PNG/JPEG ≤ 5 MB, lado ≤ 4000 px, tipo conferido pelo conteúdo), entregar e apagar imagens por template, com as permissões do desenho; apagar imagem referenciada pelo desenho salvo MUST ser recusado.
- **FR-011**: Imagem referenciada e ausente (componente, fundo ou marca d'água) MUST gerar o problema bloqueante `imagem-ausente`.
- **FR-012**: Renderizar MUST copiar para a versão as imagens usadas; o job e a impressão MUST NOT depender do repositório do template depois disso.

**Editar cartão enviado e recuperar conteúdo**

- **FR-013**: O sistema MUST oferecer "Editar no sistema" para template Prova (versões 1.0 a 1.4) com origem "Enviar arquivo" e versão com master (definição nas Clarifications): muda a origem e grava o rascunho numa só transação; falha em qualquer passo MUST deixar origem e rascunho como estavam.
- **FR-014**: "Editar no sistema" MUST exigir o mesmo da mudança de origem (AdminCliente não restrito a unidade; template fora de uso), usar por padrão a versão publicada, senão a mais recente com master, e aceitar outra versão.
- **FR-015**: As quantidades de flags e de código gravadas MUST NOT mudar; sem valor gravado em template nunca publicado, MUST valer as da geometria convertida.
- **FR-016**: Quando a versão escolhida é desenhada, o sistema MUST restaurar a foto do desenho e das imagens dela.
- **FR-017**: "Partir de um template existente" MUST aceitar "recuperar conteúdo" (padrão verdadeiro) e, ao copiar um desenho, MUST copiar as imagens referenciadas.
- **FR-018**: A recuperação MUST remover as bolhas, a tinta que as grades, flags e código geram de novo (números, letras, rótulos de flag, com folga de um passo) e a região do QR, e converter o restante em `Texto`, `Imagem`, `Linha` e `Retangulo` conforme D7, com no máximo 150 regiões e 200 componentes no total.
- **FR-019**: A recuperação MUST NOT impedir a importação, MUST NOT criar componente que viole `folga-da-bolha`, `regiao-do-qr` ou `fora-da-pagina`, e MUST informar `recuperados` (textos, imagens, linhas, retangulos, ignorados) e os avisos.
- **FR-020**: Sem o programa de reconhecimento de texto, a importação MUST concluir com as regiões como imagem e o aviso `ocr-indisponivel`.
- **FR-021**: A importação MUST responder em até 60 s; o reconhecimento de texto MUST ter tempo limite total menor que isso.

**Transversais**

- **FR-022**: Imagens, rascunhos e versões MUST ser isolados por cliente (404 para outro cliente), com as rotas novas na cobertura de isolamento.
- **FR-023**: Envio, exclusão de imagem e "Editar no sistema" MUST ficar na auditoria, sem conteúdo do cartão; texto reconhecido MUST NOT ir para log.
- **FR-024**: A imagem Docker MUST conter as fontes das seis famílias (com itálico) e o reconhecimento de texto em português.
- **FR-025**: O produto MUST passar à versão 0.4.0, com changelog e guia atualizados.

### Key Entities

- **Desenho de layout** (existente): documento agora no esquema 2, com fundo e marca d'água na página e o componente `Imagem`.
- **Imagem do desenho** (nova): arquivo PNG ou JPEG de um template, identificado por `imagemId`, com largura e altura.
- **Versão de layout** (existente): guarda também as cópias das imagens usadas.
- **Resultado da recuperação**: contagens e avisos de uma importação; não é gravado.

## Success Criteria *(mandatory)*

- **SC-001**: Um AdminCliente leva um cartão enviado por arquivo até o editor e publica a versão desenhada em até 10 minutos, sem programa externo.
- **SC-002**: Nos masters sintéticos de teste, 100% das bolhas convertidas ficam a no máximo 2 pontos e nenhum componente recuperado gera problema bloqueante.
- **SC-003**: Num master sintético com 10 linhas de texto em fonte de 10 a 24 pt, 2 logos, 3 linhas e 2 retângulos, a recuperação devolve pelo menos 9 textos com o conteúdo correto (sem contar acentos), as 2 imagens, as 3 linhas e os 2 retângulos.
- **SC-004**: Cartões sintéticos com fundo e marca d'água na opacidade máxima são lidos com 100% das respostas e flags corretas nos três desenhos de referência da 001.
- **SC-005**: Todo desenho v1 dos testes da 001 gera master byte a byte igual ao da 0.3.0.
- **SC-006**: A importação de um master A4 responde em até 45 s na máquina de desenvolvimento.
- **SC-007**: A imagem Docker cresce no máximo 80 MB (descompactada) em relação à 0.3.0.
- **SC-008**: Os testes das features anteriores passam, mudando só o que verificava `versaoEsquema` 1 ou a ausência de conteúdo recuperado.

## Assumptions

- Os textos do cartão estão em português; o reconhecimento usa só o idioma português.
- A recuperação não tenta descobrir família, cor ou estilo originais: usa DejaVu Sans, preto, à esquerda.
- O fundo original de um master enviado não é recuperado como `fundo`; o que sobrar vira componente ou é ignorado.
- Imagens não usadas ficam no armazenamento (sem limpeza automática), como os demais arquivos órfãos de hoje.
- Fora de escopo: fundo e marca d'água em `CampoAluno` ou cartões impressos já publicados, gradientes, cor de linhas e retângulos, fontes enviadas pelo usuário, SVG, recorte de imagem no editor.
