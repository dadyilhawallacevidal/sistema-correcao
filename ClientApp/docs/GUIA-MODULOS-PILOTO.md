# Guia dos módulos do piloto

Fundação pronta: rotas, menu, componentes compartilhados, modelos do contrato
(`docs/contratos/api-v1-piloto.md`, repositório SistemaCorrecao) e mock. Cada executor
implementa **um** módulo.

## Regra: não editar fora da sua pasta

Cada módulo escreve **somente** em:

- `src/app/features/<modulo>/` (páginas, componentes, forms, services, `models/`, `<modulo>.routes.ts`, specs);
- `src/app/mock/piloto/<modulo>.mock.ts` (e o spec `<modulo>.mock.spec.ts`, se quiser).

`shared/`, `core/`, `app.routes.ts`, menu, estilos globais, `mock-api.ts`, `base.ts`, `jobs.mock.ts`
e `piloto/index.ts` não mudam. Faltou algo compartilhado: avise quem coordena. Importar tipos de
outra feature (leitura) é permitido. Vários executores usam a mesma árvore: commite só os seus
caminhos (`git add <caminhos>`).

| Módulo | Telas (rotas já no menu) | Rotas da API (mock) |
|---|---|---|
| `cadastros` | `/cadastros/alunos`, `/turmas`, `/importacao` | `/turmas`, `/alunos`, `/importacoes-alunos` |
| `templates` | `/templates` | `/templates` |
| `avaliacoes` | `/avaliacoes/simulados` | `/simulados` (e `/prova`, `/documentos`, `/transicoes`), `/documentos` |
| `leitura` | `/leitura/lotes`, `/revisao`, `/alertas` | `/lotes`, `/cartoes`, `/revisao`, `/alertas` |
| `resultados` | `/resultados` | `/simulados/{id}/resultados`, `/resumo*`, `/recalcular`, `.csv` |

`/unidades` já existe (agora com `codigo`) e `/jobs` está completo.

## Rotas

Edite só o seu `<modulo>.routes.ts`: troque o `loadComponent` do placeholder e acrescente rotas
filhas (`:id`, `novo`). Mantenha `data: { titulo, trilha }`. O pai já exige cliente ativo
(e Operador em `templates` e `leitura`); proteja escrita com `perfilMinimoGuard(...)` e esconda
ações com `auth.perfil()` / `auth.restritoAUnidade()`. `data`, params e query chegam como `input()`.

Links entre módulos: `/resultados?simuladoId=`, `/leitura/lotes?simuladoId=`,
`/leitura/revisao?loteId=`, `/leitura/alertas?tipo=`, `/avaliacoes/simulados`.

## O que já existe

| Precisa de | Use |
|---|---|
| Listagem paginada | `app-consulta` (`Coluna.ordenar`/`num`; `[chave]` sem `id`; filtro `tipo: 'data'`; `recarregar()`, `irPara(1)`) |
| CRUD | estender `RecursoService` (`@shared/services/recurso.service`) |
| Formulário | classe `extends FormGroup` + `app-dynamic-form` (inclui `number`, `date`, `textarea`) + `Envio` |
| Cabeçalho, abas, etapas, avisos, KPI | `app-page-header`, `app-abas` (`query`, `contador`), `app-passos`, `app-aviso`, `app-kpi` |
| Confirmar / pedir motivo | `DialogoService.confirmar()` / `pedirTexto()` |
| Upload | `app-upload-arquivos` + `enviarComProgresso()` (`[progresso]`) |
| Operação 202 | `<app-acompanhar-job [jobId]="id()" (concluido)="..." />` ou `JobService.acompanhar()` |
| PDF, ZIP, CSV, PNG | `DownloadService.baixar()` / `obter()` (nunca `href` direto) |
| Imagem com zoom e retângulos | `app-visualizador-imagem` (`[larguraReferencia]`, `[foco]`, `(marcacaoClicada)`) |
| Escolher turma, unidade, simulado, aluno, template | `<app-seletor [fonte]="fontes.turmas(() => ({ unidadeId }))" formControlName="turmaId" />` (`FontesSeletor`; `multiplo`) |
| Estado (simulado, lote, cartão, job…) | `<app-estado maquina="cartao" [estado]="c.estado" />`; `opcoesEstado()`, `classeEstado()` |
| Nota, %, data, bytes | pipes `nota`, `percentual`, `dataBr`, `dataHora`, `bytes` (`@shared/pipes/formato.pipes`) |

Erros: toasts são automáticos. Para tratar na tela (ex.: 409 `pendencias`), passe
`context: new HttpContext().set(SEM_TOAST, true)`.

## Mock

Seu arquivo já está registrado em `mock/piloto/index.ts`. Em `ModuloMock`:

- `semear()`: estado inicial. Use `IDS_PILOTO`, `TENANT_PILOTO` de `base.ts`; não troque ids.
- `rotas`: `{ metodo, padrao, perfil, status?, acao(p) }`. O `MockApi` já exige token, perfil e
  cliente ativo; **filtrar por `p.ator.clienteId` e `p.ator.unidadeId` é seu**. Erros: `MockErro`,
  `naoEncontrado()`, `estadoInvalido()`. Listas: `paginar()`.
- Outro módulo: `p.estadoDe(cadastrosMock)`, `turmasVisiveis(p)`, `alunosVisiveis(p)` (mantenha
  esses exports e os `GET` de lista e detalhe que o seletor usa).
- 202: `const job = criarJob(p, { tipo, total }); return { jobId: job.id };` e o efeito em
  `aoTerminarJob: { ImportarAlunos: (job, p) => ... }`. `falharCom` simula falha.
- Arquivo: `return new ArquivoResposta(conteudo, 'application/pdf', 'nome.pdf')`.
- `multipart`: `p.corpo` é `CorpoMultipart` (`arquivo`, `arquivos`, `campos`).

Mudou o formato da semente? Apague `sc.mock.v1` do `localStorage`.

## Testes

`configurarComMock()`, `entrar(email, IDS.manaus)`, `renderizar()` em `src/testing/apoio.ts`.
Só o seu módulo: `npm test -- --include='src/app/features/<modulo>/**/*.spec.ts'`.
