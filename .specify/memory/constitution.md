# Constituição do Sistema de Correção

Princípios do repositório `sistema` (API .NET 10 em monólito modular e frontend Angular). Derivados de
`docs/GUIA-MODULOS-PILOTO.md`, de `ClientApp/README.md`, do `README.md` e dos contratos da API
(`docs/contratos/` do repositório SistemaCorrecao). Toda spec, plano e tarefa deve respeitá-los.

## Core Principles

### I. Módulos isolados, conversa por portas

Cada módulo tem `Domain` → `Contracts` → `Application` → `Infra`. Um módulo consome outro só pelas
portas em `Contracts/Integracao.cs` (ou pelos contratos públicos do módulo comum, como o Tenancy).
`Application` e `Domain` não referenciam `Domain`/`Infra` de outro módulo nem consultam as tabelas dele.
Referência `Infra → Domain` de outro módulo existe só para declarar chave estrangeira composta. O que é
comum mora no que é comum: não se contorna nem se duplica.

### II. Isolamento de tenant é obrigatório e testado

Toda entidade de cliente usa `EhDeTenant` e referencia outra tabela do tenant com `ReferenciaNoTenant`.
Ninguém usa `IgnoreQueryFilters`. Recurso de outro cliente responde 404. Toda rota nova entra na
cobertura de `IsolamentoTestes` e ganha teste que prova que outro cliente (e, quando há escopo de
unidade, a unidade fora do escopo) recebe 404/403 e nada vaza. Arquivos são guardados sob a chave do
cliente (`ChaveArquivo`).

### III. Testes acompanham o código

Regra de domínio e de aplicação tem teste de unidade (xunit.v3 + NSubstitute). Rota tem teste de
integração pela API contra PostgreSQL em contêiner. Tela, formulário e serviço do frontend têm teste
vitest. `dotnet build` sem avisos (avisos são erros), `dotnet test` e `npm test` verdes são condição de
entrega. Cenário de aceite é testado como está escrito, sem versão mais estreita.

### IV. Nenhum dado pessoal nem segredo fora do lugar

Testes, fixtures, mocks, documentos e exemplos usam só dados sintéticos. Nada de nome, matrícula ou
imagem de cartão real; `_dados-locais/` não é lido nem copiado. Parâmetro de job, log e auditoria levam
só ids e opções: nunca nome de aluno, resposta, gabarito ou conteúdo de QR. Segredo não entra no
repositório.

### V. O banco é do módulo e a concorrência é explícita

Um `DbContext` só (`AppDbContext`); cada módulo gera a própria migração, com o nome do módulo como
prefixo, e não a edita à mão. Raiz alterada por operações concorrentes usa `ComTokenDeConcorrencia`
(`xmin`, que vira 409). Trabalho demorado vira job idempotente: salvar primeiro, enfileirar depois.
Exceção à edição: SQL de **dados** para linhas existentes pode ser acrescentado à migração gerada, sem mudar
as operações de esquema, desde que descrito no `data-model.md`, registrado no guia, coberto por teste sobre
linha preexistente e reaplicado se a migração for gerada de novo.

### VI. O cartão impresso e a leitura descrevem a mesma folha

A geometria usada para ler um cartão tem de corresponder ao master usado para imprimi-lo. Uma mudança
que separe os dois (trocar o master, o layout ou as posições de um template já usado) é recusada ou
versionada; nunca acontece em silêncio.

### VII. Simplicidade e dependências justificadas

Primeiro o que já existe no repositório; depois a plataforma; só então pacote novo, com licença
permissiva e justificativa em `research.md`. Sem abstração para um único uso. O motor OMR é outro
repositório: não é editado pela worktree do sistema; mudança nele é versão nova e atualização do
submódulo.

## Restrições técnicas

- Backend: .NET 10, ASP.NET Core, EF Core 10 com PostgreSQL, erros pelo catálogo `Erro.*`
  (problem details), validação com FluentValidation, mapeamento manual, SkiaSharp para imagem e PDF.
- Frontend: Angular 22 standalone com signals; cada formulário é uma classe que herda de `FormGroup`;
  `shared` não importa de `features`; cores e medidas em variáveis CSS; o mock acompanha o contrato e
  não é referência de segurança.
- Contrato de API: rotas sob `/api/v1`; o que muda no contrato é registrado antes da implementação.
  Autorização é do servidor; guards e menus são conveniência.
- Máquina de desenvolvimento com 7 GB de RAM: não rodar suítes de integração em paralelo.

## Fluxo de trabalho

- Commits em português no formato `<ícone> <Projeto> - <categoria>: <descrição>`, sem rodapé de
  atribuição de IA.
- Uma branch por feature. Quem implementa em paralelo trabalha em `git worktree` próprio, com o
  submódulo inicializado.
- Desvio aceito em relação ao contrato ou ao guia é registrado no guia ou na spec da feature.

## Governance

Esta constituição prevalece sobre preferências de uma spec ou tarefa. Conflito se resolve ajustando a
spec, o plano ou as tarefas; mudar um princípio é uma alteração própria deste arquivo, com versão nova
(MAJOR: remove ou redefine um princípio; MINOR: acrescenta; PATCH: esclarece). Revisões conferem a
conformidade; exceção é justificada na seção *Complexity Tracking* do plano.

**Version**: 1.1.0 | **Ratified**: 2026-12-23 | **Last Amended**: 2026-12-23
