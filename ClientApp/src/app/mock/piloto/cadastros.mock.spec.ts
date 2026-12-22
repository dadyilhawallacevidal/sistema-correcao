import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { Aluno, Importacao, Turma } from '@features/cadastros/models/cadastros.model';
import { GESTOR, LEITOR, configurarComMock, entrar } from '../../../testing/apoio';
import { IDS, id } from '../mock-dados';
import { IDS_PILOTO } from './base';

describe('cadastros mock', () => {
  beforeEach(async () => {
    configurarComMock();
    await entrar(GESTOR);
  });

  const http = () => TestBed.inject(HttpClient);
  const get = <T>(c: string) => firstValueFrom(http().get<T>(`/api/v1${c}`));
  const post = <T>(c: string, corpo: unknown) =>
    firstValueFrom(http().post<T>(`/api/v1${c}`, corpo));
  const put = <T>(c: string, corpo: unknown) => firstValueFrom(http().put<T>(`/api/v1${c}`, corpo));
  const apagar = (c: string) => firstValueFrom(http().delete(`/api/v1${c}`));

  const turma = {
    unidadeId: IDS.monteAlegre,
    anoLetivo: 2027,
    serie: '5º ano',
    nome: 'C',
    turno: 'Matutino',
  };

  it('creates, updates and deactivates classes under the contract rules', async () => {
    const nova = await post<Turma>('/turmas', turma);
    expect(nova).toMatchObject({ codigo: 13, quantidadeAlunos: 0, ativo: true });
    expect(nova).not.toHaveProperty('clienteId');
    await expect(post('/turmas', turma)).rejects.toMatchObject({ status: 409 });
    await expect(put(`/turmas/${nova.id}`, { ...turma, unidadeId: id(101) })).rejects.toMatchObject(
      {
        status: 400,
        error: { errors: { unidadeId: expect.anything() } },
      },
    );
    await apagar(`/turmas/${nova.id}`);
    expect((await get<Turma>(`/turmas/${nova.id}`)).ativo).toBe(false);
    await expect(apagar(`/turmas/${IDS_PILOTO.turmaB}`)).rejects.toMatchObject({
      status: 409,
      error: { codigo: 'turma-com-alunos' },
    });
    const atual = await get<Turma>(`/turmas/${IDS_PILOTO.turmaB}`);
    await expect(
      put(`/turmas/${IDS_PILOTO.turmaB}`, { ...atual, ativo: false }),
    ).rejects.toMatchObject({ status: 409, error: { codigo: 'turma-com-alunos' } });
  });

  it('creates, moves and deactivates students keeping the class counters', async () => {
    const aluno = {
      matricula: '2027/1',
      nome: 'Novo Exemplo',
      turmaId: IDS_PILOTO.turmaA,
      dataNascimento: '2016-05-10',
    };
    const novo = await post<Aluno>('/alunos', aluno);
    await expect(post('/alunos', aluno)).rejects.toMatchObject({ status: 409 });
    await expect(post('/alunos', { ...aluno, matricula: 'a;b' })).rejects.toMatchObject({
      status: 400,
    });
    await put(`/alunos/${novo.id}`, { ...aluno, turmaId: IDS_PILOTO.turmaB });
    expect((await get<Turma>(`/turmas/${IDS_PILOTO.turmaB}`)).quantidadeAlunos).toBe(3);
    await apagar(`/alunos/${novo.id}`);
    expect((await get<Aluno>(`/alunos/${novo.id}`)).ativo).toBe(false);
    expect((await get<Turma>(`/turmas/${IDS_PILOTO.turmaB}`)).quantidadeAlunos).toBe(2);
    expect((await get<{ total: number }>(`/alunos?unidadeId=${id(101)}`)).total).toBe(0);
  });

  it('refuses writes to a reader', async () => {
    await entrar(LEITOR);
    await expect(post('/turmas', turma)).rejects.toMatchObject({ status: 403 });
    await expect(apagar(`/alunos/${IDS_PILOTO.alunoAna}`)).rejects.toMatchObject({ status: 403 });
  });

  it('imports the ready lines, honouring the ignored warnings and the state machine', async () => {
    const corpo = new FormData();
    corpo.append('arquivo', new File(['x'], 'alunos.xlsx'));
    corpo.append('anoLetivo', '2027');
    const enviada = await post<{ id: string }>('/importacoes-alunos', corpo);
    const url = `/importacoes-alunos/${enviada.id}`;
    await expect(
      firstValueFrom(http().get(`/api/v1${url}/relatorio.csv`, { responseType: 'blob' })),
    ).rejects.toMatchObject({ status: 409 });
    await expect(post(`${url}/confirmar`, { ignorarAvisos: false })).rejects.toMatchObject({
      status: 409,
    });
    await expect(put(`${url}/mapeamento`, { mapeamento: {} })).rejects.toMatchObject({
      error: { errors: { 'mapeamento.Matricula': expect.anything() } },
    });

    const mapeamento = {
      Matricula: 'MATRICULA',
      Nome: 'NOME',
      Unidade: 'INEP',
      Turma: 'TURMA',
      Serie: 'ANO',
      Turno: 'TURNO',
    };
    const terminar = (jobId: string) => get(`/jobs/${jobId}`);
    const validacao = await put<{ jobId: string }>(`${url}/mapeamento`, {
      mapeamento,
      atualizarExistentes: false,
    });
    for (let i = 0; i < 3; i++) await terminar(validacao.jobId);
    // Sem atualizar existentes, a matrícula já cadastrada vira erro.
    expect(await get<Importacao>(url)).toMatchObject({ prontas: 4, avisos: 0, erros: 6 });

    const importar = await post<{ jobId: string }>(`${url}/confirmar`, { ignorarAvisos: true });
    await expect(apagar(url)).rejects.toMatchObject({ status: 409 });
    for (let i = 0; i < 3; i++) await terminar(importar.jobId);
    expect(await get<Importacao>(url)).toMatchObject({ estado: 'Concluida', importadas: 4 });
    expect((await get<{ total: number }>('/alunos')).total).toBe(7);
  });
});
