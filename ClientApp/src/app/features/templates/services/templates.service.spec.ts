import { TestBed } from '@angular/core/testing';
import { firstValueFrom, lastValueFrom } from 'rxjs';
import { Job } from '@shared/models/job.model';
import { JobService } from '@shared/services/job.service';
import { GESTOR, LEITOR, MARINA, configurarComMock, entrar } from '../../../../testing/apoio';
import { IDS } from '../../../mock/mock-dados';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { TemplatesService } from './templates.service';

/** Só a assinatura e o IHDR: é o que o mock lê do PNG. */
function pngFalso(largura: number, altura: number): File {
  const bytes = new Uint8Array(24);
  bytes.set([137, 80, 78, 71, 13, 10, 26, 10, 0, 0, 0, 13, 73, 72, 68, 82]);
  new DataView(bytes.buffer).setUint32(16, largura);
  new DataView(bytes.buffer).setUint32(20, altura);
  return new File([bytes], 'master.png', { type: 'image/png' });
}

describe('TemplatesService against the mock API', () => {
  let service: TemplatesService;

  beforeEach(async () => {
    configurarComMock();
    await entrar(GESTOR);
    service = TestBed.inject(TemplatesService);
  });

  const novo = {
    tipo: 'Prova' as const,
    codigoQr: 60,
    nome: 'Objetiva 20',
    qtdQuestoes: 20,
    qtdAlternativas: 4,
    versaoTxt: '1.2' as const,
  };

  async function terminar(jobId: string): Promise<Job> {
    const jobs = TestBed.inject(JobService);
    let job = await firstValueFrom(jobs.obter(jobId));
    for (let i = 0; i < 5 && job.estado === 'Processando'; i++) {
      job = await firstValueFrom(jobs.obter(jobId));
    }
    return job;
  }

  async function comMaster(): Promise<string> {
    const { id } = await firstValueFrom(service.criar(novo));
    await lastValueFrom(service.enviarMaster(id, pngFalso(2480, 3508)));
    return id;
  }

  it('creates, rejects a repeated QR code and validates the master', async () => {
    const criado = await firstValueFrom(service.criar(novo));
    expect(criado.situacao).toBe('Rascunho');
    await expect(firstValueFrom(service.criar(novo))).rejects.toMatchObject({ status: 409 });
    await expect(
      lastValueFrom(service.enviarMaster(criado.id, pngFalso(800, 1000))),
    ).rejects.toMatchObject({ status: 400 });
    await expect(firstValueFrom(service.master(criado.id))).rejects.toMatchObject({ status: 404 });
    const fim = await lastValueFrom(service.enviarMaster(criado.id, pngFalso(1240, 1754)));
    expect(fim.resposta).toEqual({ temMaster: true, largura: 2480, altura: 3508 });
    await expect(
      firstValueFrom(service.atualizar(IDS_PILOTO.template44, { ...novo, codigoQr: 34 })),
    ).rejects.toMatchObject({ status: 409 });
  });

  it('extracts, previews, publishes, activates and archives a layout', async () => {
    const id = await comMaster();
    await expect(firstValueFrom(service.ativar(id))).rejects.toMatchObject({ status: 409 });
    const aceito = await firstValueFrom(service.extrair(id, { motivo: 'Primeira extração' }));
    expect(aceito.versao).toBe(1);
    await expect(firstValueFrom(service.extrair(id, { motivo: 'Outra' }))).rejects.toMatchObject({
      status: 409,
    });
    await expect(firstValueFrom(service.previa(id, 1))).rejects.toMatchObject({ status: 409 });
    expect((await terminar(aceito.jobId)).estado).toBe('Concluido');

    const layout = await firstValueFrom(service.layout(id, 1));
    expect(layout).toMatchObject({
      situacao: 'Rascunho',
      origem: 'Extracao',
      motivo: 'Primeira extração',
      consistente: true,
      divergencias: [],
    });
    const [versao] = await firstValueFrom(service.layouts(id));
    expect(versao.criadoEm).toBeTruthy();
    const previa = await firstValueFrom(service.previa(id, 1));
    expect(previa.type).toBe('image/png');
    const inicio = new DataView(await previa.slice(0, 24).arrayBuffer());
    expect(inicio.getUint32(16)).toBe(1240);

    await firstValueFrom(service.publicarLayout(id, 1));
    await firstValueFrom(service.ativar(id));
    await expect(firstValueFrom(service.arquivarLayout(id, 1))).rejects.toMatchObject({
      status: 409,
    });
    expect((await firstValueFrom(service.arquivar(id))).situacao).toBe('Arquivado');
    expect((await firstValueFrom(service.detalhar(id))).layoutPublicado?.versao).toBe(1);
  });

  it('marks a failed or inconsistent extraction', async () => {
    const id = await comMaster();
    const falha = await firstValueFrom(
      service.extrair(id, { motivo: 'Teste', parametros: { minimoAlternativas: 9 } }),
    );
    expect((await terminar(falha.jobId)).estado).toBe('Falhou');
    const divergente = await firstValueFrom(
      service.extrair(id, { motivo: 'Teste 2', parametros: { minimoLinhasPorColuna: 40 } }),
    );
    await terminar(divergente.jobId);
    const versoes = await firstValueFrom(service.layouts(id));
    expect(versoes.map((v) => [v.versao, v.situacao, v.consistente])).toEqual([
      [2, 'Rascunho', false],
      [1, 'Falhou', false],
    ]);
    await expect(firstValueFrom(service.publicarLayout(id, 2))).rejects.toMatchObject({
      status: 409,
    });
  });

  it('versions the calibration and keeps the inherited values', async () => {
    const id = IDS_PILOTO.template44;
    expect((await firstValueFrom(service.calibracao(id))).versao).toBe(0);
    const vazio = {
      limiarMarcada: null,
      limiarDuvidoso: null,
      razaoRasura: null,
      nivelTintaSolida: null,
      detectarMarcaForaDaBolha: null,
    };
    await expect(
      firstValueFrom(service.salvarCalibracao(id, { ...vazio, limiarMarcada: 0.4 })),
    ).rejects.toMatchObject({ status: 400 });
    const salva = await firstValueFrom(
      service.salvarCalibracao(id, { ...vazio, limiarMarcada: 0.55 }),
    );
    expect(salva).toMatchObject({
      versao: 1,
      valores: { limiarMarcada: 0.55, razaoRasura: null },
      efetivos: { limiarMarcada: 0.55, razaoRasura: 0.85 },
    });
  });

  it('seeds the layouts once per QR code', async () => {
    const primeira = await firstValueFrom(service.cargaInicial({}));
    expect(primeira).toEqual({ criados: 6, ignorados: 1, semMaster: [37, 38, 39] });
    const segunda = await firstValueFrom(service.cargaInicial({}));
    expect(segunda).toMatchObject({ criados: 0, ignorados: 7 });
  });

  it('lets only AdminCliente or above write', async () => {
    await entrar(LEITOR);
    await expect(firstValueFrom(service.listar())).rejects.toMatchObject({ status: 403 });
    await entrar('pedro.albuquerque@inove.exemplo', IDS.manaus);
    expect((await firstValueFrom(service.listar())).total).toBeGreaterThan(0);
    await expect(firstValueFrom(service.criar(novo))).rejects.toMatchObject({ status: 403 });
    await entrar(MARINA, IDS.seducpa);
    await expect(firstValueFrom(service.detalhar(IDS_PILOTO.template44))).rejects.toMatchObject({
      status: 404,
    });
  });
});
