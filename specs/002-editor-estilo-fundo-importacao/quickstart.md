# Quickstart: validar a feature 002

Tudo com dados sintéticos. Contratos em `contracts/`; regras em `data-model.md`.

## Pré-requisitos

```bash
git submodule update --init
# para desenvolver fora do contêiner (nomes do Ubuntu; no Fedora, os equivalentes):
sudo apt install fonts-dejavu-core fonts-dejavu-extra fonts-liberation tesseract-ocr tesseract-ocr-por
```

Sem o Tesseract a aplicação funciona; a importação avisa `ocr-indisponivel`.

## Testes (uma suíte por vez)

```bash
dotnet build SistemaCorrecao.slnx
# SC-005: hash dos masters de referência, no contêiner com as fontes da imagem (script criado em T008)
tests/SistemaCorrecao.Testes.Unidade/Templates/Desenho/hash-no-conteiner.sh
dotnet test --project tests/SistemaCorrecao.Testes.Unidade
dotnet test --project tests/SistemaCorrecao.Testes.Integracao
cd ClientApp && npm test && npm run build
```

## Imagem

```bash
docker build -t sistema-correcao:0.4.0 .
docker image ls sistema-correcao            # SC-007: no máximo 80 MB acima da 0.3.0
docker run --rm --entrypoint sh sistema-correcao:0.4.0 -c 'tesseract --list-langs; fc-list 2>/dev/null | wc -l; ls /usr/share/fonts/truetype/{dejavu,liberation}'
curl -sI http://localhost:8080/fontes/LiberationSans-Italic.ttf   # com a aplicação no ar
```

Esperado: `por` na lista, os 24 arquivos de research R2 e 200 `font/ttf`.

## Roteiro manual

1. Template Prova 1.2, "Enviar arquivo": enviar um master sintético (título, instruções, logo, linha, moldura,
   bolhas), extrair e publicar.
2. Aba Layout → "Editar no sistema" com recuperação → o editor abre com o resumo (US1.1); publicado não mudou.
3. Mudar família, itálico, sublinhado e cor de um texto; salvar; ver a prévia (US2.1).
4. Sem seleção: fundo `#f0f0f0`; depois `#808080` → problema `fundo-escuro` (US3.2); imagem preta a 0,5 como
   fundo → `fundo-escuro` (US3.4); voltar.
5. Enviar imagem, inseri-la e usá-la como marca d'água; no painel "Imagens do template", ver "em uso" e tentar
   apagá-la (US4.3, US4.5).
6. Renderizar; com um aviso bloqueante, "Publicar" fica desabilitado com o motivo (US3.5); senão publicar, gerar cartões de uma prova, preencher e ler (US1.5, US3.3).
7. Abrir um desenho criado na 0.3.0: abre, salva como v2 e gera o mesmo master (US2.2).
