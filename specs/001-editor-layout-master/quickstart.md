# Quickstart: validar o editor de layout master

## Preparação

```bash
git submodule update --init            # motor 0.3.0
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH
dotnet build SistemaCorrecao.slnx      # sem avisos
dotnet test --project tests/SistemaCorrecao.Testes.Unidade
dotnet test --project tests/SistemaCorrecao.Testes.Integracao   # sozinha (7 GB)
cd ClientApp && npm ci && npm test && npm run build
```

Para ver a tela sem backend: `npm run start:mock` e entrar como `gestor@manaus.exemplo` (ClientApp/README.md).

## Roteiro manual (dados fictícios)

1. **US1** — criar template Prova, 40 questões, 4 alternativas, origem "Desenhar no sistema": o editor abre
   e o cadastro mostra 0 letras de código de deficiência e as flags do padrão da versão.
   Arrastar QR, os quatro campos, grade 2 × 20 e quadro de flags (sem código de deficiência); salvar;
   "Renderizar e extrair"; conferir a prévia; publicar; ativar. Cronometrar (SC-001: até 15 minutos com
   logo).
2. **US1.8** — nesse template, tentar enviar master: recusado.
3. **US2** — arrastar um texto sobre uma bolha e renderizar: recusa que aponta o componente. Desfazer.
4. **US3** — logo do cliente, caixa de texto, linha e quadrado; zoom; encaixe; desfazer/refazer.
5. **US4** — template novo com as mesmas quantidades do de origem (inclusive as letras de código), "partir
   de" um template da carga inicial: desenho marcado como importado, sem problema bloqueante.
6. **US5** — template 1.2 com 2 flags e 0 de código; enviar master sintético correspondente e extrair.
7. Gerar cartões de uma prova do template desenhado, imprimir em 100%, preencher, digitalizar e ler: é o
   único passo que confirma o papel (os testes usam imagens sintéticas).
8. Template publicado por desenho, ainda sem uso em prova: voltar para "Enviar arquivo", enviar outro master
   e gerar cartões de uma prova: saem com o cartão desenhado, até publicar um layout do master novo.

Detalhes de requisição e resposta: [contracts/api-desenho.md](./contracts/api-desenho.md).
