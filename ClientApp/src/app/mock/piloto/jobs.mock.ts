/* Contrato 1.6, 2.4 e 3.6. Cada `GET /jobs/{id}` avança um passo (um terço do total). */
import { Job, ReferenciaJob, TipoJob, jobTerminado } from '@shared/models/job.model';
import { MockErro, naoEncontrado } from '../mock-erro';
import {
  ModuloMock,
  PedidoPiloto,
  agora,
  estadoInvalido,
  novoId,
  paginar,
  por,
} from './apoio-mock';
import { DATA_PILOTO, IDS_PILOTO, TENANT_PILOTO } from './base';

export type JobMock = Job & {
  clienteId: string;
  /** Se preenchido, o job termina em `Falhou` com esta mensagem. */
  falharCom?: string;
};

export interface EstadoJobs {
  jobs: JobMock[];
}

export interface NovoJob {
  tipo: TipoJob;
  referencia?: ReferenciaJob | null;
  total: number;
  falharCom?: string;
}

/** Enfileira um job; a rota do módulo responde `{ jobId }` com status 202. */
export function criarJob<E>(pedido: PedidoPiloto<E>, novo: NovoJob): Job {
  const job: JobMock = {
    id: novoId(),
    clienteId: pedido.ator.clienteId,
    estado: 'NaFila',
    processados: 0,
    falhas: 0,
    erro: null,
    tentativas: 1,
    criadoEm: agora(),
    atualizadoEm: agora(),
    concluidoEm: null,
    referencia: null,
    ...novo,
  };
  pedido.estadoDe(jobsMock).jobs.push(job);
  return publicar(job);
}

const publicar = ({ clienteId: _c, falharCom: _f, ...job }: JobMock): Job => job;

function doTenant(p: PedidoPiloto<EstadoJobs>): JobMock {
  const job = p.estado.jobs.find((j) => j.id === p.ids[0] && j.clienteId === p.ator.clienteId);
  if (!job) throw naoEncontrado();
  return job;
}

function avancar(job: JobMock, p: PedidoPiloto<EstadoJobs>): void {
  if (jobTerminado(job)) return;
  const primeira = job.estado === 'NaFila';
  job.estado = 'Processando';
  job.atualizadoEm = agora();
  if (job.falharCom && !primeira) {
    job.estado = 'Falhou';
    job.erro = job.falharCom;
  } else {
    job.processados = Math.min(job.total, job.processados + Math.ceil(job.total / 3));
    if (job.processados >= job.total && !job.falharCom) job.estado = 'Concluido';
  }
  if (jobTerminado(job)) {
    job.concluidoEm = agora();
    p.jobTerminado(publicar(job));
  }
}

export const jobsMock: ModuloMock<EstadoJobs> = {
  nome: 'jobs',
  semear: () => {
    const base = {
      clienteId: TENANT_PILOTO,
      criadoEm: DATA_PILOTO,
      atualizadoEm: DATA_PILOTO,
      tentativas: 1,
    };
    return {
      jobs: [
        {
          ...base,
          id: IDS_PILOTO.jobConcluido,
          tipo: 'ProcessarLote',
          estado: 'Concluido',
          referencia: { tipo: 'Lote', id: IDS_PILOTO.lote1 },
          total: 28,
          processados: 28,
          falhas: 0,
          erro: null,
          concluidoEm: DATA_PILOTO,
        },
        {
          ...base,
          id: IDS_PILOTO.jobFalho,
          tipo: 'GerarCartoes',
          estado: 'Falhou',
          referencia: { tipo: 'Simulado', id: IDS_PILOTO.simulado7 },
          total: 56,
          processados: 28,
          falhas: 1,
          erro: 'Falha ao ler o master.',
          concluidoEm: DATA_PILOTO,
        },
      ],
    };
  },
  rotas: [
    {
      metodo: 'GET',
      padrao: /^\/jobs$/,
      perfil: 'Operador',
      acao: (p) => {
        const filtro = (nome: 'tipo' | 'estado') => p.params.get(nome);
        const referenciaId = p.params.get('referenciaId');
        const itens = p.estado.jobs
          .filter((j) => j.clienteId === p.ator.clienteId)
          .filter((j) => !filtro('tipo') || j.tipo === filtro('tipo'))
          .filter((j) => !filtro('estado') || j.estado === filtro('estado'))
          .filter((j) =>
            referenciaId ? j.referencia?.id === referenciaId : j.tipo !== 'LerCartao',
          )
          .map(publicar);
        return paginar(itens, p.params, {
          ordenacao: { criadoEm: por<Job>('criadoEm') },
          padrao: '-criadoEm',
        });
      },
    },
    {
      metodo: 'GET',
      padrao: /^\/jobs\/([^/]+)$/,
      perfil: 'Operador',
      acao: (p) => {
        const job = doTenant(p);
        avancar(job, p);
        return publicar(job);
      },
    },
    {
      metodo: 'POST',
      padrao: /^\/jobs\/([^/]+)\/reprocessar$/,
      perfil: 'Operador',
      status: 202,
      acao: (p) => {
        const job = doTenant(p);
        if (job.estado !== 'Falhou' && !(job.estado === 'Concluido' && job.falhas > 0)) {
          throw estadoInvalido('Não há nada a reprocessar.');
        }
        if (
          (job.tipo === 'ExtrairLayout' || job.tipo === 'RenderizarDesenho') &&
          p.ator.perfil === 'Operador'
        ) {
          throw new MockErro(403, 'acesso-negado', 'Você não tem permissão para esta ação.');
        }
        Object.assign(job, {
          estado: 'NaFila',
          processados: 0,
          falhas: 0,
          erro: null,
          concluidoEm: null,
          atualizadoEm: agora(),
        });
        delete job.falharCom;
        return { jobId: job.id, estado: job.estado };
      },
    },
  ],
};
