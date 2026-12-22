# Decisões do backend (fase 2)

Lacunas do contrato `api-v1-identidade-tenancy.md` fechadas na implementação. O contrato não foi alterado.

## Pontos que o contrato não prevê e merecem confirmação

Três regras são **mais restritivas** que o texto do contrato. Foram adotadas para não abrir caminho de um cliente para outro.

1. **Conta que atende vários clientes.** O `AdminCliente` não altera, desativa nem redefine a senha de um usuário que também tem vínculo com outro cliente (403). Redefinir a senha daria a ele acesso aos dados do outro cliente. Quem faz isso é o `AdminEmpresa` ou o `AdminGeral`.
2. **Quem está restrito a uma unidade não escreve em `/usuarios` nem em vínculos** (403), para não ampliar o próprio escopo criando outra conta.
3. **Sessão revogada perde o access token na hora.** Logout, troca de cliente, troca ou redefinição de senha, desativação do usuário, mudança de perfil, mudança da unidade de um vínculo (só as sessões naquele cliente) e remoção de vínculo invalidam os tokens já emitidos (conferência do `jti` no banco a cada requisição). Desativar **cliente ou empresa** não: vale o contrato (até 15 min).

## Sessão e login

- O `jti` do access token fica gravado na linha do refresh token; a sessão é o conjunto de refresh com o mesmo identificador. Não há claim além dos do contrato.
- A validade do refresh é absoluta (12 h, ou 7 dias com `manterConectado`, contados do login); a rotação não a estende.
- Logout aceita o token de uma sessão já encerrada (idempotente). Um `refreshToken` de outro usuário no corpo é ignorado.
- `dominio` ausente ou desconhecido: 401 `credenciais-invalidas` para quem não é `AdminGeral`. Essa falha conta para o bloqueio.
- O bloqueio é por e-mail, exista ele ou não. Não há rate limit geral.
- A tentativa de senha é contada no banco **antes** de o hash ser conferido, no login e em `trocar-senha`: em paralelo, só 5 senhas são conferidas. O sucesso zera a contagem. Efeito colateral: mais de 5 entradas simultâneas na mesma conta recebem 429, mesmo com a senha certa.
- O login tem também um teto por IP: 20 tentativas (certas ou erradas) a cada 15 min, em janela fixa, com 429 `muitas-tentativas` (`Seguranca__TentativasPorIp`). A contagem fica em memória, por instância.
- O IP vem da conexão. `X-Forwarded-For` só é lido de proxy confiável: a própria máquina e os listados em `Proxy__Confiaveis__0`, `__1`… (IP do proxy). **Atrás de um proxy em outra máquina ou container, sem essa variável todos os usuários dividem a mesma cota.**
- A identidade pública também responde para empresa ou cliente desativado (a tela de login mostra a marca e o login recusa).
- `AdminGeral` semeado sempre com troca de senha obrigatória.

## Autorização e escopo

- Só `AdminGeral` promove a `AdminGeral` (a empresa passa a `null`). Um `AdminGeral` não é rebaixado (400 em `perfil`).
- `DELETE /usuarios/{id}/vinculos/{clienteId}` pelo `AdminCliente` responde 204 mesmo sem vínculo, para usuário da mesma empresa com perfil até `AdminCliente`: depois de removido, o usuário deixa de ser visível, e repetir o `DELETE` precisa continuar em 204.
- Filtro `clienteId`/`empresaId` desconhecido ou alheio: em `/usuarios`, 404; em `/clientes`, página vazia. `empresaId` em `/usuarios` é ignorado para quem não é `AdminGeral`.
- `PUT` sem `ativo` mantém o valor atual (os demais campos opcionais ausentes viram `null`).

- **Rota sem atributo exige login** (`FallbackPolicy`), com a mesma conferência de sessão e de troca de senha das demais. Rota anônima precisa de `[AllowAnonymous]`. Endereço inexistente continua 404 e método errado, 405.
- Auditoria: além de criação e desativação por `DELETE`, ficam registradas a desativação e a reativação por `PUT` (`desativacao`, `reativacao`) e as mudanças de vínculo (`criacao`, `alteracao`, `remocao`, com detalhe `vinculo`). Os vínculos criados junto com o usuário entram no evento de criação dele.

## Dados

- Banco: **PostgreSQL** (Npgsql + EF Core 10; versão mínima 16). `Microsoft.Bcl.Cryptography` fica fixado acima do mínimo transitivo por causa de aviso de vulnerabilidade.
- O vínculo liga usuário e cliente por `cliente_id` e **não** tem filtro global: é dado de identidade que atravessa clientes, com escopo explícito na aplicação. Só as entidades `IDeTenant` têm o filtro (nomeado `tenant`).
- FK composta `(cliente_id, unidade_id)` → `unidade(tenant_id, id)`, modelada no EF sobre a chave alternativa da unidade.
- Nomes usam a colação ICU `sc_nome` (`und-u-ks-level2`, não determinística): únicos ignoram caixa e **distinguem** acentos, e a ordenação é a de um texto em português. A busca ignora caixa e acentos (`unaccent` + `ILIKE`, em `BuscaHelper`). E-mail, slug e domínio são gravados em minúsculas pela aplicação.
- `DateTime` é `timestamptz` e sempre UTC.
- A unicidade de domínio **entre** empresas e clientes é conferida pela aplicação; duas criações simultâneas podem passar (dentro de cada tabela há índice único).
- `GET /empresas` devolve o tema efetivo (com os padrões da plataforma); o cliente devolve `tema` (pode ter `null`) e `temaEfetivo`.

## Arquivos e HTTP

- Corpo de requisição: no máximo **256 KB** (Kestrel e IIS); o `PUT` de logo amplia para 2 MB, e o arquivo continua limitado a 1 MB. Acima disso, 413 `arquivo-grande` (o único 413 do contrato).
- CORS: `http://localhost:4200` é padrão só em Development. Fora dele, sem `Cors__Origens__0` a API não sobe.
- SVG: no máximo 256 atributos por elemento; só as declarações de namespace `xmlns`, `xmlns:svg` e `xmlns:xlink` são mantidas; dentro de `<style>` só fica texto (filhos saem antes da validação). Toda regex tem limite de 250 ms.
- O `Content-Type` declarado da parte só gera 415 quando é um dos três tipos aceitos e difere do conteúdo detectado; fora disso, vale o conteúdo (ou 415 se ele não for PNG, JPEG ou SVG).
- A API escuta em `http://localhost:5000` (alvo do proxy do Angular). Swagger só em Development.
- Logs: Serilog no console.

## Jobs em segundo plano (fundação do piloto)

- O estado do job é o da tabela `job`; o Hangfire só entrega. As três tentativas são contadas pelo executor (espera de 30 s e 2 min); o retry do próprio Hangfire cobre apenas falha de infraestrutura fora do handler.
- **Mais restritivo que o contrato (confirmar):** quem está restrito a uma unidade só vê e reprocessa os jobs que ele mesmo enfileirou.
- **Rota acrescentada ao contrato:** `POST /api/v1/jobs/painel` (AdminGeral) troca o Bearer por um cookie `HttpOnly`, `SameSite=Strict`, restrito a `/hangfire`, porque o navegador não manda o `Authorization` ao abrir o painel.
- O job roda no nome de quem o enfileirou (perfil e e-mail atuais do usuário) e com a unidade daquele momento.
- Fan-out tem um nível: o pai conta os filhos por atualização atômica e conclui no último.

## Motor, SPA e imagem

- O motor OMR entra como submódulo git e `ProjectReference`, não como pacote. O commit fixado não tem a extração de layout pública nem a transformação de alinhamento na leitura (contrato, 6.1).
- A API serve o Angular de `wwwroot` sem autenticação (só arquivos estáticos); `index.html` vai com `no-cache`. `/api/*` inexistente continua 404.
- A imagem é Ubuntu 24.04 (base oficial do `aspnet:10.0`) e instala GTK, exigido pelo runtime nativo oficial do OpenCvSharp.
