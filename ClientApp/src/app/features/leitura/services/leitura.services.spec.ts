import { TestBed } from '@angular/core/testing';
import { firstValueFrom, last } from 'rxjs';
import { JobService } from '@shared/services/job.service';
import { MARINA, configurarComMock, entrar } from '../../../../testing/apoio';
import { IDS, id } from '../../../mock/mock-dados';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { NovoLoteForm } from '../forms/lote.form';
import { AlertasService, CartoesService, LotesService } from './leitura.services';

const LIDO = id(6001);
const EM_REVISAO = id(6002);
const COM_FLAG = id(6003);
const SEM_QR = id(6004);
const DUPLICADO = id(6006);

describe('reading services against the mock', () => {
  let lotes: LotesService;
  let cartoes: CartoesService;
  let alertas: AlertasService;

  beforeEach(async () => {
    configurarComMock();
    await entrar(MARINA, IDS.manaus);
    lotes = TestBed.inject(LotesService);
    cartoes = TestBed.inject(CartoesService);
    alertas = TestBed.inject(AlertasService);
  });

  const obter = (cartaoId: string) => firstValueFrom(cartoes.obter(cartaoId));
  const consultarJob = (jobId: string) => firstValueFrom(TestBed.inject(JobService).obter(jobId));

  it('uploads PDFs, refuses the other files and reads the pages as the job runs', async () => {
    const corpo = new NovoLoteForm().corpo([
      new File(['%PDF'], 'turma.pdf'),
      new File(['x'], 'foto.txt'),
    ]);
    const { resposta } = await firstValueFrom(lotes.enviar(corpo).pipe(last()));
    expect(resposta!.arquivos.map((a) => a.aceito)).toEqual([true, false]);

    expect((await firstValueFrom(lotes.obter(resposta!.id))).estado).toBe('Recebido');
    await consultarJob(resposta!.jobId);
    const andamento = await firstValueFrom(lotes.obter(resposta!.id));
    expect(andamento.estado).toBe('Lendo');
    expect(andamento.contadores.recebido! + andamento.contadores.processando!).toBeGreaterThan(0);

    await consultarJob(resposta!.jobId);
    const fim = await firstValueFrom(lotes.obter(resposta!.id));
    expect(fim.estado).toBe('ConcluidoComPendencias');
    expect(fim.contadores).toMatchObject({
      lido: 1,
      requerRevisao: 1,
      naoIdentificado: 1,
      duplicado: 1,
      recebido: 0,
    });
    const lista = await firstValueFrom(lotes.listar());
    expect(lista.itens.map((l) => l.id)).toContain(resposta!.id);
  });

  it('refuses a batch without any PDF, saying why in errors.arquivos', async () => {
    const corpo = new NovoLoteForm().corpo([new File(['x'], 'foto.txt')]);
    await expect(firstValueFrom(lotes.enviar(corpo).pipe(last()))).rejects.toMatchObject({
      status: 400,
      error: { errors: { arquivos: ['foto.txt: O arquivo não é um PDF.'] } },
    });
  });

  it('walks the queue, wrapping around and filtering by class', async () => {
    const primeiro = await firstValueFrom(cartoes.proximo({}));
    expect(primeiro).toMatchObject({ numero: 921, restantes: 2 });
    expect(await firstValueFrom(cartoes.proximo({}, 922, COM_FLAG))).toMatchObject({ numero: 921 });
    expect(await firstValueFrom(cartoes.proximo({ turmaId: IDS_PILOTO.turmaA }))).toMatchObject({
      numero: 922,
    });
    expect(
      await firstValueFrom(cartoes.proximo({ turmaId: IDS_PILOTO.turmaA }, 922, COM_FLAG)),
    ).toBeNull();
  });

  it('never returns the answer key and guards decisions by version', async () => {
    const cartao = await obter(EM_REVISAO);
    expect(JSON.stringify(cartao)).not.toContain('gabarito');
    expect(cartao.questoes).toHaveLength(44);
    expect(cartao.questoes[16]).toMatchObject({
      pendente: true,
      sugestao: { resposta: 'Letra', letra: 'B' },
    });

    await expect(firstValueFrom(cartoes.confirmar(EM_REVISAO, 1))).rejects.toMatchObject({
      error: { codigo: 'pendencias' },
    });
    const decisao = await firstValueFrom(
      cartoes.decidir(EM_REVISAO, 17, { acao: 'Aceitar', versao: 1 }),
    );
    expect(decisao).toMatchObject({ letra: 'B', versao: 2, questoesPendentes: [], jobId: null });
    await expect(
      firstValueFrom(cartoes.decidir(EM_REVISAO, 17, { acao: 'Branco', versao: 1 })),
    ).rejects.toMatchObject({ error: { codigo: 'conflito' } });
    expect(await firstValueFrom(cartoes.confirmar(EM_REVISAO, 2))).toMatchObject({
      estado: 'Revisado',
    });
    // Correção em cartão já revisado recalcula.
    expect(
      (await firstValueFrom(cartoes.decidir(EM_REVISAO, 1, { acao: 'Branco', versao: 3 }))).jobId,
    ).not.toBeNull();
  });

  it('resolves alerts by acting on the card', async () => {
    const resumo = () => firstValueFrom(alertas.resumo());
    expect(await resumo()).toEqual({
      revisao: 2,
      qrIlegivel: 1,
      alunoDesconhecido: 1,
      duplicado: 1,
      templateIncompativel: 1,
      erro: 1,
    });

    const { jobId } = await firstValueFrom(
      cartoes.identificar(SEM_QR, {
        simuladoId: IDS_PILOTO.simulado7,
        alunoId: IDS_PILOTO.alunoBruno,
        versao: 1,
      }),
    );
    await consultarJob(jobId);
    // Bruno já tem um cartão válido: o identificado agora é duplicado.
    expect((await obter(SEM_QR)).estado).toBe('Duplicado');
    expect((await resumo()).qrIlegivel).toBe(0);

    const troca = await firstValueFrom(cartoes.tornarValido(DUPLICADO, 1));
    expect(troca.substituido).toBe(EM_REVISAO);
    expect((await obter(EM_REVISAO)).alerta).toMatchObject({
      tipo: 'Duplicado',
      cartaoValidoId: DUPLICADO,
    });

    // O contrato não diz se o fim do job muda a `versao`: relê, como a tela.
    const { versao } = await obter(SEM_QR);
    await firstValueFrom(cartoes.descartar(SEM_QR, { motivo: 'Página repetida.', versao }));
    const abertos = await firstValueFrom(alertas.listar({ tipo: 'Duplicado' }));
    expect(abertos.itens.map((a) => a.cartaoId)).toEqual([EM_REVISAO]);
  });

  it('serves page and crop as PNG and reprocesses batches', async () => {
    for (const blob of [
      await firstValueFrom(cartoes.imagem(LIDO, 'alinhada')),
      await firstValueFrom(cartoes.recorte(LIDO, 17)),
    ]) {
      expect(blob.type).toBe('image/png');
      expect(blob.size).toBeGreaterThan(1000);
    }
    await expect(firstValueFrom(cartoes.imagem(SEM_QR, 'alinhada'))).rejects.toMatchObject({
      status: 404,
    });

    const releitura = await firstValueFrom(
      lotes.reprocessar(IDS_PILOTO.lote1, { apenas: ['Erro'], motivo: 'Template corrigido.' }),
    );
    expect(releitura.cartoes).toBe(1);
    await consultarJob(releitura.jobId);
    expect((await obter(id(6007))).estado).toBe('Lido');
  });
});
