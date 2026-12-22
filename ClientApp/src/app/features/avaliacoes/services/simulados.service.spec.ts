import { TestBed } from '@angular/core/testing';
import { Observable, firstValueFrom } from 'rxjs';
import { DownloadService } from '@shared/services/download.service';
import { JobService } from '@shared/services/job.service';
import { GESTOR, LEITOR, MARINA, configurarComMock, entrar } from '../../../../testing/apoio';
import { avaliacoesMock } from '../../../mock/piloto/avaliacoes.mock';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { IDS } from '../../../mock/mock-dados';
import { ProvaForm } from '../forms/prova.form';
import { SimuladosService } from './simulados.service';

describe('SimuladosService (mock)', () => {
  let service: SimuladosService;
  const obter = <T>(o: Observable<T>) => firstValueFrom(o);
  const id = IDS_PILOTO.simulado7;

  beforeEach(() => {
    configurarComMock();
    service = TestBed.inject(SimuladosService);
  });

  const concluir = async (jobId: string) => {
    const jobs = TestBed.inject(JobService);
    for (let i = 0; i < 6; i++) {
      if ((await obter(jobs.obter(jobId))).estado === 'Concluido') return;
    }
    throw new Error('job não terminou');
  };

  const dados = {
    nome: 'Simulado novo',
    anoLetivo: 2027,
    periodoInicio: '2027-04-01',
    periodoFim: '2027-04-02',
    turmaIds: [IDS_PILOTO.turmaB],
  };

  const prova = (preencher = true) => {
    const form = new ProvaForm();
    form.escolherTemplate({ id: IDS_PILOTO.template44, qtdQuestoes: 44, qtdAlternativas: 4 });
    form.preencherDisciplina(1, 44, 'LP');
    if (preencher) {
      form.aplicarImportacao(
        Array.from({ length: 44 }, (_, i) => ({ numero: i + 1, gabarito: 'A' as const })),
      );
    }
    return form.payload;
  };

  it('creates a draft, saves the exam, applies and closes with pending items', async () => {
    await entrar(GESTOR);
    const criado = await obter(service.criar(dados));
    expect(criado).toMatchObject({ situacao: 'Rascunho', codigo: 8, temProva: false });
    await expect(obter(service.prova(criado.id))).rejects.toMatchObject({ status: 404 });

    await obter(service.salvarProva(criado.id, prova(false)));
    await expect(
      obter(service.transicionar(criado.id, { para: 'EmAplicacao' })),
    ).rejects.toMatchObject({ status: 409 });
    await obter(service.salvarProva(criado.id, prova()));
    expect(await obter(service.detalhe(criado.id))).toMatchObject({
      temProva: true,
      gabaritoCompleto: true,
      turmas: [{ alunos: 2 }],
    });

    await obter(service.transicionar(criado.id, { para: 'EmAplicacao' }));
    await expect(obter(service.desativar(criado.id))).rejects.toMatchObject({ status: 409 });
    await expect(obter(service.salvarProva(criado.id, prova()))).rejects.toMatchObject({
      status: 409,
    });

    const rota = {
      metodo: 'POST' as const,
      padrao: /^\/teste-pendencia$/,
      perfil: 'Leitor' as const,
      acao: (p: Parameters<(typeof avaliacoesMock.rotas)[number]['acao']>[0]) => {
        const s = p.estado.simulados.find((x) => x.id === criado.id)!;
        s.pendencias = { revisao: 2, alertas: 1, erros: 0 };
      },
    };
    avaliacoesMock.rotas.push(rota);
    try {
      await obter(service['http'].post('/api/v1/teste-pendencia', null));
    } finally {
      avaliacoesMock.rotas.splice(avaliacoesMock.rotas.indexOf(rota), 1);
    }
    await expect(
      obter(service.transicionar(criado.id, { para: 'Encerrado' })),
    ).rejects.toMatchObject({ error: { codigo: 'pendencias' } });
    expect(
      await obter(
        service.transicionar(criado.id, { para: 'Encerrado', confirmarPendencias: true }),
      ),
    ).toMatchObject({ situacao: 'Encerrado' });
  });

  it('rejects an invalid exam with errors by row', async () => {
    await entrar(GESTOR);
    const criado = await obter(service.criar(dados));
    const payload = prova();
    payload.questoes[4].gabarito = 'E';
    payload.questoes[5].peso = 1;
    await expect(obter(service.salvarProva(criado.id, payload))).rejects.toMatchObject({
      status: 400,
      error: {
        errors: {
          'questoes[4].gabarito': ['"E" é inválida: a prova tem 4 respostas.'],
          'questoes[0].peso': ['Todas as questões precisam de peso, ou nenhuma.'],
        },
      },
    });
  });

  it('edits a question during the application, recalculating when cards were read', async () => {
    await entrar(GESTOR);
    await expect(obter(service.editarQuestao(id, 1, { gabarito: 'B' }))).rejects.toMatchObject({
      status: 400,
    });
    const semCartoes = await obter(
      service.editarQuestao(id, 1, { gabarito: 'B', motivo: 'Digitação.' }),
    );
    expect(semCartoes).toMatchObject({ questao: { gabarito: 'B' }, jobId: null });

    const rota = {
      metodo: 'POST' as const,
      padrao: /^\/teste-cartoes$/,
      perfil: 'Leitor' as const,
      acao: (p: Parameters<(typeof avaliacoesMock.rotas)[number]['acao']>[0]) => {
        p.estado.simulados[0].cartoesLidos = 2;
      },
    };
    avaliacoesMock.rotas.push(rota);
    try {
      await obter(service['http'].post('/api/v1/teste-cartoes', null));
    } finally {
      avaliacoesMock.rotas.splice(avaliacoesMock.rotas.indexOf(rota), 1);
    }
    const comCartoes = await obter(
      service.editarQuestao(id, 2, { anulada: true, motivo: 'Duas corretas.' }),
    );
    expect(comCartoes.jobId).toBeTruthy();
    const semMudanca = await obter(
      service.editarQuestao(id, 2, { anulada: true, motivo: 'De novo.' }),
    );
    expect(semMudanca.jobId).toBeNull();
    const historico = await obter(service.historico(id));
    expect(historico.itens.map((h) => [h.numero, h.campo, h.valorNovo])).toEqual([
      [2, 'Anulada', 'Sim'],
      [1, 'Gabarito', 'B'],
    ]);
  });

  it('generates documents by job and downloads a PDF and a ZIP', async () => {
    await entrar(MARINA, IDS.manaus);
    await expect(
      obter(TestBed.inject(DownloadService).obter(service.urlZip(id))),
    ).rejects.toMatchObject({ status: 404 });
    const { jobId } = await obter(service.gerarDocumentos(id, { tipo: 'Cartoes', turmaIds: [] }));
    expect(await obter(service.documentos(id))).toEqual([]);
    await concluir(jobId);
    const [documento] = await obter(service.documentos(id));
    expect(documento).toMatchObject({ tipo: 'Cartoes', paginas: 2, desatualizado: false });

    const downloads = TestBed.inject(DownloadService);
    const pdf = await obter(downloads.obter(service.urlDocumento(documento.id)));
    expect(pdf.type).toBe('application/pdf');
    expect(await pdf.text()).toMatch(/^%PDF-1\.4[\s\S]*startxref\n\d+\n%%EOF\n$/);
    const zip = await obter(downloads.obter(service.urlZip(id), { tipo: 'Cartoes' }));
    expect([zip.type, zip.size]).toEqual(['application/zip', 22]);
  });

  it('denies writing to a reader and hides the answer key', async () => {
    await entrar(LEITOR);
    expect((await obter(service.listar())).total).toBe(1);
    await expect(obter(service.prova(id))).rejects.toMatchObject({ status: 403 });
    await expect(obter(service.criar(dados))).rejects.toMatchObject({ status: 403 });
  });

  it('keeps an excluded exam readable and refuses writing to it', async () => {
    await entrar(GESTOR);
    const criado = await obter(service.criar(dados));
    await obter(service.salvarProva(criado.id, prova()));
    await obter(service.editarQuestao(criado.id, 1, { gabarito: 'B' }));
    expect((await obter(service.historico(criado.id))).total).toBe(0);

    await obter(service.desativar(criado.id));
    await obter(service.desativar(criado.id));
    expect(await obter(service.detalhe(criado.id))).toMatchObject({
      ativo: false,
      cartoesLidos: 0,
      pendenciasRevisao: 0,
      criadoEm: expect.any(String),
      atualizadoEm: expect.any(String),
    });
    const excluido = { status: 409, error: { title: 'O simulado foi excluído.' } };
    await expect(obter(service.atualizar(criado.id, dados))).rejects.toMatchObject(excluido);
    await expect(obter(service.salvarProva(criado.id, prova()))).rejects.toMatchObject(excluido);
    await expect(
      obter(service.gerarDocumentos(criado.id, { tipo: 'Cartoes', turmaIds: [] })),
    ).rejects.toMatchObject(excluido);
  });
});
