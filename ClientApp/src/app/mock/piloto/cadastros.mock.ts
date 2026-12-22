/*
 * Mock do módulo Cadastros (contrato 3.1, itens 1 a 17). O mock não lê o XLSX:
 * toda importação usa a mesma planilha fictícia (`planilhaFicticia`), com linhas
 * prontas, com aviso e com erro; a validação dela segue o mapeamento escolhido.
 */
import {
  Aluno,
  CAMPOS_IMPORTACAO,
  CAMPOS_IMPORTACAO_OBRIGATORIOS,
  CampoImportacao,
  Importacao,
  ImportacaoEnviada,
  ImportacaoLinha,
  LIMITE_PLANILHA_BYTES,
  MATRICULA_REGEX,
  Mapeamento,
  SituacaoAluno,
  TURNOS,
  Turma,
} from '@features/cadastros/models/cadastros.model';
import { semAcento } from '@shared/utils/texto';
import { MockErro, duplicado, invalido, naoEncontrado } from '../mock-erro';
import {
  ArquivoResposta,
  CorpoMultipart,
  ModuloMock,
  PedidoPiloto,
  agora,
  estadoInvalido,
  novoId,
  paginar,
  por,
} from './apoio-mock';
import { DATA_PILOTO, IDS_PILOTO, TENANT_PILOTO, UNIDADE_PILOTO } from './base';
import { criarJob } from './jobs.mock';

export type TurmaMock = Turma & { clienteId: string };
export type AlunoMock = Aluno & { clienteId: string };

type LinhaPlanilha = Record<string, string>;

export type ImportacaoMock = Importacao & {
  clienteId: string;
  /** Unidade de quem enviou, quando o acesso é restrito. */
  unidadeId: string | null;
  planilha: LinhaPlanilha[];
  linhas: (ImportacaoLinha & { turmaId?: string })[];
  ignorarAvisos: boolean;
};

export interface EstadoCadastros {
  turmas: TurmaMock[];
  alunos: AlunoMock[];
  /** Ausente em estado salvo antes da importação. */
  importacoes?: ImportacaoMock[];
}

/** Turmas do cliente, respeitando o escopo de unidade. */
export function turmasVisiveis<E>(p: PedidoPiloto<E>): TurmaMock[] {
  return p
    .estadoDe(cadastrosMock)
    .turmas.filter(
      (t) =>
        t.clienteId === p.ator.clienteId && (!p.ator.unidadeId || t.unidadeId === p.ator.unidadeId),
    );
}

export function alunosVisiveis<E>(p: PedidoPiloto<E>): AlunoMock[] {
  const turmas = new Set(turmasVisiveis(p).map((t) => t.id));
  return p.estadoDe(cadastrosMock).alunos.filter((a) => turmas.has(a.turmaId));
}

type Pedido = PedidoPiloto<EstadoCadastros>;

const igualSeInformado = (params: URLSearchParams, nome: string, valor: unknown) =>
  !params.get(nome) || params.get(nome) === String(valor);

function achar<T extends { id: string }>(itens: T[], id: string): T {
  const item = itens.find((i) => i.id === id);
  if (!item) throw naoEncontrado();
  return item;
}

const publicar = <T extends { clienteId: string }>({ clienteId: _c, ...item }: T) => item;

/* ---------- turmas ---------- */

const comAlunosAtivos = () => new MockErro(409, 'turma-com-alunos', 'A turma tem alunos ativos.');

const temAlunoAtivo = (estado: EstadoCadastros, turmaId: string) =>
  estado.alunos.some((a) => a.turmaId === turmaId && a.ativo);

/** Mantém os campos derivados que outros módulos leem. */
function sincronizar(estado: EstadoCadastros): void {
  for (const turma of estado.turmas) {
    const alunos = estado.alunos.filter((a) => a.turmaId === turma.id);
    turma.quantidadeAlunos = alunos.filter((a) => a.ativo).length;
    for (const aluno of alunos) {
      aluno.turmaNome = `${turma.serie} ${turma.nome}`;
      aluno.unidadeNome = turma.unidadeNome;
    }
  }
}

function gravarTurma(p: Pedido) {
  const atual = p.ids[0] ? achar(turmasVisiveis(p), p.ids[0]) : null;
  const c = p.corpo ?? {};
  const serie = String(c.serie ?? '').trim();
  const nome = String(c.nome ?? '').trim();
  const erros: Record<string, string[]> = {};
  if (!Number.isInteger(c.anoLetivo) || c.anoLetivo < 2000 || c.anoLetivo > 2100) {
    erros['anoLetivo'] = ['O ano letivo vai de 2000 a 2100.'];
  }
  if (!serie || serie.length > 40) erros['serie'] = ['A série tem de 1 a 40 caracteres.'];
  if (!nome || nome.length > 30) erros['nome'] = ['O nome tem de 1 a 30 caracteres.'];
  if (!TURNOS.includes(c.turno)) erros['turno'] = ['Turno inválido.'];
  if (atual && c.unidadeId !== atual.unidadeId) {
    erros['unidadeId'] = ['A unidade da turma não pode ser alterada.'];
  }
  const unidade = p.unidades().find((u) => u.id === c.unidadeId);
  if (!atual && !unidade?.ativo) {
    // Fora do escopo de unidade é 404, como na API.
    if (p.ator.unidadeId && c.unidadeId !== p.ator.unidadeId) throw naoEncontrado();
    erros['unidadeId'] = ['Informe uma unidade ativa do cliente.'];
  }
  if (Object.keys(erros).length) throw invalido(erros);

  const unidadeId = atual?.unidadeId ?? (c.unidadeId as string);
  const repetida = p.estado.turmas.some(
    (t) =>
      t.id !== atual?.id &&
      t.clienteId === p.ator.clienteId &&
      t.unidadeId === unidadeId &&
      t.anoLetivo === c.anoLetivo &&
      t.turno === c.turno &&
      semAcento(t.serie) === semAcento(serie) &&
      semAcento(t.nome) === semAcento(nome),
  );
  if (repetida) throw duplicado('nome de turma nesta unidade, ano, série e turno');
  if (atual?.ativo && c.ativo === false && temAlunoAtivo(p.estado, atual.id)) {
    throw comAlunosAtivos();
  }

  const turma: TurmaMock = atual ?? {
    id: novoId(),
    clienteId: p.ator.clienteId,
    codigo:
      1 +
      Math.max(
        0,
        ...p.estado.turmas.filter((t) => t.clienteId === p.ator.clienteId).map((t) => t.codigo),
      ),
    unidadeId,
    unidadeNome: unidade!.nome,
    anoLetivo: c.anoLetivo,
    serie,
    nome,
    turno: c.turno,
    ativo: true,
    quantidadeAlunos: 0,
    criadoEm: agora(),
    atualizadoEm: agora(),
  };
  Object.assign(turma, {
    anoLetivo: c.anoLetivo,
    serie,
    nome,
    turno: c.turno,
    ativo: c.ativo ?? turma.ativo,
    atualizadoEm: agora(),
  });
  if (!atual) p.estado.turmas.push(turma);
  sincronizar(p.estado);
  return publicar(turma);
}

function desativarTurma(p: Pedido): undefined {
  const turma = achar(turmasVisiveis(p), p.ids[0]);
  if (!turma.ativo) return;
  if (temAlunoAtivo(p.estado, turma.id)) throw comAlunosAtivos();
  turma.ativo = false;
  turma.atualizadoEm = agora();
}

/* ---------- alunos ---------- */

const SITUACOES: SituacaoAluno[] = ['Ativo', 'Transferido', 'Abandono', 'Deficiente'];

const hoje = () => new Date().toISOString().slice(0, 10);

/** `AAAA-MM-DD` existente, entre 1900 e hoje. */
function dataValida(data: string): boolean {
  if (!/^\d{4}-\d{2}-\d{2}$/.test(data)) return false;
  const d = new Date(`${data}T00:00:00Z`);
  return (
    !Number.isNaN(d.getTime()) &&
    d.toISOString().startsWith(data) &&
    data >= '1900-01-01' &&
    data <= hoje()
  );
}

const matriculaValida = (matricula: string) =>
  matricula.length <= 20 && MATRICULA_REGEX.test(matricula);
const nomeValido = (nome: string) => nome.length >= 3 && nome.length <= 150;

const comMatricula = (p: Pedido, matricula: string) =>
  p.estado.alunos.find((a) => a.clienteId === p.ator.clienteId && a.matricula === matricula);

function gravarAluno(p: Pedido) {
  const atual = p.ids[0] ? achar(alunosVisiveis(p), p.ids[0]) : null;
  const c = p.corpo ?? {};
  const matricula = String(c.matricula ?? '').trim();
  const nome = String(c.nome ?? '').trim();
  const situacao: SituacaoAluno = c.situacao ?? 'Ativo';
  const turma = turmasVisiveis(p).find((t) => t.id === c.turmaId);
  const erros: Record<string, string[]> = {};
  if (!matriculaValida(matricula)) {
    erros['matricula'] = ['Use até 20 letras, números, ponto, barra ou hífen.'];
  }
  if (!nomeValido(nome)) erros['nome'] = ['O nome deve ter entre 3 e 150 caracteres.'];
  if (c.dataNascimento && !dataValida(c.dataNascimento)) {
    erros['dataNascimento'] = ['Informe uma data entre 1900 e hoje.'];
  }
  if (!SITUACOES.includes(situacao)) erros['situacao'] = ['Situação inválida.'];
  // Turma inativa não recebe aluno nem tem aluno ativo.
  const ativo = c.ativo ?? atual?.ativo ?? true;
  if (!turma || (!turma.ativo && (turma.id !== atual?.turmaId || ativo))) {
    erros['turmaId'] = ['Informe uma turma ativa.'];
  }
  if (Object.keys(erros).length) throw invalido(erros);
  const outro = comMatricula(p, matricula);
  if (outro && outro.id !== atual?.id) throw duplicado('número de matrícula');

  const aluno: AlunoMock = atual ?? {
    id: novoId(),
    clienteId: p.ator.clienteId,
    matricula,
    nome,
    dataNascimento: null,
    turmaId: c.turmaId,
    turmaNome: '',
    unidadeNome: '',
    situacao,
    ativo: true,
    criadoEm: agora(),
    atualizadoEm: agora(),
  };
  Object.assign(aluno, {
    matricula,
    nome,
    dataNascimento: c.dataNascimento || null,
    turmaId: c.turmaId,
    situacao,
    ativo: c.ativo ?? aluno.ativo,
    atualizadoEm: agora(),
  });
  if (!atual) p.estado.alunos.push(aluno);
  sincronizar(p.estado);
  return publicar(aluno);
}

function desativarAluno(p: Pedido): undefined {
  const aluno = achar(alunosVisiveis(p), p.ids[0]);
  aluno.ativo = false;
  aluno.atualizadoEm = agora();
  sincronizar(p.estado);
}

/* ---------- importação ---------- */

const COLUNAS = [
  'MATRICULA',
  'NOME',
  'DATA_NASC',
  'INEP',
  'TURMA',
  'ANO',
  'TURNO',
  'SITUACAO',
] as const;

const SUGESTAO: Mapeamento = {
  Matricula: 'MATRICULA',
  Nome: 'NOME',
  DataNascimento: 'DATA_NASC',
  Unidade: 'INEP',
  Turma: 'TURMA',
  Serie: 'ANO',
  Turno: 'TURNO',
  Situacao: 'SITUACAO',
};

/** Casa com a massa: E.M. Monte Alegre (INEP 13045600), 5º ano A e B de 2027. */
function planilhaFicticia(): LinhaPlanilha[] {
  const linha = (
    matricula: string,
    nome: string,
    ajuste: Partial<LinhaPlanilha> = {},
  ): LinhaPlanilha => ({
    MATRICULA: matricula,
    NOME: nome,
    DATA_NASC: '12/03/2016',
    INEP: '13045600',
    TURMA: 'B',
    ANO: '5º ano',
    TURNO: 'Matutino',
    SITUACAO: 'Ativo',
    ...(ajuste as LinhaPlanilha),
  });
  const turmaA = { TURMA: 'A', TURNO: 'Vespertino' };
  return [
    linha('2027000001', 'Daniel Exemplo'),
    linha('2027000002', 'Elisa Exemplo', turmaA),
    linha('2019004471', 'Ana Beatriz Exemplo'),
    linha('2027000003', 'Felipe Exemplo', { DATA_NASC: '31/02/2016' }),
    linha('2027000004', 'Gabriela Exemplo', { SITUACAO: 'Licença' }),
    linha('', 'Heitor Exemplo'),
    linha('2027000001', 'Daniel Exemplo'),
    linha('2027000005', 'Isabela Exemplo', { INEP: '13099999' }),
    linha('2027000006', 'João Exemplo', { TURMA: 'C' }),
    linha('2027000007', 'Li'),
  ];
}

const importacoesDe = (p: Pedido) =>
  (p.estado.importacoes ??= []).filter(
    (i) =>
      i.clienteId === p.ator.clienteId && (!p.ator.unidadeId || i.unidadeId === p.ator.unidadeId),
  );

const daRota = (p: Pedido) => achar(importacoesDe(p), p.ids[0]);

function contrato(i: ImportacaoMock): Importacao {
  const { id, estado, anoLetivo, atualizarExistentes, totalLinhas, jobId } = i;
  const { prontas, avisos, erros, importadas } = i;
  return {
    id,
    estado,
    anoLetivo,
    atualizarExistentes,
    totalLinhas,
    prontas,
    avisos,
    erros,
    importadas,
    jobId,
    nomeArquivo: i.nomeArquivo,
    colunas: i.colunas ?? colunasDe(i.planilha),
    mapeamento: i.mapeamento,
    criadoEm: i.criadoEm ?? DATA_PILOTO,
    atualizadoEm: i.atualizadoEm ?? DATA_PILOTO,
  };
}

/** Colunas da planilha com duas amostras, lidas no envio. */
const colunasDe = (planilha: LinhaPlanilha[]) =>
  COLUNAS.map((nome) => ({
    nome,
    amostras: planilha
      .map((l) => l[nome])
      .filter(Boolean)
      .slice(0, 2),
  }));

function enviarPlanilha(p: Pedido): ImportacaoEnviada {
  const { arquivo, campos } = p.corpo as CorpoMultipart;
  if (!arquivo) throw invalido({ arquivo: ['Envie a planilha.'] });
  if (arquivo.tamanho > LIMITE_PLANILHA_BYTES) {
    throw new MockErro(413, 'arquivo-grande', 'A planilha passa de 20 MB.');
  }
  if (!arquivo.nome.toLowerCase().endsWith('.xlsx')) {
    throw new MockErro(415, 'tipo-nao-suportado', 'Envie um arquivo XLSX.');
  }
  const anoLetivo = Number(campos['anoLetivo']);
  if (!Number.isInteger(anoLetivo) || anoLetivo < 2000 || anoLetivo > 2100) {
    throw invalido({ anoLetivo: ['O ano letivo vai de 2000 a 2100.'] });
  }
  const planilha = planilhaFicticia();
  const importacao: ImportacaoMock = {
    id: novoId(),
    clienteId: p.ator.clienteId,
    unidadeId: p.ator.unidadeId,
    nomeArquivo: arquivo.nome.slice(0, 255),
    estado: 'Enviada',
    anoLetivo,
    atualizarExistentes: false,
    totalLinhas: planilha.length,
    prontas: 0,
    avisos: 0,
    erros: 0,
    importadas: 0,
    jobId: null,
    planilha,
    mapeamento: {},
    colunas: colunasDe(planilha),
    linhas: [],
    ignorarAvisos: false,
    criadoEm: agora(),
    atualizadoEm: agora(),
  };
  (p.estado.importacoes ??= []).push(importacao);
  return {
    id: importacao.id,
    estado: importacao.estado,
    nomeArquivo: importacao.nomeArquivo,
    totalLinhas: importacao.totalLinhas,
    colunas: importacao.colunas,
    mapeamentoSugerido: SUGESTAO,
  };
}

function mapear(p: Pedido) {
  const importacao = daRota(p);
  if (importacao.estado !== 'Enviada' && importacao.estado !== 'Validada') {
    throw estadoInvalido('A importação não pode mais ser mapeada.');
  }
  const mapeamento: Mapeamento = p.corpo?.mapeamento ?? {};
  const erros: Record<string, string[]> = {};
  for (const campo of CAMPOS_IMPORTACAO) {
    const coluna = mapeamento[campo];
    if (!coluna) {
      if (CAMPOS_IMPORTACAO_OBRIGATORIOS.includes(campo)) {
        erros[`mapeamento.${campo}`] = ['Escolha a coluna.'];
      }
    } else if (!(COLUNAS as readonly string[]).includes(coluna)) {
      erros[`mapeamento.${campo}`] = ['A planilha não tem essa coluna.'];
    }
  }
  if (Object.keys(erros).length) throw invalido(erros);
  const job = criarJob(p, {
    tipo: 'ValidarImportacao',
    referencia: { tipo: 'Importacao', id: importacao.id },
    total: importacao.totalLinhas,
  });
  Object.assign(importacao, {
    mapeamento,
    atualizarExistentes: !!p.corpo.atualizarExistentes,
    estado: 'Validando',
    jobId: job.id,
    atualizadoEm: agora(),
  });
  return { jobId: job.id };
}

/** `dd/mm/aaaa` ou ISO; `null` se não for uma data aceita. */
function lerData(texto: string): string | null {
  const br = /^(\d{2})\/(\d{2})\/(\d{4})$/.exec(texto);
  const data = br ? `${br[3]}-${br[2]}-${br[1]}` : texto;
  return dataValida(data) ? data : null;
}

function validar(importacao: ImportacaoMock, p: Pedido): void {
  const vistas = new Set<string>();
  const unidades = p.unidades().filter((u) => u.ativo);
  const turmas = turmasVisiveis(p).filter((t) => t.ativo && t.anoLetivo === importacao.anoLetivo);
  const visiveis = new Set(alunosVisiveis(p).map((a) => a.id));

  importacao.linhas = importacao.planilha.map((bruta, indice) => {
    const ler = (campo: CampoImportacao) =>
      (bruta[importacao.mapeamento[campo] ?? ''] ?? '').trim();
    const erros: ImportacaoLinha['mensagens'] = [];
    const avisos: ImportacaoLinha['mensagens'] = [];
    const erro = (campo: string, texto: string) => erros.push({ campo, texto });
    const aviso = (campo: string, texto: string) => avisos.push({ campo, texto });

    const matricula = ler('Matricula');
    if (!matricula) erro('matricula', 'Matrícula vazia.');
    else if (!matriculaValida(matricula)) erro('matricula', 'Matrícula inválida.');
    else if (vistas.has(matricula)) erro('matricula', 'Matrícula repetida no arquivo.');
    vistas.add(matricula);
    const nome = ler('Nome');
    if (!nomeValido(nome)) erro('nome', 'Nome inválido.');

    const unidadeTexto = ler('Unidade');
    const unidade =
      unidades.find((u) => u.codigoInep === unidadeTexto) ??
      unidades.find((u) => semAcento(u.nome) === semAcento(unidadeTexto));
    const turmaTexto = ler('Turma');
    const serieTexto = ler('Serie');
    const turnoTexto = ler('Turno');
    const turma = turmas.find(
      (t) =>
        t.unidadeId === unidade?.id &&
        semAcento(t.nome) === semAcento(turmaTexto) &&
        semAcento(t.serie) === semAcento(serieTexto) &&
        semAcento(t.turno) === semAcento(turnoTexto),
    );
    if (!unidade) erro('unidade', 'Unidade inexistente ou fora do seu acesso.');
    else if (!turma) erro('turma', 'Turma não cadastrada.');

    const existente = matricula ? comMatricula(p, matricula) : undefined;
    if (existente) {
      if (!visiveis.has(existente.id)) erro('matricula', 'Matrícula de aluno de outra unidade.');
      else if (!importacao.atualizarExistentes) erro('matricula', 'Matrícula já cadastrada.');
      else aviso('matricula', 'Aluno existente será atualizado.');
    }

    const dataTexto = ler('DataNascimento');
    const dataNascimento = dataTexto ? lerData(dataTexto) : null;
    if (dataTexto && !dataNascimento) {
      aviso('dataNascimento', 'Data de nascimento inválida: será ignorada.');
    }
    const situacaoTexto = ler('Situacao');
    if (situacaoTexto && !SITUACOES.some((s) => semAcento(s) === semAcento(situacaoTexto))) {
      aviso('situacao', 'Situação desconhecida: entra como Ativo.');
    }

    const resultado = erros.length ? 'Erro' : avisos.length ? 'Aviso' : 'Pronta';
    return {
      linha: indice + 2,
      matricula,
      nome,
      dataNascimento,
      unidadeTexto,
      turmaTexto,
      serieTexto,
      turnoTexto,
      situacaoTexto,
      resultado,
      acao: erros.length ? 'Ignorar' : existente ? 'Atualizar' : 'Incluir',
      mensagens: erros.length ? erros : avisos,
      turmaId: turma?.id,
    };
  });
  const contar = (r: ImportacaoLinha['resultado']) =>
    importacao.linhas.filter((l) => l.resultado === r).length;
  Object.assign(importacao, {
    prontas: contar('Pronta'),
    avisos: contar('Aviso'),
    erros: contar('Erro'),
    estado: 'Validada',
    atualizadoEm: agora(),
  });
}

const aImportar = (i: ImportacaoMock) =>
  i.linhas.filter((l) => l.resultado === 'Pronta' || (l.resultado === 'Aviso' && !i.ignorarAvisos));

function confirmar(p: Pedido) {
  const importacao = daRota(p);
  if (importacao.estado !== 'Validada')
    throw estadoInvalido('Valide a planilha antes de importar.');
  importacao.ignorarAvisos = !!p.corpo?.ignorarAvisos;
  const linhas = aImportar(importacao);
  if (linhas.some((l) => l.acao === 'Incluir' && comMatricula(p, l.matricula!))) {
    throw estadoInvalido('Há matrículas cadastradas depois da validação. Valide novamente.');
  }
  const job = criarJob(p, {
    tipo: 'ImportarAlunos',
    referencia: { tipo: 'Importacao', id: importacao.id },
    total: linhas.length,
  });
  Object.assign(importacao, { estado: 'Importando', jobId: job.id, atualizadoEm: agora() });
  return { jobId: job.id };
}

function gravarImportacao(importacao: ImportacaoMock, p: Pedido): void {
  const linhas = aImportar(importacao);
  for (const l of linhas) {
    const situacao =
      SITUACOES.find((s) => semAcento(s) === semAcento(l.situacaoTexto ?? '')) ?? 'Ativo';
    const dados = { nome: l.nome!, turmaId: l.turmaId!, situacao, atualizadoEm: agora() };
    const atual = comMatricula(p, l.matricula!);
    if (atual) {
      // Célula vazia ou data ignorada não apaga o que já existe.
      Object.assign(atual, dados, { dataNascimento: l.dataNascimento ?? atual.dataNascimento });
    } else {
      p.estado.alunos.push({
        ...dados,
        id: novoId(),
        clienteId: importacao.clienteId,
        matricula: l.matricula!,
        dataNascimento: l.dataNascimento ?? null,
        ativo: true,
        criadoEm: agora(),
        // Preenchidos por `sincronizar`.
        turmaNome: '',
        unidadeNome: '',
      });
    }
  }
  importacao.importadas = linhas.length;
  importacao.estado = 'Concluida';
  sincronizar(p.estado);
}

function relatorio(p: Pedido): ArquivoResposta {
  const importacao = daRota(p);
  if (!['Validada', 'Importando', 'Concluida'].includes(importacao.estado)) {
    throw estadoInvalido('A planilha ainda não foi validada.');
  }
  // Célula que começaria uma fórmula recebe apóstrofo (contrato, item 68).
  const celula = (valor: unknown) => {
    const texto = String(valor ?? '');
    const segura = /^[=+\-@]/.test(texto) ? `'${texto}` : texto;
    return /[;"\r\n]/.test(segura) ? `"${segura.replaceAll('"', '""')}"` : segura;
  };
  const linhas = importacao.linhas.map((l) =>
    [l.linha, l.matricula, l.nome, l.resultado, l.acao, l.mensagens.map((m) => m.texto).join(' ')]
      .map(celula)
      .join(';'),
  );
  const csv = ['linha;matricula;nome;resultado;acao;mensagens', ...linhas].join('\r\n');
  return new ArquivoResposta(
    `\uFEFF${csv}\r\n`,
    'text/csv; charset=utf-8',
    'importacao-relatorio.csv',
  );
}

function cancelar(p: Pedido): undefined {
  const importacao = daRota(p);
  if (!['Enviada', 'Validada', 'Falhou'].includes(importacao.estado)) {
    throw estadoInvalido('Esta importação não pode mais ser cancelada.');
  }
  importacao.estado = 'Cancelada';
  importacao.planilha = [];
  importacao.linhas = [];
}

/* ---------- módulo ---------- */

const IMPORTACAO = /^\/importacoes-alunos\/([^/]+)$/;

export const cadastrosMock: ModuloMock<EstadoCadastros> = {
  nome: 'cadastros',
  semear: () => {
    const base = {
      clienteId: TENANT_PILOTO,
      ativo: true,
      criadoEm: DATA_PILOTO,
      atualizadoEm: DATA_PILOTO,
    };
    const turma = (id: string, codigo: number, nome: string, turno: Turma['turno']): TurmaMock => ({
      ...base,
      id,
      codigo,
      unidadeId: UNIDADE_PILOTO,
      unidadeNome: 'E.M. Monte Alegre',
      anoLetivo: 2027,
      serie: '5º ano',
      nome,
      turno,
      quantidadeAlunos: nome === 'B' ? 2 : 1,
    });
    const aluno = (
      id: string,
      matricula: string,
      nome: string,
      turmaId: string,
      turmaNome: string,
    ): AlunoMock => ({
      ...base,
      id,
      matricula,
      nome,
      dataNascimento: null,
      turmaId,
      turmaNome,
      unidadeNome: 'E.M. Monte Alegre',
      situacao: 'Ativo',
    });
    return {
      turmas: [
        turma(IDS_PILOTO.turmaB, 12, 'B', 'Matutino'),
        turma(IDS_PILOTO.turmaA, 11, 'A', 'Vespertino'),
      ],
      alunos: [
        aluno(
          IDS_PILOTO.alunoAna,
          '2019004471',
          'Ana Beatriz Exemplo',
          IDS_PILOTO.turmaB,
          '5º ano B',
        ),
        aluno(IDS_PILOTO.alunoBruno, '2019004502', 'Bruno Exemplo', IDS_PILOTO.turmaB, '5º ano B'),
        aluno(IDS_PILOTO.alunoCarla, '2019004533', 'Carla Exemplo', IDS_PILOTO.turmaA, '5º ano A'),
      ],
      importacoes: [],
    };
  },
  rotas: [
    {
      metodo: 'GET',
      padrao: /^\/turmas$/,
      perfil: 'Leitor',
      acao: (p) =>
        paginar(
          turmasVisiveis(p)
            .filter((t) =>
              ['unidadeId', 'anoLetivo', 'serie', 'turno', 'ativo'].every((f) =>
                igualSeInformado(p.params, f, t[f as keyof Turma]),
              ),
            )
            .map(publicar),
          p.params,
          {
            texto: (t) => [t.nome, t.serie],
            ordenacao: { nome: por('nome'), serie: por('serie'), anoLetivo: por('anoLetivo') },
            padrao: 'nome',
          },
        ),
    },
    {
      metodo: 'GET',
      padrao: /^\/turmas\/([^/]+)$/,
      perfil: 'Leitor',
      acao: (p) => publicar(achar(turmasVisiveis(p), p.ids[0])),
    },
    {
      metodo: 'POST',
      padrao: /^\/turmas$/,
      perfil: 'Operador',
      status: 201,
      acao: gravarTurma,
    },
    { metodo: 'PUT', padrao: /^\/turmas\/([^/]+)$/, perfil: 'Operador', acao: gravarTurma },
    { metodo: 'DELETE', padrao: /^\/turmas\/([^/]+)$/, perfil: 'Operador', acao: desativarTurma },
    {
      metodo: 'GET',
      padrao: /^\/alunos$/,
      perfil: 'Leitor',
      acao: (p) => {
        const turmas = new Map(turmasVisiveis(p).map((t) => [t.id, t]));
        return paginar(
          alunosVisiveis(p)
            .filter(
              (a) =>
                ['turmaId', 'situacao', 'ativo'].every((f) =>
                  igualSeInformado(p.params, f, a[f as keyof Aluno]),
                ) &&
                ['unidadeId', 'anoLetivo'].every((f) =>
                  igualSeInformado(p.params, f, turmas.get(a.turmaId)![f as keyof Turma]),
                ),
            )
            .map(publicar),
          p.params,
          {
            texto: (a) => [a.nome, a.matricula],
            ordenacao: {
              nome: por('nome'),
              matricula: por('matricula'),
              criadoEm: por('criadoEm'),
            },
            padrao: 'nome',
          },
        );
      },
    },
    {
      metodo: 'GET',
      padrao: /^\/alunos\/([^/]+)$/,
      perfil: 'Leitor',
      acao: (p) => publicar(achar(alunosVisiveis(p), p.ids[0])),
    },
    { metodo: 'POST', padrao: /^\/alunos$/, perfil: 'Operador', status: 201, acao: gravarAluno },
    { metodo: 'PUT', padrao: /^\/alunos\/([^/]+)$/, perfil: 'Operador', acao: gravarAluno },
    { metodo: 'DELETE', padrao: /^\/alunos\/([^/]+)$/, perfil: 'Operador', acao: desativarAluno },

    {
      metodo: 'POST',
      padrao: /^\/importacoes-alunos$/,
      perfil: 'Operador',
      status: 201,
      acao: enviarPlanilha,
    },
    { metodo: 'GET', padrao: IMPORTACAO, perfil: 'Operador', acao: (p) => contrato(daRota(p)) },
    { metodo: 'DELETE', padrao: IMPORTACAO, perfil: 'Operador', acao: cancelar },
    {
      metodo: 'PUT',
      padrao: /^\/importacoes-alunos\/([^/]+)\/mapeamento$/,
      perfil: 'Operador',
      status: 202,
      acao: mapear,
    },
    {
      metodo: 'GET',
      padrao: /^\/importacoes-alunos\/([^/]+)\/linhas$/,
      perfil: 'Operador',
      acao: (p) =>
        paginar(
          daRota(p)
            .linhas.filter((l) => igualSeInformado(p.params, 'resultado', l.resultado))
            .map(({ turmaId: _t, ...l }) => l),
          p.params,
          { texto: (l) => [l.matricula, l.nome] },
        ),
    },
    {
      metodo: 'GET',
      padrao: /^\/importacoes-alunos\/([^/]+)\/relatorio\.csv$/,
      perfil: 'Operador',
      acao: relatorio,
    },
    {
      metodo: 'POST',
      padrao: /^\/importacoes-alunos\/([^/]+)\/confirmar$/,
      perfil: 'Operador',
      status: 202,
      acao: confirmar,
    },
  ],
  aoTerminarJob: {
    ValidarImportacao: (job, p) => {
      const importacao = importacoesDe(p).find((i) => i.jobId === job.id);
      if (!importacao) return;
      if (job.estado === 'Falhou') importacao.estado = 'Falhou';
      else validar(importacao, p);
    },
    ImportarAlunos: (job, p) => {
      const importacao = importacoesDe(p).find((i) => i.jobId === job.id);
      if (!importacao) return;
      if (job.estado === 'Falhou') importacao.estado = 'Falhou';
      else gravarImportacao(importacao, p);
    },
  },
};
