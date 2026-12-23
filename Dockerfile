# Imagem única do sistema: a API serve o Angular compilado, na mesma origem.
# Exige o submódulo do motor OMR no contexto: clone com --recurse-submodules
# (ou rode: git submodule update --init). Só linux/amd64.

FROM node:24 AS cliente
WORKDIR /cliente
COPY ClientApp/package.json ClientApp/package-lock.json ./
RUN npm ci --no-audit --no-fund
COPY ClientApp/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS publicacao
WORKDIR /fonte
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY externos/ externos/
RUN test -f externos/omr-engine/src/OmrEngine/OmrEngine.csproj \
    || { echo "Motor OMR ausente: rode 'git submodule update --init' antes do docker build."; exit 1; }
COPY src/ src/
# MinVerSkip: a versão do motor viria das tags do git, que não vão para o contexto.
RUN dotnet publish src/SistemaCorrecao.Api -c Release -r linux-x64 --self-contained false \
    -p:MinVerSkip=true -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# curl: HEALTHCHECK. Fontes DejaVu e Liberation: texto nos PDFs e no cartão desenhado. tesseract (português):
# recuperação do texto de um cartão enviado como arquivo. O restante é exigido pelo libOpenCvSharpExtern.so,
# cujo runtime oficial é compilado com GTK.
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        curl fonts-dejavu-core fonts-dejavu-extra fonts-liberation tesseract-ocr tesseract-ocr-por \
        libatk1.0-0t64 libatomic1 libcairo-gobject2 libcairo2 libdrm2 libfreetype6 libgdk-pixbuf-2.0-0 \
        libglib2.0-0t64 libgtk-3-0t64 libharfbuzz0b libpango-1.0-0 libpangocairo-1.0-0 libx11-6 \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=publicacao /app ./
COPY --from=cliente /cliente/dist/ClientApp/browser ./wwwroot
# Falta de fonte ou do idioma do OCR quebra aqui (os 24 arquivos das seis famílias, research R2 da feature 002).
RUN for familia in DejaVuSans DejaVuSansMono; do \
        for estilo in "" -Bold -Oblique -BoldOblique; do \
            test -n "$(find /usr/share/fonts -name "$familia$estilo.ttf")" || { echo "fonte ausente: $familia$estilo.ttf"; exit 1; }; \
        done; \
    done \
    && for estilo in "" -Bold -Italic -BoldItalic; do \
        test -n "$(find /usr/share/fonts -name "DejaVuSerif$estilo.ttf")" || { echo "fonte ausente: DejaVuSerif$estilo.ttf"; exit 1; }; \
    done \
    && for familia in LiberationSans LiberationSerif LiberationMono; do \
        for estilo in Regular Bold Italic BoldItalic; do \
            test -n "$(find /usr/share/fonts -name "$familia-$estilo.ttf")" || { echo "fonte ausente: $familia-$estilo.ttf"; exit 1; }; \
        done; \
    done \
    && tesseract --list-langs | grep -qx por || { echo "tesseract sem o idioma por"; exit 1; }
# Falta de biblioteca nativa quebra aqui, não na primeira leitura de cartão.
RUN for f in libOpenCvSharpExtern.so libpdfium.so libSkiaSharp.so; do \
        test -f "$f" || { echo "ausente: $f"; exit 1; }; \
        if ldd "$f" | grep "not found"; then echo "dependências de $f"; exit 1; fi; \
    done \
    && mkdir -p /dados/armazenamento && chown -R "$APP_UID:$APP_UID" /dados
USER $APP_UID
VOLUME /dados/armazenamento
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=30s --retries=3 \
    CMD curl -fsS http://localhost:8080/api/v1/health/ready || exit 1
ENTRYPOINT ["dotnet", "SistemaCorrecao.Api.dll"]
