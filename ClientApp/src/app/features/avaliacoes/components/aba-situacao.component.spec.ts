import { HttpClient } from '@angular/common/http';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { firstValueFrom } from 'rxjs';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { GESTOR, botao, configurarComMock, entrar, renderizar } from '../../../../testing/apoio';
import { MockErro } from '../../../mock/mock-erro';
import { mockApi } from '../../../mock/mock.interceptor';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { SimuladosService } from '../services/simulados.service';
import { AbaSituacaoComponent } from './aba-situacao.component';

describe('AbaSituacaoComponent', () => {
  const id = IDS_PILOTO.simulado7;
  const detalhe = () => firstValueFrom(TestBed.inject(SimuladosService).detalhe(id));
  const mensagens = () =>
    TestBed.inject(ToastService)
      .toasts()
      .map((t) => t.mensagem);

  beforeEach(async () => {
    configurarComMock();
    await entrar(GESTOR);
  });

  afterEach(() => vi.restoreAllMocks());

  async function abrir() {
    const confirmar = vi.spyOn(TestBed.inject(DialogoService), 'confirmar').mockResolvedValue(true);
    const fixture = await renderizar(AbaSituacaoComponent, { simulado: await detalhe() });
    const mudou = vi.fn();
    fixture.componentInstance.mudou.subscribe(mudou);
    return { fixture, confirmar, mudou };
  }

  const clicar = (fixture: ComponentFixture<unknown>, rotulo: string) => {
    botao(fixture.nativeElement, rotulo).click();
    fixture.detectChanges();
  };

  const enviarLote = () => {
    const corpo = new FormData();
    corpo.append('simuladoId', id);
    corpo.append('arquivos', new File(['%PDF'], 'turma.pdf'));
    return firstValueFrom(TestBed.inject(HttpClient).post('/api/v1/lotes', corpo));
  };

  it('blocks closing while cards are being read, without offering to close anyway', async () => {
    await enviarLote();
    const { fixture, confirmar, mudou } = await abrir();
    clicar(fixture, 'Encerrar');
    await vi.waitFor(() =>
      expect(mensagens()).toContain(
        'Há leitura de cartões em andamento. Aguarde a conclusão dos lotes para encerrar.',
      ),
    );
    expect(confirmar).not.toHaveBeenCalled();
    expect(mudou).not.toHaveBeenCalled();
    expect((await detalhe()).situacao).toBe('EmAplicacao');
  });

  it('blocks going back to draft while cards are being read', async () => {
    await enviarLote();
    const { fixture, confirmar, mudou } = await abrir();
    clicar(fixture, 'Voltar para rascunho');
    await vi.waitFor(() =>
      expect(mensagens()).toContain(
        'Há leitura de cartões em andamento. Aguarde a conclusão dos lotes para voltar a rascunho.',
      ),
    );
    // Só o aviso inicial da volta a rascunho; nada de "assim mesmo".
    expect(confirmar).toHaveBeenCalledTimes(1);
    expect(mudou).not.toHaveBeenCalled();
    expect((await detalhe()).situacao).toBe('EmAplicacao');
  });

  it('still offers to close anyway when only review items are pending', async () => {
    const { fixture, confirmar, mudou } = await abrir();
    vi.spyOn(mockApi, 'responder').mockImplementationOnce(() => {
      throw new MockErro(409, 'pendencias', 'Há 2 cartões em revisão.');
    });
    clicar(fixture, 'Encerrar');
    await vi.waitFor(() => expect(mudou).toHaveBeenCalled());
    expect(confirmar).toHaveBeenCalledWith(
      'Há pendências',
      expect.any(String),
      'Encerrar assim mesmo',
      true,
    );
  });
});
