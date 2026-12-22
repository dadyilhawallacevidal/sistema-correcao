import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Job } from '@shared/models/job.model';
import { LEITOR, MARINA, PLATAFORMA, configurarComMock, entrar } from '../../../testing/apoio';
import { IDS } from '../mock-dados';
import { CorpoMultipart } from './apoio-mock';
import { IDS_PILOTO } from './base';
import { MODULOS_PILOTO } from '.';
import { criarJob, jobsMock } from './jobs.mock';

describe('pilot mocks', () => {
  beforeEach(() => configurarComMock());

  const get = <T = { total: number }>(caminho: string) =>
    firstValueFrom(TestBed.inject(HttpClient).get<T>(`/api/v1${caminho}`));

  it('serves the shared fixtures of the active client only', async () => {
    await entrar(MARINA, IDS.manaus);
    const fixos: [string, string][] = [
      ['/turmas', IDS_PILOTO.turmaB],
      ['/alunos', IDS_PILOTO.alunoAna],
      ['/templates', IDS_PILOTO.template44],
      ['/simulados', IDS_PILOTO.simulado7],
      ['/jobs', IDS_PILOTO.jobFalho],
    ];
    const ids = async (caminho: string) =>
      (await get<{ itens: { id: string }[] }>(`${caminho}?tamanho=100`)).itens.map((i) => i.id);
    for (const [caminho, id] of fixos) expect(await ids(caminho), caminho).toContain(id);
    await entrar(MARINA, IDS.seducpa);
    for (const [caminho, id] of fixos) expect(await ids(caminho), caminho).not.toContain(id);
  });

  it('enforces the profile, the active client and the parameters', async () => {
    await entrar(LEITOR);
    await expect(get('/templates')).rejects.toMatchObject({ status: 403 });
    expect((await get('/turmas?busca=A&ordenar=-nome')).total).toBeGreaterThan(0);
    await expect(get('/turmas?ordenar=senha')).rejects.toMatchObject({ status: 400 });
    await entrar(PLATAFORMA);
    await expect(get('/turmas')).rejects.toMatchObject({
      error: { codigo: 'cliente-ativo-obrigatorio' },
    });
  });

  it('runs a job to the end and notifies the module that owns it', async () => {
    await entrar(MARINA, IDS.manaus);
    const terminados: string[] = [];
    const modulo = MODULOS_PILOTO.find((m) => m.nome === 'leitura')!;
    const original = modulo.aoTerminarJob;
    modulo.aoTerminarJob = { ProcessarLote: (j) => terminados.push(j.estado) };
    const rota = {
      metodo: 'POST' as const,
      padrao: /^\/teste$/,
      perfil: 'Operador' as const,
      status: 202,
      acao: (p: Parameters<(typeof jobsMock.rotas)[number]['acao']>[0]) => {
        const corpo = p.corpo as CorpoMultipart;
        const job = criarJob(p, { tipo: 'ProcessarLote', total: 4 });
        return { jobId: job.id, nomes: corpo.arquivos.map((a) => a.nome), campos: corpo.campos };
      },
    };
    jobsMock.rotas.push(rota);
    try {
      const corpo = new FormData();
      corpo.append('arquivos', new File(['a'], 'a.pdf'));
      corpo.append('arquivos', new File(['b'], 'b.pdf'));
      corpo.append('descricao', 'lote');
      const { jobId, nomes, campos } = await firstValueFrom(
        TestBed.inject(HttpClient).post<{ jobId: string; nomes: string[]; campos: object }>(
          '/api/v1/teste',
          corpo,
        ),
      );
      expect(nomes).toEqual(['a.pdf', 'b.pdf']);
      expect(campos).toEqual({ descricao: 'lote' });

      expect(await get<Job>(`/jobs/${jobId}`)).toMatchObject({
        estado: 'Processando',
        processados: 2,
      });
      expect(await get<Job>(`/jobs/${jobId}`)).toMatchObject({
        estado: 'Concluido',
        processados: 4,
      });
      await get(`/jobs/${jobId}`);
      expect(terminados).toEqual(['Concluido']);
      await expect(
        firstValueFrom(
          TestBed.inject(HttpClient).post(
            `/api/v1/jobs/${IDS_PILOTO.jobConcluido}/reprocessar`,
            null,
          ),
        ),
      ).rejects.toMatchObject({ status: 409 });
    } finally {
      jobsMock.rotas.splice(jobsMock.rotas.indexOf(rota), 1);
      modulo.aoTerminarJob = original;
    }
  });
});
