import { HttpContext } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { filter, firstValueFrom } from 'rxjs';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { DownloadService } from '@shared/services/download.service';
import { JobService } from '@shared/services/job.service';
import { GESTOR, configurarComMock, entrar } from '../../../../testing/apoio';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { AlunosService, ImportacoesAlunosService, TurmasService } from './cadastros.services';

describe('cadastros services', () => {
  beforeEach(async () => {
    configurarComMock();
    await entrar(GESTOR);
  });

  it('list classes and students with the filters of the contract', async () => {
    const turmas = await firstValueFrom(TestBed.inject(TurmasService).listar({ anoLetivo: 2027 }));
    expect(turmas.itens.map((t) => t.nome)).toEqual(['A', 'B']);

    const alunos = await firstValueFrom(
      TestBed.inject(AlunosService).listar({ turmaId: IDS_PILOTO.turmaB }),
    );
    expect(alunos.total).toBe(2);
    const ana = await firstValueFrom(TestBed.inject(AlunosService).obter(IDS_PILOTO.alunoAna));
    expect(ana).toMatchObject({ turmaNome: '5º ano B', unidadeNome: 'E.M. Monte Alegre' });
  });

  it('send the spreadsheet as multipart, map it, follow the job and fetch the report', async () => {
    const service = TestBed.inject(ImportacoesAlunosService);
    const arquivo = new File(['x'], 'alunos.xlsx');
    const { resposta } = await firstValueFrom(
      service.enviar(arquivo, 2027).pipe(filter((e) => !!e.resposta)),
    );
    expect(resposta!.estado).toBe('Enviada');
    expect(resposta!.colunas.map((c) => c.nome)).toContain('MATRICULA');

    vi.useFakeTimers();
    const { jobId } = await firstValueFrom(
      service.mapear(resposta!.id, {
        mapeamento: resposta!.mapeamentoSugerido,
        atualizarExistentes: true,
      }),
    );
    const estados: string[] = [];
    TestBed.inject(JobService)
      .acompanhar(jobId)
      .subscribe((j) => estados.push(j.estado));
    vi.advanceTimersByTime(10_000);
    vi.useRealTimers();
    expect(estados).toEqual(['Processando', 'Processando', 'Concluido']);

    const importacao = await firstValueFrom(service.obter(resposta!.id));
    expect(importacao).toMatchObject({ estado: 'Validada', prontas: 2, avisos: 3, erros: 5 });
    expect(importacao.nomeArquivo).toBe('alunos.xlsx');
    expect(importacao.mapeamento).toEqual(resposta!.mapeamentoSugerido);
    expect(importacao.colunas).toEqual(resposta!.colunas);
    const erros = await firstValueFrom(service.linhas(resposta!.id, { resultado: 'Erro' }));
    expect(erros.total).toBe(5);

    const salvar = vi.spyOn(TestBed.inject(DownloadService), 'salvar').mockImplementation(() => {});
    expect(await firstValueFrom(service.baixarRelatorio(resposta!.id))).toBe(
      'importacao-relatorio.csv',
    );
    const csv = await (salvar.mock.calls[0][0] as Blob).text();
    expect(csv).toContain('linha;matricula;nome;resultado;acao;mensagens');
    await expect(
      firstValueFrom(
        service.enviar(new File(['x'], 'a.csv'), 2027, new HttpContext().set(SEM_TOAST, true)),
      ),
    ).rejects.toMatchObject({ status: 415 });
  });
});
