#!/usr/bin/env bash
# Roda MasterIdenticoTestes dentro da imagem do SDK, com as mesmas fontes (e o tesseract) do Dockerfile: é o ambiente
# em que os hashes dos pixels da 0.3.0 foram gravados. Nada é escrito no repositório (a fonte é copiada).
# Uso, da raiz do repositório: tests/SistemaCorrecao.Testes.Unidade/Templates/Desenho/hash-no-conteiner.sh
set -euo pipefail

raiz="$(cd "$(dirname "$0")/../../../.." && pwd)"
cache=()
if [ -d "${NUGET_PACKAGES:-$HOME/.nuget/packages}" ]; then
    cache=(-v "${NUGET_PACKAGES:-$HOME/.nuget/packages}:/nugetcache:ro" -e NUGET_FALLBACK_PACKAGES=/nugetcache)
fi

docker run --rm -v "$raiz:/fonte:ro" "${cache[@]}" -e SC_AMBIENTE_IMAGEM=1 -e MinVerSkip=true \
    mcr.microsoft.com/dotnet/sdk:10.0 bash -euc '
        apt-get update >/dev/null
        apt-get install -y --no-install-recommends \
            fonts-dejavu-core fonts-dejavu-extra fonts-liberation tesseract-ocr tesseract-ocr-por >/dev/null
        mkdir /trabalho
        tar -C /fonte --exclude=bin --exclude=obj --exclude=node_modules --exclude=.git --exclude=ClientApp -cf - . \
            | tar -C /trabalho -xf -
        cd /trabalho
        dotnet test --project tests/SistemaCorrecao.Testes.Unidade -c Release -- \
            --filter-class SistemaCorrecao.Testes.Unidade.Templates.Desenho.MasterIdenticoTestes
    '
