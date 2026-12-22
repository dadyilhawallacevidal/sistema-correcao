import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { DownloadService } from '@shared/services/download.service';
import { JobService } from '@shared/services/job.service';
import { GESTOR, LEITOR, MARINA, configurarComMock, entrar } from '../../../../testing/apoio';
import { IDS } from '../../../mock/mock-dados';
import { mockApi } from '../../../mock/mock.interceptor';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { ResultadosService } from './resultados.service';

describe('ResultadosService against the mock', () => {
  const simulado = IDS_PILOTO.simulado7;
  beforeEach(() => configurarComMock());

  const servico = () => TestBed.inject(ResultadosService);

  it('lists every participant and filters by class, situation, search and order', async () => {
    await entrar(GESTOR);
    const listar = async (filtro = {}) =>
      (await firstValueFrom(servico().listar(simulado, filtro))).itens;

    expect((await listar()).map((a) => [a.nome, a.situacao, a.nota])).toEqual([
      ['Ana Beatriz Exemplo', 'Corrigido', 6.82],
      ['Bruno Exemplo', 'Corrigido', 8.18],
      ['Carla Exemplo', 'NaoCorrigido', null],
    ]);
    // Sem nota fica por último nos dois sentidos.
    const nomes = async (ordenar: string) =>
      (await listar({ ordenar })).map((a) => a.nome.split(' ')[0]);
    expect(await nomes('-nota')).toEqual(['Bruno', 'Ana', 'Carla']);
    expect(await nomes('nota')).toEqual(['Ana', 'Bruno', 'Carla']);
    expect((await listar({ turmaId: IDS_PILOTO.turmaB })).length).toBe(2);
    expect((await listar({ situacao: 'NaoCorrigido' }))[0].motivo).toBe('ausente');
    expect((await listar({ busca: '4502' }))[0].nome).toBe('Bruno Exemplo');
  });

  it('gives the detail of a student and 404 for a non participant', async () => {
    await entrar(GESTOR);
    const ana = await firstValueFrom(servico().obter(simulado, IDS_PILOTO.alunoAna));
    expect(ana).toMatchObject({ nota: 6.82, acertos: 30, erros: 12, brancos: 2, anuladas: 0 });
    expect(ana).toMatchObject({ turmaNome: '5º ano B', unidadeNome: 'E.M. Monte Alegre' });
    expect(ana.questoes).toHaveLength(44);
    expect(ana.disciplinas).toHaveLength(2);
    await expect(firstValueFrom(servico().obter(simulado, 'outro'))).rejects.toMatchObject({
      status: 404,
    });
  });

  it('summarizes the simulation, its classes and units', async () => {
    await entrar(GESTOR);
    const resumo = await firstValueFrom(servico().resumo(simulado));
    expect(resumo).toMatchObject({
      participantes: 3,
      corrigidos: 2,
      naoCorrigidos: 1,
      media: 7.5,
      menor: 6.82,
      maior: 8.18,
      distribuicao: [0, 0, 0, 1, 1],
      recalculando: false,
    });
    expect(resumo.questoes).toHaveLength(44);
    expect(resumo.notaMaxima).toBe(10);
    expect(resumo.questoes[2]).toEqual({
      numero: 3,
      disciplina: 'Língua Portuguesa',
      gabarito: 'C',
      acertos: 2,
      erros: 0,
      brancos: 0,
      rasuras: 0,
      percentualAcerto: 100,
      anulada: false,
    });
    expect(resumo.questoes[4]).toMatchObject({ acertos: 1, erros: 1, percentualAcerto: 50 });

    const turmas = await firstValueFrom(servico().turmas(simulado, { ordenar: '-media' }));
    expect(turmas.itens.map((t) => [t.nome, t.participantes, t.media])).toEqual([
      ['5º ano B', 2, 7.5],
      ['5º ano A', 1, null],
    ]);
    const crescente = await firstValueFrom(servico().turmas(simulado, { ordenar: 'media' }));
    expect(crescente.itens.map((t) => t.nome)).toEqual(['5º ano B', '5º ano A']);
    const unidades = await firstValueFrom(servico().unidades(simulado));
    expect(unidades.itens).toMatchObject([{ nome: 'E.M. Monte Alegre', participantes: 3 }]);
  });

  it('restricts a unit reader and hides other clients', async () => {
    await entrar(LEITOR);
    expect((await firstValueFrom(servico().resumo(simulado))).participantes).toBe(3);
    await expect(firstValueFrom(servico().recalcular(simulado))).rejects.toMatchObject({
      status: 403,
    });
    await entrar(MARINA, IDS.seducpa);
    await expect(firstValueFrom(servico().resumo(simulado))).rejects.toMatchObject({
      status: 404,
    });
  });

  it('recalculates through a job, reusing the queued one', async () => {
    await entrar(GESTOR);
    const antes = (await firstValueFrom(servico().obter(simulado, IDS_PILOTO.alunoAna)))
      .calculadoEm;
    const { jobId } = await firstValueFrom(servico().recalcular(simulado));
    expect((await firstValueFrom(servico().recalcular(simulado))).jobId).toBe(jobId);
    expect((await firstValueFrom(servico().resumo(simulado))).recalculando).toBe(true);

    const jobs = TestBed.inject(JobService);
    let estado = '';
    for (let i = 0; i < 4 && estado !== 'Concluido'; i++) {
      estado = (await firstValueFrom(jobs.obter(jobId))).estado;
    }
    expect(estado).toBe('Concluido');
    expect((await firstValueFrom(servico().resumo(simulado))).recalculando).toBe(false);
    const depois = (await firstValueFrom(servico().obter(simulado, IDS_PILOTO.alunoAna)))
      .calculadoEm;
    expect(depois).not.toBe(antes);
  });

  it('downloads the CSV of a class, authenticated, with the file name of the server', async () => {
    await entrar(LEITOR);
    const salvar = vi.spyOn(TestBed.inject(DownloadService), 'salvar').mockImplementation(() => {});
    const responder = vi.spyOn(mockApi, 'responder');
    const nome = await firstValueFrom(servico().exportar(simulado, { turmaId: IDS_PILOTO.turmaB }));
    expect(nome).toBe('resultados-s7-t12.csv');
    expect(responder.mock.calls[0][4]).toContain('mock.');
    const linhas = (await salvar.mock.calls[0][0].text()).trim().split('\r\n');
    expect(linhas).toHaveLength(3);
    expect(linhas[0]).toContain('matricula;nome;unidade;turma;situacao;motivo;nota');
    expect(linhas[1]).toContain(
      '2019004471;Ana Beatriz Exemplo;E.M. Monte Alegre;5º ano B;Corrigido;;6,82;30;12;2;0;0;A;B',
    );
  });

  it('downloads the XLSX of the same selection', async () => {
    await entrar(LEITOR);
    const salvar = vi.spyOn(TestBed.inject(DownloadService), 'salvar').mockImplementation(() => {});
    const nome = await firstValueFrom(
      servico().exportar(simulado, { turmaId: IDS_PILOTO.turmaB }, 'xlsx'),
    );
    expect(nome).toBe('resultados-s7-t12.xlsx');
    expect(salvar.mock.calls[0][0].type).toContain('spreadsheetml');
  });
});
