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

1. **US1** — criar template Prova, 40 questões, 4 alternativas, origem "Desenhar no sistema": o editor abre.
   Arrastar QR, os quatro campos, grade 2 × 20 e quadro de flags; salvar; "Renderizar e extrair"; conferir a
   prévia; publicar; ativar. Cronometrar (SC-001: até 15 minutos com logo).
2. **US1.8** — nesse template, tentar enviar master: recusado.
3. **US2** — arrastar um texto sobre uma bolha e renderizar: recusa que aponta o componente. Desfazer.
4. **US3** — logo do cliente, caixa de texto, linha e quadrado; zoom; encaixe; desfazer/refazer.
5. **US4** — template novo, "partir de" um template da carga inicial: desenho marcado como importado.
6. **US5** — template 1.2 com 2 flags e 0 de código; enviar master sintético correspondente e extrair.
7. Gerar cartões de uma prova do template desenhado, imprimir em 100%, preencher, digitalizar e ler: é o
   único passo que confirma o papel (os testes usam imagens sintéticas).

Detalhes de requisição e resposta: [contracts/api-desenho.md](./contracts/api-desenho.md).
