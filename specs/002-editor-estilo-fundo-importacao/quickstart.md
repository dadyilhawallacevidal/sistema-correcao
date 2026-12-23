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
dotnet test --project tests/SistemaCorrecao.Testes.Unidade
dotnet test --project tests/SistemaCorrecao.Testes.Integracao
cd ClientApp && npm test && npm run build
```

## Imagem

```bash
docker build -t sistema-correcao:0.4.0 .
docker image ls sistema-correcao            # SC-007: no máximo 80 MB acima da 0.3.0
docker run --rm --entrypoint sh sistema-correcao:0.4.0 -c 'tesseract --list-langs; ls wwwroot/fontes | wc -l'
```

Esperado: `por` na lista e 24 arquivos de fonte.

## Roteiro manual

1. Template Prova 1.2, "Enviar arquivo": enviar um master sintético (título, instruções, logo, linha, moldura,
   bolhas), extrair e publicar.
2. Aba Layout → "Editar no sistema" com recuperação → o editor abre com o resumo (US1.1); publicado não mudou.
3. Mudar família, itálico, sublinhado e cor de um texto; salvar; ver a prévia (US2.1).
4. Sem seleção: fundo `#f0f0f0`; depois `#808080` → problema `fundo-escuro` (US3.2); voltar.
5. Enviar imagem, inseri-la e usá-la como marca d'água; tentar apagá-la em uso (US4.3).
6. Renderizar, publicar, gerar cartões de uma prova, preencher e ler (US1.5, US3.3).
7. Abrir um desenho criado na 0.3.0: abre, salva como v2 e gera o mesmo master (US2.2).
