import { TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { IDS } from '../../mock/mock-dados';
import { ArquivoResposta } from '../../mock/piloto/apoio-mock';
import { jobsMock } from '../../mock/piloto/jobs.mock';
import { MARINA, configurarComMock, entrar } from '../../../testing/apoio';
import { DownloadService, nomeDoArquivo } from './download.service';
import { ToastService } from './toast.service';

describe('nomeDoArquivo', () => {
  it('reads Content-Disposition, preferring UTF-8 and dropping paths', () => {
    expect(nomeDoArquivo('attachment; filename="cartoes-s7-t12.pdf"')).toBe('cartoes-s7-t12.pdf');
    expect(nomeDoArquivo('attachment; filename=a.zip; size=1')).toBe('a.zip');
    expect(nomeDoArquivo(`attachment; filename="x.csv"; filename*=UTF-8''relat%C3%B3rio.csv`)).toBe(
      'relatório.csv',
    );
    expect(nomeDoArquivo('attachment; filename="../../etc/passwd"')).toBe('.._.._etc_passwd');
    expect(nomeDoArquivo('inline')).toBeNull();
    expect(nomeDoArquivo(null)).toBeNull();
  });
});

describe('DownloadService against the mock', () => {
  const rota = {
    metodo: 'GET' as const,
    padrao: /^\/teste\.csv$/,
    perfil: 'Leitor' as const,
    acao: () => new ArquivoResposta('a;b', 'text/csv', 'relatorio.csv'),
  };
  const originais = { criar: URL.createObjectURL, revogar: URL.revokeObjectURL };
  let salvos: Blob[];

  beforeEach(async () => {
    jobsMock.rotas.push(rota);
    salvos = [];
    URL.createObjectURL = (b) => (salvos.push(b as Blob), 'blob:teste');
    URL.revokeObjectURL = () => undefined;
    configurarComMock();
    await entrar(MARINA, IDS.manaus);
  });
  afterEach(() => {
    jobsMock.rotas.splice(jobsMock.rotas.indexOf(rota), 1);
    URL.createObjectURL = originais.criar;
    URL.revokeObjectURL = originais.revogar;
    vi.restoreAllMocks();
  });

  it('saves the blob with the server file name', async () => {
    const clicados: string[] = [];
    vi.spyOn(HTMLAnchorElement.prototype, 'click').mockImplementation(function (
      this: HTMLAnchorElement,
    ) {
      clicados.push(this.download);
    });
    const nome = await firstValueFrom(TestBed.inject(DownloadService).baixar('/api/v1/teste.csv'));

    expect(nome).toBe('relatorio.csv');
    expect(clicados).toEqual(['relatorio.csv']);
    expect(await salvos[0].text()).toBe('a;b');
  });

  it('turns the blob ProblemDetails of a failed download into a readable error', async () => {
    const erro = await firstValueFrom(
      TestBed.inject(DownloadService).obter('/api/v1/jobs/inexistente'),
    ).catch((e) => e);

    expect(erro.status).toBe(404);
    expect(erro.error.codigo).toBe('nao-encontrado');
    expect(
      TestBed.inject(ToastService)
        .toasts()
        .map((t) => t.mensagem),
    ).toContain('Recurso não encontrado.');
  });
});
