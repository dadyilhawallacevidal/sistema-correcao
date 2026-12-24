# Guia dos módulos do piloto

Para quem implementa **um** dos módulos `Cadastros`, `Templates`, `Avaliacoes`, `Leitura` ou `Resultados`. O que é comum já existe. O contrato é `docs/contratos/api-v1-piloto.md` **mais o adendo** `api-v1-piloto-adendo-1.md` (repositório SistemaCorrecao); onde divergem, vale o adendo.

## 1. Onde escrever

| Pode editar | O que vai lá |
|---|---|
| `src/Modulos/<Modulo>/**` | Domain, Contracts, Application, Infra (controllers em `Infra/Controllers`) e os `.csproj` do módulo |
| `tests/SistemaCorrecao.Testes.Unidade/<Modulo>/**` | testes de domínio e aplicação |
| `tests/SistemaCorrecao.Testes.Integracao/<Modulo>/**` | testes pela API |
| `src/SistemaCorrecao.Infra.Dados/Migracoes/<Modulo>/**` + `AppDbContextModelSnapshot.cs` | a migração do módulo |

**Não edite fora disso.** Faltou algo comum (pacote, porta, enum, auditoria, política)? Não contorne nem duplique: registre no retorno da tarefa o que falta e por quê.

Camadas (skill `dotnet-backend-architecture`): `Domain` (entidades, interfaces de repositório) → `Contracts` (DTOs, interfaces de serviço, portas entre módulos) → `Application` (serviços, validadores, mapeadores manuais, handlers de job) → `Infra` (mapeamentos EF, repositórios, controllers, `Registro<Modulo>.cs`).

Já pronto em cada módulo: os quatro projetos na solução, `Add<Modulo>Modulo` chamado no `Program.cs`, `GET /api/v1/<modulo>/ping` (pode ser removido junto com o teste e a rota declarada quando houver endpoints de verdade), as referências às `Contracts` dos outros módulos que você consome e, em `Templates` e `Leitura`, o motor OMR.

## 2. Entidades e banco

Um `DbContext` só (`AppDbContext`). Ele aplica sozinho toda `IEntityTypeConfiguration<T>` do seu projeto `Infra` (lista em `Infra.Dados/ModulosDeDados.cs`). Não há `DbSet`: use `db.Set<T>()`.

```csharp
public sealed class Turma : EntidadeDeTenant { /* Id, PublicId (Guid v7), CriadoEm, AtualizadoEm, TenantId */ }

internal sealed class TurmaConfiguracao : IEntityTypeConfiguration<Turma>
{
    public void Configure(EntityTypeBuilder<Turma> b)
    {
        b.EhDeTenant("turma");                                   // tabela, public_id único, (tenant_id, id), FK do cliente
        b.Property(t => t.Nome).HasMaxLength(30).UsarColacaoDeNome();
        b.ReferenciaNoTenant<Turma, Unidade>(nameof(Turma.UnidadeId)); // FK composta (RN-30)
        b.HasIndex(t => new { t.TenantId, t.Codigo }).IsUnique();
    }
}
```

- `TenantId` e `CriadoEm`/`AtualizadoEm` são preenchidos pelo interceptor. O filtro de tenant é automático: **não** chame `HasQueryFilter` sem nome nem `IgnoreQueryFilters`.
- Nomes são `snake_case` por convenção; enums com `.HasConversion<string>()`; decimais com `.HasPrecision(...)`; datas sem hora em `DateOnly`.
- FK para tabela **de outro módulo**: guarde o `long` e não configure a FK. Liste essas colunas no retorno; as FKs compostas entram na integração.
- Unidade já existe (Tenancy): pode referenciar.
- Busca sem acento: `query.Buscar(termo, x => x.Nome, x => x.Matricula)`.
- Código sequencial por cliente (vai no QR): `ISequenciaTenant.ProximoAsync(Sequencias.Turma, ct)`.
- Duplicidade e concorrência: chave única no banco; a violação já vira 409. Raiz alterada por operações concorrentes leva `b.ComTokenDeConcorrencia()` (`xmin`; também vira 409) — se a operação só muda filhas, mude a raiz junto.
- Transação: `IUnidadeDeTrabalho.EmTransacaoAsync`.

## 3. Migração (uma por módulo)

```bash
export DOTNET_ROOT=$HOME/.dotnet PATH=$HOME/.dotnet:$PATH
dotnet tool restore
dotnet ef migrations add <Modulo>_Inicial --context AppDbContext \
  --project src/SistemaCorrecao.Infra.Dados --startup-project src/SistemaCorrecao.Api \
  --output-dir Migracoes/<Modulo>
```

- O nome leva o prefixo do módulo. Enquanto não integrar, mantenha **uma** migração: mudou o modelo, apague `Migracoes/<Modulo>`, restaure o snapshot (`git checkout -- src/SistemaCorrecao.Infra.Dados/Migracoes/AppDbContextModelSnapshot.cs`) e gere de novo.
- `--startup-project` na Api é obrigatório (é ela que tem os assemblies dos módulos).
- **A migração `Templates_Desenho` tem SQL de dados escrito à mão** (preenche `qtd_flags` e `qtd_codigo_deficiencia` dos templates existentes conforme a versão do `.txt`). Se ela for gerada de novo, recoloque o SQL: o `dotnet ef` não o recria, e `MigracaoDoDesenhoTestes` falha sem ele. O SQL, no fim do `Up`:

  ```sql
  UPDATE template SET
    qtd_flags = CASE COALESCE(versao_txt, '1.2') WHEN '1.1' THEN 2 ELSE 4 END,
    qtd_codigo_deficiencia = CASE COALESCE(versao_txt, '1.2') WHEN '1.2' THEN 10 WHEN '1.3' THEN 12 ELSE 0 END
  WHERE COALESCE(versao_txt, '1.2') IN ('1.0', '1.1', '1.2', '1.3', '1.4');
  ```
- O `ModelSnapshot` é um só. Trabalhe num `git worktree` próprio (`git worktree add ...` e, dentro dele, `git submodule update --init`). Na integração o snapshot conflita: fica o da `main` e a migração de cada módulo é **gerada de novo**, uma após a outra. Por isso não edite a migração à mão (se precisar, avise).

## 4. API

```csharp
[ApiController]
[Authorize(Policy = Politicas.Leitor)]   // Politicas.{Leitor,Operador,AdminCliente,AdminEmpresa,AdminGeral}: perfil mínimo
[ExigeClienteAtivo]                      // 403 cliente-ativo-obrigatorio
[Route("api/v1/turmas")]
public sealed class TurmasController(ITurmaService turmas) : ControllerBase
```

- `IContextoAtual`: `TenantId`, `UnidadeId` (escopo de unidade: aplicar **você**), `Usuario`.
- Validação: `AbstractValidator<TRequest>` registrado como `IValidator<TRequest>` no `Add<Modulo>Modulo`; o filtro global responde o 400. Listagens: `ParametrosListagem` + `ValidadorDeListagem<T>` + `ConsultaHelper.Interpretar` → `ResultadoPaginado<T>`.
- Erros: `Erro.NaoEncontrado()` (inclusive recurso de outro tenant ou unidade), `Erro.Validacao(campo, msg)`, `Erro.Conflito`, `Erro.Duplicado`, `Erro.EstadoInvalido`, `Erro.Pendencias`, `Erro.ArquivoGrande`, `Erro.TipoNaoSuportado`, `Erro.AcessoNegado`.
- Operação longa: `this.JobAceito(jobId)` (202 + `Location`).
- Upload: `await using var form = await LeitorDeFormulario.LerAsync(Request, new LimitesDeUpload(...), ct)` (lê em fluxo e eleva o limite de 256 KB só ali; ver `Compartilhado.Web`). Confira o tipo pelo conteúdo, nunca pelo nome ou pelo `Content-Type`.
- Download: `this.ArquivoPrivado(...)` (`private, no-store`).
- CSV: `CsvEscritor` (BOM, `;`, vírgula decimal, neutraliza fórmulas).
- Arquivos: `IArmazenamentoArquivos` com `ChaveArquivo.Do(clienteId, "templates", id, "master.png")`; `clienteId` é o id **público** do cliente (`IClienteAtual`, que também dá o slug).
- Auditoria: `IRegistroAuditoria` com as constantes de `TiposAuditoria` (as do piloto já existem). Sem nome de aluno nem conteúdo de QR.

## 5. Portas entre módulos

Cada módulo publica em `Contracts/Integracao.cs` o que os outros consomem e registra um `...Pendente` (lança `NotImplementedException`).

| Porta | Quem implementa | Quem consome |
|---|---|---|
| `IConsultaCadastros` | Cadastros | Avaliacoes, Leitura, Resultados |
| `IConsultaTemplates` | Templates | Avaliacoes, Leitura, Resultados |
| `IConsultaAvaliacoes` | Avaliacoes | Templates, Leitura, Resultados |
| `IParticipacaoAvaliacoes` | Avaliacoes | Leitura |
| `IConsultaLeitura` | Leitura | Avaliacoes, Resultados |
| `ICorrecao` | Resultados | Avaliacoes, Leitura |

- **Dono:** substitua o `...Pendente` pela implementação no `Add<Modulo>Modulo` e teste-a.
- **Consumidor:** programe contra a interface. Nos testes, registre um falso (seção 7). Não referencie o `Domain`/`Infra` de outro módulo nem consulte as tabelas dele.
- As assinaturas são o combinado. Precisa de outra consulta? Peça no retorno.
- Listagens que ordenam por dado de outro módulo (resultados por nome) buscam os participantes pela porta e paginam em memória; no volume do piloto basta.
- Portas internas do desenho (Templates, `Application/Portas/Desenho.cs`): `IDesenhistaDeMaster`, `IMotorDeDesenho` e `ILogosDoCliente`. A de logos é implementada na `Infra` sobre `IClienteAtual`, `IClienteService` e `ILogoService` (`Tenancy.Contracts`) e só entrega PNG ou JPEG: SVG ou logo ausente contam como indisponível.

## 6. Jobs

Os tipos (`TipoJob`) já existem. Cada módulo registra os seus:

| Tipo | Módulo | Reprocessar exige |
|---|---|---|
| `ValidarImportacao`, `ImportarAlunos` | Cadastros | Operador |
| `ExtrairLayout`, `RenderizarDesenho` | Templates | AdminCliente |
| `GerarCartoes`, `GerarListaPresenca` | Avaliacoes | Operador |
| `ProcessarLote`, `LerCartao` | Leitura | Operador |
| `CorrigirSimulado` | Resultados | Operador (também nasce da revisão) |

```csharp
services.AdicionarJob<ExtrairLayoutParametros, ExtrairLayoutJob>(TipoJob.ExtrairLayout, Perfil.AdminCliente);

var jobId = await fila.EnfileirarAsync(
    new NovoJob<ExtrairLayoutParametros>(TipoJob.ExtrairLayout, "Template", templatePublicId, new(layoutId)), ct);
```

- **Salve primeiro, enfileire depois**: `EnfileirarAsync` recusa transação aberta.
- O handler roda com o cliente, o usuário e a unidade de quem enfileirou, num escopo próprio. Parâmetros: só ids e opções (nunca gabarito, resposta ou dado pessoal).
- Tem de ser idempotente (repete em falha transitória, até 3 vezes, e pode ser reprocessado). Salve o que fizer: o que ficar pendente no contexto é descartado.
- Falha permanente: `FalhaPermanenteException`, `InvalidDataException` ou um `Erro.*`. A mensagem vai para o `erro` do job, sem dado pessoal; das demais exceções sai uma mensagem genérica.
- Para marcar o próprio objeto quando o job termina em `Falhou` (importação, layout, lote, cartão), implemente `IJobComFalha<T>`.
- Progresso: `DefinirTotalAsync` e `AvancarAsync`. Fan-out (`ProcessarLote` → `LerCartao`): no pai, `DefinirTotalAsync(n)`, `AguardarFilhos()` e enfileire os filhos com `PaiId = contexto.JobId`; o pai conclui quando o último filho termina. Um nível só.
- `referenciaId` de `ExtrairLayout` e de `RenderizarDesenho` é o id do template (adendo). `LerCartao` só aparece em `GET /jobs` com `referenciaId`.
- `ReaproveitarNaFila = true` para o recálculo de edições seguidas.
- Não use o Hangfire direto.
- `EnfileirarAsync` pode lançar depois do commit: desfaça o estado que esperava o job (ou deixe um marcador que a próxima tentativa consome).
- Manutenção diária sem usuário (expurgo): `ITarefaDiaria` + `services.AdicionarTarefaDiaria<T>()`; roda uma vez por cliente.

## 7. Testes

Unidade: xunit.v3 + NSubstitute (`dotnet-unit-tests`). Integração: PostgreSQL em container (`dotnet-integration-tests`); herde `TesteDeApi` e use o `Mundo M` (empresas, clientes A1/A2/B, unidades, contas).

```csharp
// API com a porta de outro módulo falsa e, se o teste roda jobs, um servidor próprio.
await using var fabrica = Api.FabricaCom(
    s => s.AddSingleton<IConsultaCadastros>(falso), comJobs: true);
var admin = fabrica.Como(M.A1.Admin.Http);

// Escopo já no cliente, para semear dados ou chamar um serviço.
await using var escopo = await fabrica.EscopoDoClienteAsync(M.A1.Admin, M.A1);
var db = escopo.ServiceProvider.GetRequiredService<AppDbContext>();
```

**Isolamento é obrigatório.** `IsolamentoTestes` falha se uma rota não estiver em nenhuma cobertura. Acrescente as rotas em `Rotas<Modulo>.Rotas` (já existe, no `Ping<Modulo>Testes.cs`; formato `GET turmas/{id}`) e escreva o teste de que outro cliente (e a unidade fora do escopo) recebe 404/403 e nada vaza.

```bash
dotnet build SistemaCorrecao.slnx          # sem avisos (avisos são erros)
dotnet test --solution SistemaCorrecao.slnx
```

A máquina tem 7 GB de RAM: não rode várias suítes de integração em paralelo.

## 8. Pacotes

Versões centrais em `Directory.Packages.props`; acrescente só o `<PackageReference Include="..." />` no `.csproj` do módulo. Disponíveis: `ClosedXML` (XLSX), `ZXing.Net` (QR), `SkiaSharp` (imagem e PDF) e, pelo motor, OpenCvSharp4 e PDFtoImage.

PDF é pelo SkiaSharp (o PDFsharp 6.5 exige licença); a imagem Docker tem as fontes DejaVu (`/usr/share/fonts/truetype/dejavu`).

## 9. Motor OMR (Templates e Leitura)

- Submódulo em `externos/omr-engine` (`git submodule update --init`). **Não edite o motor aqui.**
- `AddOmrEngine()` já está registrado. **Não use o `IOmrReader`/`OmrReader` singleton dele**: é um leitor por combinação de calibração (contrato, 6.3).
- Templates implementa o `ILayoutRepository` (contrato, 6.2; chave em `LayoutRef.Chave`) e substitui o embutido (`services.Replace(...)`). Ele é síncrono e fica em cache entre requisições: trate o tenant a partir da chave, abrindo o próprio escopo.
- **Limite atual:** no commit fixado, a extração de layout (`ExtratorLayoutCirculos`) é interna e a leitura não devolve a transformação de alinhamento. As duas entram no motor 0.2.0 (contrato, 6.1); o submódulo será atualizado. Até lá, isole essas duas chamadas atrás de uma interface do seu módulo.

## 10. Decisões

Desvios aceitos no piloto, achados na revisão do backend.

- **`Infra` referencia o `Domain` de outro módulo (item 11).** Só para declarar as FKs compostas (RN-30): `Avaliacoes.Infra` vê Cadastros e Templates; `Leitura.Infra` vê Avaliacoes, Cadastros, Templates e Identidade (usuário não é dado de cliente: FK simples); `Resultados.Infra` vê Avaliacoes, Cadastros e Leitura. `Application` e `Domain` continuam conversando só pelas portas de `Contracts`, com uma referência aceita a mais: `Cadastros.Application → Tenancy` (o `Domain` dele, para as unidades, que são comuns). Não use essas referências para consultar tabela alheia fora delas.
- **Cartão desenhado: o master só muda na publicação (editor de layout master).** Renderizar (`RenderizarDesenho`) grava uma foto em `.../layouts/v{n}/` (`desenho.json`, `perfil.json`, logos, `master.png`, `ref.png`, `layout.json`, prévia) sem tocar no template. Publicar a versão promove `master.png` a master do template e as posições do desenho a `template_posicao`, na mesma transação. A impressão de um layout de origem `Desenho` usa sempre o master e as posições guardados na versão (`ConsultaTemplates.ModeloDeCartaoAsync`), então um master enviado depois não muda o que já foi publicado.
- **`src/Comum/`: código compartilhado por link.** Fontes usadas pela `Infra` de `Avaliacoes` e de `Templates` (`<Compile Include="../../../Comum/..." Link="..." />`). É um desvio da estrutura da seção 1, para não criar um projeto só para isso nem referenciar a `Infra` de outro módulo.
- **Alinhamento de cartão desenhado só com bolhas.** O motor 0.3.0 pode deslocar linhas num cartão sem moldura, linha ou texto; o cartão sai com confiança baixa e vai para revisão. O renderizador avisa (`alinhamento-fraco`) e a publicação é recusada (409 `alinhamento-fraco`, em `VersaoLayout.Publicar`); o editor já começa o desenho com uma moldura e uma linha, e a importação de um layout publicado acrescenta as que não cruzam bolha nem a região do QR.
- **Calibração em `jsonb` (item 14).** O contrato, 1.2, descreve uma coluna por parâmetro em `template_calibracao`; a tabela guarda os valores juntos numa coluna `jsonb`, com os nomes das `OpcoesLeitura` do motor. A API não muda. As faixas são validadas só na aplicação (o banco não as confere) e consultar um parâmetro em SQL exige operadores de JSON.
- **Sem FK: `cartao.leitura_atual_id`.** Fecharia um ciclo (`leitura.cartao_id` já aponta para o cartão). `resultado_pedido.aluno_id` também: 0 é o pedido do simulado inteiro.
- **Escopo de unidade nas contagens.** `IConsultaLeitura.PendenciasAsync` e `CartoesLidosAsync` recebem a unidade de quem pede; nulo conta o simulado inteiro (é o que valem as transições de estado).
- **Limite de envio de 200 MB (item 8).** O contrato, item 50, prevê 500 MB por lote; no piloto o limite é 200 MB (o nginx aceita 220 MB). 500 MB fica para a fase seguinte.

## 11. Desenho v2: fontes, fundo, imagens e recuperação (feature 002)

- **Fontes.** Lista fechada: DejaVu (Sans, Serif, Sans Mono) e Liberation (Sans, Serif, Mono), em
  `ClientApp/src/assets/familias-de-fonte.json`, conferida contra o servidor por `FamiliasDeFonteTestes`. O editor
  carrega os mesmos arquivos do desenhista por `GET /fontes/{arquivo}.ttf` (`FontesDoCartao`), com `@font-face` de
  nome `SC <família>`. **Desvio consciente:** a rota fica fora de `/api/v1` e é anônima, porque o CSS não manda o
  token; só serve os arquivos de fonte. O `proxy.conf.json` do ClientApp a repassa em desenvolvimento.
- **OCR.** `tesseract` com o idioma `por`, instalado na imagem. `Ocr:Executavel` aponta outro binário; sem ele vale o
  `PATH`. Sem o programa, a importação segue só com imagens e avisa `ocr-indisponivel`. O texto reconhecido não vai
  para log.
- **Imagens do template.** Tabela `template_imagem` (uma linha por `imagemId`), arquivo PNG no armazenamento.
  Envio de PNG ou JPEG até 5 MB e 4000 px de lado; guardado com no máximo 2480 px; 20 por template; 30 megapixels
  somados por documento. Quem grava imagem toma a trava do template (`TravasPorTemplate`), que só vale numa
  instância da API.
- **Portas** (`Application/Portas/Desenho.cs`): `IRecuperadorDeConteudo`, `IReconhecedorDeTexto` e
  `ITratadorDeImagem`, além das três da 001.
- **Importação.** Síncrona: 60 s no total, 50 s para a recuperação e 45 s para o OCR. Uma recuperação por vez no
  servidor (503 `importacao-em-andamento`); estouro do total é 503 `importacao-expirou` e nada muda. Teto de 150
  regiões, 200 componentes, 2000 caracteres por texto e 20.000 no documento.
- **Qual master.** O conteúdo sai do master atual quando o hash é o da versão. Se a versão não tem hash (carga
  inicial) ou o master foi reenviado, ele é conferido pelas bolhas (0.4.1): 98% das do layout a até meio raio de um
  anel detectado, com os anéis sem bolha no layout em no máximo 10% do total dele, dão `master-conferido`; senão,
  `master-diferente` e só a geometria.
- **Aparência da grade (0.4.1).** `fundoNumeracao`, `corBolha` e `corNumeracao` são opcionais; a recuperação os tira
  do master (`EstilosDoMaster`). A referência de alinhamento é o próprio master impresso: o scanner em preto e
  branco guarda o cinza em retícula (nos testes, `Digitalizacao.Reticula`), não o corta num limiar.
- **Conferência bloqueante.** Versão desenhada com bolha colorida, fundo, marca d'água ou imagem é lida pelo motor antes de poder
  publicar; bolha que não é detectada ou que parece marcada bloqueia (409 `conferencia-reprovada`).
- **Limpeza branca.** O desenhista apaga o fundo e a marca d'água numa área em volta de cada bolha, antes de imprimir
  os anéis.
- **Fundo claro.** Cor de fundo precisa de luminância a partir de 0,85. Imagem preta com as opacidades padrão (fundo
  0,3, marca d'água 0,15) é recusada como `fundo-escuro`: use imagens claras ou reduza a opacidade.
