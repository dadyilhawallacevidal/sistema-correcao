# ClientApp · Sistema de correção de avaliações

Frontend Angular 22 (standalone, SCSS, sem SSR). Fala com a API pelos contratos `docs/contratos/api-v1-identidade-tenancy.md` e `api-v1-piloto.md` (repositório SistemaCorrecao).

Requisitos: Node 24 e npm 11.

```bash
npm ci
npm run start:mock   # sem backend, http://localhost:4200
npm start            # contra a API, via proxy.conf.json
npm test             # vitest (jsdom), execução única
npm run e2e          # Playwright contra a API real (ver "Testes ponta a ponta")
npm run typecheck:e2e # tipos dos testes ponta a ponta (não entram no `npm test`)
npm run build        # produção em dist/ClientApp/browser
npm run build:mock   # build estático com a API mock (demonstração)
```

## Modo mock

A configuração `mock` troca `environment.ts` por `environment.mock.ts`, que liga o interceptor de `src/app/mock/`. O mock implementa as rotas do contrato em memória (guardada no `localStorage`, chave `sc.mock.v1`; apague-a para recomeçar). Ele existe para desenvolver e testar a tela: **não** é referência de segurança, e o build de produção não o inclui.

Senha de todos os usuários fictícios: `Senha-Forte-2026`.

| E-mail | Perfil | Serve para ver |
|---|---|---|
| `admin@plataforma.exemplo` | AdminGeral | criação de empresas |
| `marina.costa@exemplo.gov.br` | AdminEmpresa | clientes, seleção de cliente |
| `gestor@manaus.exemplo` | AdminCliente | unidades e usuários do cliente |
| `pedro.albuquerque@inove.exemplo` | Operador | troca entre dois clientes |
| `leitor@manaus.exemplo` | Leitor | escopo de uma unidade (só leitura) |
| `novo@manaus.exemplo` | AdminCliente | troca de senha obrigatória |
| `admin@educamais.exemplo` | AdminEmpresa | outra empresa e outro tema (use o domínio dela) |

O domínio simulado é `manaus.correcao.inove.app` (entra direto na SEMED Manaus). Para testar outras identidades, abra com `?dominio=`:

- `/?dominio=inoveideiasesolucoes.com.br`: identidade da empresa; a Marina cai na seleção de cliente;
- `/?dominio=saquarema.educamais.app`: tema Educa+.

O valor fica na aba até ela ser fechada.

## Contra a API

`npm start` usa `proxy.conf.json`: `/api` vai para `http://localhost:5000`. Se a API subir em outra porta, altere `target` no arquivo. A porta do frontend muda com `npm start -- --port 4300`.

A identidade e o login usam o domínio do navegador. Em `localhost` ele não está cadastrado (404 `dominio-desconhecido`, e só o AdminGeral consegue entrar): abra com `?dominio=<domínio cadastrado>` ou fixe `dominio` em `src/environments/environment.development.ts`.

Em produção o app espera a API na mesma origem (`/api/v1`). Para outra origem, altere `apiUrl` em `environment.ts` e libere a origem no CORS da API.

## Testes ponta a ponta

`e2e/*.e2e.ts` (Playwright, Chromium headless) usa o frontend e a API **reais**; o `npm test` não os executa. Antes, suba o PostgreSQL e a API (README da raiz). O `ng serve` é reaproveitado se já estiver no ar, senão o Playwright o inicia.

```bash
npx playwright install chromium   # uma vez
E2E_ADMIN_EMAIL=eu@exemplo.test E2E_ADMIN_SENHA='<senha do AdminGeral>' \
  E2E_ADMIN_SENHA_NOVA='<senha definitiva>' npm run e2e
```

`E2E_ADMIN_SENHA` é a senha do AdminGeral (a mesma de `AdminGeral__Senha` no primeiro acesso). Se a troca for obrigatória, o teste a faz usando `E2E_ADMIN_SENHA_NOVA`; nas rodadas seguintes, essa é a senha que vale. Sem e-mail e senha o teste é pulado. Cada rodada cria uma empresa nova no banco: use um banco de desenvolvimento.

`e2e/desenho-de-cartao.e2e.ts` desenha, renderiza e publica um cartão (leva o `ng serve` e a API com os jobs ligados). Com `E2E_CAPTURAS=<pasta>`, grava as telas do fluxo.

O login tem teto de 20 tentativas por IP a cada 15 minutos: para rodar a suíte várias vezes seguidas, suba a API com `Seguranca__TentativasPorIp` maior.

## Estrutura

```
src/app/
  core/       sessão, interceptores, guards, tema e shell (menu, cabeçalho)
  shared/     componentes e utilitários sem regra de negócio
  features/   auth, dashboard, admin e os módulos do piloto (cadastros, templates,
              avaliacoes, leitura, resultados)
  mock/       API em memória, só no modo mock e nos testes (piloto/: um arquivo por módulo)
```

Para implementar um módulo do piloto, leia [`docs/GUIA-MODULOS-PILOTO.md`](docs/GUIA-MODULOS-PILOTO.md).

`shared` não importa de `features`. Cada formulário é uma classe que herda de `FormGroup`. Cores e medidas são variáveis CSS em `src/styles.scss`; o `TemaService` sobrescreve as de marca com as duas cores do contrato.

## Sessão

- Access token só em memória; refresh token em `sessionStorage`, ou `localStorage` com "Manter conectado".
- Em 401 o interceptor renova uma vez e repete a chamada. A renovação é única por aba e serializada entre abas (Web Locks), porque reusar um refresh revoga a sessão.
- Guards e menu são conveniência: a autorização é do servidor.

Limite conhecido: **duplicar** uma aba sem "Manter conectado" copia o refresh token; quando as duas renovarem, o servidor detecta o reuso e encerra a sessão.
