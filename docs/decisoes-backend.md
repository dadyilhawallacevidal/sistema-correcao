# Decisões do backend (fase 2)

Lacunas do contrato `api-v1-identidade-tenancy.md` fechadas na implementação. O contrato não foi alterado.

## Pontos que o contrato não prevê e merecem confirmação

Três regras são **mais restritivas** que o texto do contrato. Foram adotadas para não abrir caminho de um cliente para outro.

1. **Conta que atende vários clientes.** O `AdminCliente` não altera, desativa nem redefine a senha de um usuário que também tem vínculo com outro cliente (403). Redefinir a senha daria a ele acesso aos dados do outro cliente. Quem faz isso é o `AdminEmpresa` ou o `AdminGeral`.
2. **Quem está restrito a uma unidade não escreve em `/usuarios` nem em vínculos** (403), para não ampliar o próprio escopo criando outra conta.
3. **Sessão revogada perde o access token na hora.** Logout, troca de cliente, troca ou redefinição de senha, desativação do usuário, mudança de perfil e remoção de vínculo invalidam os tokens já emitidos (conferência do `jti` no banco a cada requisição). Desativar **cliente ou empresa** não: vale o contrato (até 15 min).

## Sessão e login

- O `jti` do access token fica gravado na linha do refresh token; a sessão é o conjunto de refresh com o mesmo identificador. Não há claim além dos do contrato.
- A validade do refresh é absoluta (12 h, ou 7 dias com `manterConectado`, contados do login); a rotação não a estende.
- Logout aceita o token de uma sessão já encerrada (idempotente). Um `refreshToken` de outro usuário no corpo é ignorado.
- `dominio` ausente ou desconhecido: 401 `credenciais-invalidas` para quem não é `AdminGeral`. Essa falha conta para o bloqueio.
- O bloqueio é por e-mail, exista ele ou não. Não há rate limit geral.
- A identidade pública também responde para empresa ou cliente desativado (a tela de login mostra a marca e o login recusa).
- `AdminGeral` semeado sempre com troca de senha obrigatória.

## Autorização e escopo

- Só `AdminGeral` promove a `AdminGeral` (a empresa passa a `null`). Um `AdminGeral` não é rebaixado (400 em `perfil`).
- `DELETE /usuarios/{id}/vinculos/{clienteId}` pelo `AdminCliente` responde 204 mesmo sem vínculo, para usuário da mesma empresa com perfil até `AdminCliente`: depois de removido, o usuário deixa de ser visível, e repetir o `DELETE` precisa continuar em 204.
- Filtro `clienteId`/`empresaId` desconhecido ou alheio: em `/usuarios`, 404; em `/clientes`, página vazia. `empresaId` em `/usuarios` é ignorado para quem não é `AdminGeral`.
- `PUT` sem `ativo` mantém o valor atual (os demais campos opcionais ausentes viram `null`).

## Dados

- Pomelo 9 exige EF Core 9; os projetos são `net10.0` com EF Core 9. `MySqlConnector` e `Microsoft.Bcl.Cryptography` estão fixados em versões sem os avisos de vulnerabilidade das dependências transitivas.
- O vínculo liga usuário e cliente por `cliente_id` e **não** tem filtro global: é dado de identidade que atravessa clientes, com escopo explícito na aplicação. Só `unidade` é dado de tenant nesta fase (`tenant_id`, filtro global e interceptor).
- FK composta `(cliente_id, unidade_id)` → `unidade(tenant_id, id)` escrita à mão na migração inicial.
- Nomes únicos ignoram caixa e **distinguem** acentos (`utf8mb4_0900_as_ci`); a busca ignora os dois.
- A unicidade de domínio **entre** empresas e clientes é conferida pela aplicação; duas criações simultâneas podem passar (dentro de cada tabela há índice único).
- `GET /empresas` devolve o tema efetivo (com os padrões da plataforma); o cliente devolve `tema` (pode ter `null`) e `temaEfetivo`.

## Arquivos e HTTP

- O `Content-Type` declarado da parte só gera 415 quando é um dos três tipos aceitos e difere do conteúdo detectado; fora disso, vale o conteúdo (ou 415 se ele não for PNG, JPEG ou SVG).
- A API escuta em `http://localhost:5000` (alvo do proxy do Angular). Swagger só em Development.
- Hangfire: só o ponto de extensão `AdicionarTarefasEmSegundoPlano`. Logs: Serilog no console.
