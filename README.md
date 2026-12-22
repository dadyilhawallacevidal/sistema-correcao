# SistemaCorrecao (sistema único)

Sistema único de correção de provas. Backend .NET 10 (`src/`) e frontend Angular (`ClientApp/`, com README próprio).

A fase 2 entrega identidade e tenancy: empresas, clientes (tenants), unidades, usuários, vínculos, login, logos e identidade visual por domínio. O contrato da API está em `docs/contratos/api-v1-identidade-tenancy.md` (repositório SistemaCorrecao).

## Obter o código

O motor OMR é um submódulo privado em `externos/omr-engine` (acesso ao repositório OMR-Engine por SSH):

```bash
git clone --recurse-submodules <url-do-repositorio>
git submodule update --init            # em clone ou worktree já existente
```

## Requisitos

- SDK do .NET 10
- Docker (PostgreSQL de desenvolvimento e testes de integração)
- Node 24 e npm 11, só para o `ClientApp`

## Como rodar

```bash
docker compose up -d --wait                  # PostgreSQL 16 em 127.0.0.1:5432
dotnet run --project src/SistemaCorrecao.Api # http://localhost:5000
```

Em `Development` a API aplica as migrações sozinha e, se `AdminGeral__Email`/`AdminGeral__Senha` não estiverem definidos, cria `admin@sistema.local` com uma senha temporária que aparece **uma vez** no log (nível `WRN`). O primeiro login exige trocar a senha.

Para escolher as credenciais antes da primeira subida:

```bash
AdminGeral__Email=eu@exemplo.test AdminGeral__Senha='Uma-Senha-Forte-1' dotnet run --project src/SistemaCorrecao.Api
```

O administrador só é semeado quando ainda não existe nenhum `AdminGeral`.

- Swagger (só em Development): <http://localhost:5000/swagger>
- Saúde: `GET /api/v1/health` (processo) e `GET /api/v1/health/ready` (banco e armazenamento)

### Login e domínio

Todo usuário, exceto o `AdminGeral`, só entra pelo domínio da própria empresa ou de um cliente em que tem vínculo. Em desenvolvimento, cadastre o `dominio` da empresa ou do cliente e informe o mesmo valor no login (no Angular, `?dominio=<domínio>` na URL). Para usar `localhost` direto, cadastre `localhost` como domínio.

### Frontend

```bash
cd ClientApp && npm ci && npm start          # http://localhost:4200, com proxy de /api para a porta 5000
```

## Variáveis de ambiente

`.env.example` traz a lista pronta. O `docker compose` lê o arquivo `.env`; a API **não** lê `.env`: exporte as variáveis no shell ou configure-as no serviço.

| Variável | Obrigatória | Padrão | Para que serve |
|---|---|---|---|
| `ConnectionStrings__Principal` | sim (fora de Development) | banco do compose em Development | Conexão PostgreSQL (`Host=…;Port=5432;Database=…;Username=…;Password=…`). O usuário precisa ser dono do banco (a migração cria a extensão `unaccent` e uma colação ICU) |
| `Jwt__Chave` | sim (fora de Development) | chave de dev, marcada `APENAS-DESENVOLVIMENTO` | Assinatura HS256; mínimo 32 bytes. A chave de dev impede a subida fora de Development |
| `Jwt__Emissor` / `Jwt__Audiencia` | não | `sistema-correcao` / `sistema-correcao-web` | Claims `iss` e `aud` |
| `AdminGeral__Email` / `__Senha` / `__Nome` | no primeiro uso | gerados em Development | Primeiro administrador da plataforma |
| `Armazenamento__Caminho` | não | `/dados/armazenamento`; `.dados` em Development | Pasta dos arquivos (logos, masters, PDFs, imagens); relativa à pasta da aplicação |
| `Jobs__Servidor` | não | `true` | Este processo executa os jobs; `false` só enfileira |
| `Jobs__Trabalhadores` / `__Fila` | não | `4` / `default` | Jobs simultâneos e nome da fila do Hangfire |
| `Jobs__IntervaloDeConsultaMs` / `__EsperaDeTentativaSegundos` | não | `2000` / `30` | Consulta à fila e espera antes de repetir um job que falhou |
| `Banco__MigrarNaInicializacao` | não | `true` em Development, `false` fora | Aplica as migrações ao subir |
| `Cors__Origens__0` | sim, fora de Development | `http://localhost:4200` só em Development | Origens liberadas (`__1`, `__2`… para mais); sem ela a API não sobe |
| `Seguranca__IteracoesHash` | não | `600000` | Iterações do PBKDF2 |
| `Seguranca__TentativasPorIp` | não | `20` | Tentativas de login por IP a cada 15 minutos |
| `Proxy__Confiaveis__0` | se o proxy estiver em outra máquina | só a própria máquina | IP do proxy cujo `X-Forwarded-For` vale (`__1`, `__2`… para mais) |
| `ASPNETCORE_ENVIRONMENT` | não | `Production` | `Development` liga Swagger, chave e senha de dev |

A API não termina TLS: em produção, publique-a atrás de um proxy com HTTPS, na mesma origem do Angular.

## Jobs em segundo plano

Os trabalhos demorados rodam no Hangfire, no mesmo PostgreSQL (schema `hangfire`, criado sozinho). O estado de cada um fica na tabela `job` e é consultado em `GET /api/v1/jobs`.

O painel `/hangfire` é só do `AdminGeral`. Como o navegador não manda o token, chame antes `POST /api/v1/jobs/painel` com o `Authorization: Bearer` do administrador: a resposta grava um cookie `HttpOnly` restrito a `/hangfire`, que vale enquanto o token valer.

## Imagem Docker

Uma imagem só: a API serve o Angular compilado, na mesma origem. O `docker build` precisa do submódulo do motor já populado.

```bash
docker build -t sistema-correcao:dev .
docker run -p 8080:8080 \
  -e ConnectionStrings__Principal='Host=…;Database=sistema_correcao;Username=…;Password=…' \
  -e Jwt__Chave="$(openssl rand -base64 48)" \
  -e Cors__Origens__0=https://sistema.exemplo.test \
  -e AdminGeral__Email=admin@exemplo.test -e AdminGeral__Senha='Uma-Senha-Forte-1' \
  -e Banco__MigrarNaInicializacao=true \
  -v sistema-arquivos:/dados/armazenamento \
  sistema-correcao:dev
```

Só `linux/amd64`. A porta é a 8080, sem TLS; o `HEALTHCHECK` usa `/api/v1/health/ready`. Em produção, atrás de um proxy HTTPS em outra máquina ou contêiner, informe `Proxy__Confiaveis__0`.

No GitHub Actions, o repositório precisa do segredo `GH_PAT`: token com `Contents: read` neste repositório e no OMR-Engine.

## Migrações

```bash
dotnet tool restore
dotnet ef migrations add NomeDaMudanca --context AppDbContext \
  --project src/SistemaCorrecao.Infra.Dados --startup-project src/SistemaCorrecao.Api --output-dir Migracoes/<Modulo>
dotnet ef database update --context AppDbContext --project src/SistemaCorrecao.Infra.Dados --startup-project src/SistemaCorrecao.Api
```

As migrações não têm SQL escrito à mão: até a chave estrangeira composta `fk_vinculo_unidade_do_mesmo_cliente` (um vínculo nunca aponta para unidade de outro cliente) está no modelo.

## Testes

```bash
dotnet test --project tests/SistemaCorrecao.Testes.Unidade     # domínio, aplicação e arquivos, sem I/O externo
dotnet test --project tests/SistemaCorrecao.Testes.Integracao  # API completa sobre PostgreSQL em container
```

A integração inclui a bateria de isolamento (`IsolamentoTestes`). Ela falha se surgir uma rota que ninguém classificou: ao criar um endpoint, declare a rota na `CoberturaDeRotas` do módulo e escreva o teste contra o recurso alheio.

## Organização

```text
src/
  SistemaCorrecao.Api/             host, controllers, autenticação, ProblemDetails, health
  SistemaCorrecao.Compartilhado/   tipos base, erros, paginação, contexto de tenant, CSV, portas comuns
  SistemaCorrecao.Compartilhado.Web/ políticas, respostas (202, download), upload multipart
  SistemaCorrecao.Infra.Dados/     DbContext PostgreSQL, migrações, filtro de tenant, auditoria
  SistemaCorrecao.Infra.Arquivos/  arquivos em disco, validação de imagem, sanitização de SVG
  SistemaCorrecao.Infra.Jobs/      Hangfire: fila, executor e painel
  Modulos/{Identidade,Tenancy,Jobs,…}/ Contracts, Domain, Application, Infra
tests/
  SistemaCorrecao.Testes.Unidade/
  SistemaCorrecao.Testes.Integracao/
```

As decisões tomadas fora do contrato estão em [`docs/decisoes-backend.md`](docs/decisoes-backend.md).
