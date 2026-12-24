# Desvios e decisões — lote L2

## Correções da revisão do L1 (feitas neste lote)

- `IRecuperadorDeConteudo.RecuperarAsync` recebe a `GeometriaGerada`: `ElementoCodigoDeficiencia` não guarda a
  quantidade de bolhas, e o recuperador precisa saber quais mascarar.
- Texto quase branco só deixa de contar como estrutura de alinhamento; continua sujeito à `folga-da-bolha`
  (precisão da FR-033 anotada na spec).
- Campos do fundo que o tipo não usa são removidos antes de desserializar, mesmo com valor ilegível
  (substitui a decisão do L1 de recusar o tipo JSON errado).
- A cópia de imagens entre templates escolhe as maiores antes de gravar. `CopiarEntreTemplatesAsync` e
  `CopiarDaVersaoAsync` gravavam tudo antes de escolher, ficaram sem uso e foram removidas com os testes delas.

## Arquivos além dos citados nas tarefas

| Arquivo | Motivo |
|---|---|
| `T/Application/Services/ImportacaoDeDesenho.cs` | O que as duas rotas de importação têm em comum (vez, prazos, recuperação, imagens), fora do `DesenhoService`. |
| `T/Application/Helpers/ImagensDoDocumentoHelper.cs`, `RegrasDoDesenhoHelper.cs` | Tirar/trocar imagens de um documento; `ExigirDesenhavel` comum a desenho e imagens. |
| porta `ITratadorDeImagem` + `T/Infra/Desenho/TratadorDeImagem.cs` | Decodificar e reduzir a imagem enviada (SkiaSharp fica na Infra). |
| `T/Domain/Desenho/ConversorDeLayout.cs` e `ValidadorDeDesenho.cs` | `Invade` e `TemCaractereCircular` públicos, para o recuperador usar a mesma regra. |

## Decisões

- **Segmentação**: o limiar de Otsu é limitado a 180–225 (numa página quase toda branca ele cai no serrilhado).
  Retângulo = contorno externo de quatro vértices com os quatro lados pintados e traço ≤ 40. As duas orientações de
  linha são detectadas antes de apagar qualquer uma (senão a que cruza a outra sai em dois pedaços).
- **Texto**: além das regras do R9, precisa de ao menos 2 letras ou dígitos; um logo triangular era lido como "A"
  com confiança acima de 80. Recorte com mais de 400 px de altura não vai ao OCR.
- **Teto de regiões**: o corte em `min(150, 200 − componentes da geometria)` é feito antes do OCR, pelas maiores.
- **Estrutura de alinhamento**: a moldura e a linha entram quando nada foi recuperado (qualquer componente
  recuperado conta como estrutura).
- **Prazos**: 60 s no total, 50 s na recuperação e 45 s no OCR (`PrazosDaImportacao`, singleton); cada recorte tem
  10 s no `tesseract`. O semáforo só é tomado quando há recuperação: cópia de desenho e
  `recuperarConteudo: false` não disputam.
- **`Ocr:Executavel`** é a configuração do binário; sem ela, `tesseract` do `PATH`.
- **Falha ao salvar** uma importação: os arquivos que ela gravou são apagados; os recortes antigos ficam.
- **Versão restaurada**: as imagens voltam como não recuperadas (a foto não guarda a marca).
- **Aviso `master-indisponivel`** (US5) vale para `importar-de` com recuperação e origem sem master.
- A conferência `conferencia-reprovada` é testada em integração gravando o aviso na versão: a limpeza sob as bolhas
  torna a reprovação difícil de provocar só pelo desenho.

## Interpretações do L3

As oito foram seguidas. Sobre a 6: o servidor aceita `recuperarConteudo` omitido (padrão verdadeiro), como no
contrato.

## Medida

104 regiões de texto num master sintético: recuperação em 9,3 s (8 núcleos, 2 processos `tesseract`).
