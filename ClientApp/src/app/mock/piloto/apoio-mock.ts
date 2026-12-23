/* Peças comuns dos mocks dos módulos do piloto. Não importa `mock-api` (evita ciclo). */
import { Perfil } from '@core/models/perfil.model';
import { Unidade } from '@features/admin/models/admin.model';
import { Job, TipoJob } from '@shared/models/job.model';
import { semAcento } from '@shared/utils/texto';
import { MockErro } from '../mock-erro';

export interface AtorMock {
  usuarioId: string;
  nome: string;
  perfil: Perfil;
  /** Cliente ativo: filtre tudo por ele. */
  clienteId: string;
  /** Preenchido = acesso restrito a uma unidade. */
  unidadeId: string | null;
}

/** Parte `arquivo` vem com `dataUrl`; as partes `arquivos`, só com os metadados. */
export interface ArquivoEnviadoMock {
  nome: string;
  tipo: string;
  tamanho: number;
  dataUrl: string;
}

/** Forma do `corpo` quando a requisição é `multipart`. */
export interface CorpoMultipart {
  arquivo?: ArquivoEnviadoMock;
  arquivos: ArquivoEnviadoMock[];
  campos: Record<string, string>;
}

export interface PedidoPiloto<E> {
  params: URLSearchParams;
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  corpo: any;
  /** Grupos capturados pelo padrão da rota. */
  ids: string[];
  ator: AtorMock;
  /** Dados deste módulo; alterar em memória já persiste. */
  estado: E;
  /** Dados de outro módulo (semeados se preciso). */
  estadoDe<X>(modulo: ModuloMock<X>): X;
  /** Unidades visíveis ao ator. */
  unidades(): Unidade[];
  /** `logoUrl` (data URL) do cliente ativo e da empresa dele. */
  logos(): { cliente: string | null; empresa: string | null };
  /** Chamado pelo mock de jobs quando um job termina. */
  jobTerminado(job: Job): void;
}

export interface RotaPiloto<E> {
  metodo: 'GET' | 'POST' | 'PUT' | 'PATCH' | 'DELETE';
  /** Sem o prefixo `/api/v1`, ancorado: `/^\/lotes\/([^/]+)$/`. */
  padrao: RegExp;
  perfil: Perfil;
  /** Padrão: 200, ou 204 se `acao` não devolver nada. */
  status?: number;
  acao(pedido: PedidoPiloto<E>): unknown;
}

export interface ModuloMock<E = unknown> {
  nome: string;
  semear(): E;
  rotas: RotaPiloto<E>[];
  /** Efeito de um job (ex.: importação passa a `Concluida`). Roda em `Concluido` e `Falhou`. */
  aoTerminarJob?: Partial<Record<TipoJob, (job: Job, pedido: PedidoPiloto<E>) => void>>;
}

/** Resposta binária (PDF, PNG, CSV, ZIP). */
export class ArquivoResposta {
  constructor(
    readonly conteudo: BlobPart,
    readonly tipo: string,
    /** Vira `Content-Disposition: attachment`. */
    readonly nome?: string,
  ) {}
}

export const agora = () => new Date().toISOString().replace(/\.\d+Z$/, 'Z');
export const novoId = () => crypto.randomUUID();
export const estadoInvalido = (titulo: string) => new MockErro(409, 'estado-invalido', titulo);

export interface OpcoesPagina<T> {
  /** Campos pesquisados por `busca`. */
  texto?: (item: T) => (string | number | null | undefined)[];
  /** Comparadores dos campos aceitos em `ordenar`. */
  ordenacao?: Record<string, (a: T, b: T) => number>;
  /** Ex.: `nome` ou `-criadoEm`. */
  padrao?: string;
}

/** Paginação, `busca` e `ordenar` do contrato. Os demais filtros ficam na rota. */
export function paginar<T>(itens: T[], params: URLSearchParams, opcoes: OpcoesPagina<T> = {}) {
  const pagina = Number(params.get('pagina') ?? 1);
  const tamanho = Number(params.get('tamanho') ?? 20);
  if (pagina < 1 || tamanho < 1 || tamanho > 100) {
    throw new MockErro(400, 'requisicao-invalida', 'Paginação inválida.');
  }
  const busca = semAcento(params.get('busca') ?? '');
  const filtrados = itens.filter(
    (i) =>
      !busca || (opcoes.texto?.(i) ?? []).some((c) => semAcento(String(c ?? '')).includes(busca)),
  );
  const ordenar = params.get('ordenar') ?? opcoes.padrao;
  if (ordenar) {
    const comparar = opcoes.ordenacao?.[ordenar.replace(/^-/, '')];
    if (!comparar) throw new MockErro(400, 'requisicao-invalida', 'Ordenação inválida.');
    filtrados.sort(ordenar.startsWith('-') ? (a, b) => comparar(b, a) : comparar);
  }
  return {
    itens: filtrados.slice((pagina - 1) * tamanho, pagina * tamanho),
    total: filtrados.length,
    pagina,
    tamanho,
  };
}

/** Comparador de texto ou número por campo, para `ordenacao`. */
export function por<T>(campo: keyof T): (a: T, b: T) => number {
  return (a, b) => {
    const x = a[campo];
    const y = b[campo];
    return typeof x === 'number' && typeof y === 'number'
      ? x - y
      : String(x ?? '').localeCompare(String(y ?? ''), 'pt-BR');
  };
}
