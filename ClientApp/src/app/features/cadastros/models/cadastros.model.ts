/* Contrato do piloto: seções 1.1, 2.6 e 3.1 (itens 1 a 17). */
import { EstadoImportacao, SituacaoAluno } from '@shared/models/estados.model';
import { JobAceito } from '@shared/models/job.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { AlunoRef, TurmaRef } from '@shared/models/referencias.model';

export type { EstadoImportacao, SituacaoAluno };
export type Turno = TurmaRef['turno'];
export const TURNOS: Turno[] = ['Matutino', 'Vespertino', 'Noturno', 'Integral'];

export interface Turma extends TurmaRef {
  ativo: boolean;
  quantidadeAlunos: number;
  criadoEm: string;
  atualizadoEm: string;
}

export interface TurmaPayload {
  unidadeId: string;
  anoLetivo: number;
  serie: string;
  nome: string;
  turno: Turno;
  ativo?: boolean;
}

export interface FiltroTurmas extends ParametrosListagem {
  unidadeId?: string;
  anoLetivo?: number;
  serie?: string;
  turno?: Turno;
  ativo?: boolean;
  /** `nome`, `serie` ou `anoLetivo`; `-` = decrescente. */
  ordenar?: string;
}

export const MATRICULA_REGEX = /^[A-Za-z0-9./-]+$/;

export interface Aluno extends AlunoRef {
  /** Data sem hora: `2016-05-10`. */
  dataNascimento: string | null;
  situacao: SituacaoAluno;
  ativo: boolean;
  turmaNome: string;
  unidadeNome: string;
  criadoEm: string;
  atualizadoEm: string;
}

export interface AlunoPayload {
  matricula: string;
  nome: string;
  dataNascimento?: string | null;
  turmaId: string;
  situacao?: SituacaoAluno;
  ativo?: boolean;
}

export interface FiltroAlunos extends ParametrosListagem {
  unidadeId?: string;
  turmaId?: string;
  anoLetivo?: number;
  situacao?: SituacaoAluno;
  ativo?: boolean;
  /** `nome`, `matricula` ou `criadoEm`; `-` = decrescente. */
  ordenar?: string;
}

/* ---------- importação ---------- */

export type CampoImportacao =
  'Matricula' | 'Nome' | 'DataNascimento' | 'Unidade' | 'Turma' | 'Serie' | 'Turno' | 'Situacao';

export const CAMPOS_IMPORTACAO: CampoImportacao[] = [
  'Matricula',
  'Nome',
  'DataNascimento',
  'Unidade',
  'Turma',
  'Serie',
  'Turno',
  'Situacao',
];
export const CAMPOS_IMPORTACAO_OBRIGATORIOS: CampoImportacao[] = [
  'Matricula',
  'Nome',
  'Unidade',
  'Turma',
  'Serie',
  'Turno',
];

export type Mapeamento = Partial<Record<CampoImportacao, string>>;

/** `multipart/form-data`: `arquivo` (XLSX) e `anoLetivo`. */
export const LIMITE_PLANILHA_BYTES = 20 * 1024 * 1024;

export interface ColunaPlanilha {
  nome: string;
  amostras: string[];
}

/** Resposta do upload (`POST /importacoes-alunos`). */
export interface ImportacaoEnviada {
  id: string;
  estado: EstadoImportacao;
  nomeArquivo: string;
  totalLinhas: number;
  colunas: ColunaPlanilha[];
  mapeamentoSugerido: Mapeamento;
}

/** `GET /importacoes-alunos/{id}`. */
export interface Importacao {
  id: string;
  estado: EstadoImportacao;
  anoLetivo: number;
  atualizarExistentes: boolean;
  totalLinhas: number;
  prontas: number;
  avisos: number;
  erros: number;
  importadas: number;
  jobId: string | null;
  nomeArquivo: string;
  colunas: ColunaPlanilha[];
  mapeamento: Mapeamento;
  criadoEm: string;
  atualizadoEm: string;
}

export interface MapeamentoRequest {
  mapeamento: Mapeamento;
  atualizarExistentes: boolean;
}

export type ResultadoLinha = 'Pronta' | 'Aviso' | 'Erro';
export type AcaoLinhaImportacao = 'Incluir' | 'Atualizar' | 'Ignorar';

export interface ImportacaoLinha {
  linha: number;
  matricula: string | null;
  nome: string | null;
  dataNascimento?: string | null;
  unidadeTexto: string | null;
  turmaTexto: string | null;
  serieTexto?: string | null;
  turnoTexto?: string | null;
  situacaoTexto?: string | null;
  resultado: ResultadoLinha;
  acao: AcaoLinhaImportacao;
  mensagens: { campo?: string | null; texto: string }[];
}

export interface ConfirmarImportacaoRequest {
  ignorarAvisos: boolean;
}

/** `PUT .../mapeamento` e `POST .../confirmar` respondem 202. */
export type ImportacaoAceita = JobAceito;
