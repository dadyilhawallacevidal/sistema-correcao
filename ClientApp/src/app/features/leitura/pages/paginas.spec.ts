import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { firstValueFrom } from 'rxjs';
import {
  MARINA,
  atualizar,
  botao,
  configurarComMock,
  elemento,
  entrar,
  renderizar,
  textoDe,
} from '../../../../testing/apoio';
import { IDS, id } from '../../../mock/mock-dados';
import { IDS_PILOTO } from '../../../mock/piloto/base';
import { CartoesService } from '../services/leitura.services';
import { AlertasComponent } from './alertas/alertas.component';
import { CartaoComponent } from './cartao/cartao.component';
import { FilaComponent } from './fila/fila.component';
import { LoteDetalheComponent } from './lote-detalhe/lote-detalhe.component';
import { LoteNovoComponent } from './lote-novo/lote-novo.component';
import { LotesComponent } from './lotes/lotes.component';

describe('reading pages', () => {
  const originais = { criar: URL.createObjectURL, revogar: URL.revokeObjectURL };

  beforeEach(async () => {
    URL.createObjectURL = () => 'blob:teste';
    URL.revokeObjectURL = () => undefined;
    configurarComMock();
    await entrar(MARINA, IDS.manaus);
  });
  afterEach(() => {
    URL.createObjectURL = originais.criar;
    URL.revokeObjectURL = originais.revogar;
  });

  it('lists the batches with their counts', async () => {
    const texto = textoDe(await renderizar(LotesComponent));
    expect(texto).toContain('L-20270315-001');
    expect(texto).toContain('1 lido · 2 em revisão · 3 não identificados · 1 duplicado · 1 erro');
  });

  it('asks for files before sending a new batch', async () => {
    const fixture = await renderizar(LoteNovoComponent);
    expect(botao(fixture.nativeElement, 'Enviar e ler').disabled).toBe(true);
    expect(textoDe(fixture)).toContain('até 20 arquivos');
  });

  it('shows the batch files and cards', async () => {
    const texto = textoDe(await renderizar(LoteDetalheComponent, { id: IDS_PILOTO.lote1 }));
    expect(texto).toContain('turma-b.pdf');
    expect(texto).toContain('#921');
    expect(texto).toContain('Com pendências');
  });

  it('orders the review queue by card number', async () => {
    const fixture = await renderizar(FilaComponent);
    const linhas = [...(fixture.nativeElement as HTMLElement).querySelectorAll('tbody tr')];
    expect(linhas.map((l) => l.textContent?.includes('#921'))).toEqual([true, false]);
    expect(textoDe(fixture)).toContain('2 cartão(ões) aguardando revisão');
  });

  it('lists open alerts with the actions of each type', async () => {
    const texto = textoDe(await renderizar(AlertasComponent));
    expect(texto).toContain('Matrícula não cadastrada');
    expect(texto).toContain('2019009999');
    expect(texto).toContain('Vincular aluno');
    expect(texto).toContain('Tornar válido');
  });

  describe('card review', () => {
    const cartaoId = id(6002);
    let fixture: ComponentFixture<CartaoComponent>;
    const tecla = async (key: string, extra: KeyboardEventInit = {}) => {
      document.dispatchEvent(new KeyboardEvent('keydown', { key, ...extra }));
      await atualizar(fixture);
    };
    const questao = async (numero: number) =>
      (await firstValueFrom(TestBed.inject(CartoesService).obter(cartaoId))).questoes[numero - 1];

    beforeEach(async () => {
      fixture = await renderizar(CartaoComponent, { id: cartaoId });
      await atualizar(fixture);
    });

    it('opens on the doubtful question without the answer key', () => {
      const texto = textoDe(fixture);
      expect(texto).toContain('Cartão #921');
      expect(texto).toContain('Ana Beatriz Exemplo');
      expect(texto).toContain('Questão 17 · o que o motor viu');
      expect(texto).toContain('Marca duvidosa: B com 58%');
      expect(texto).toContain('2 na fila');
      expect(texto).not.toMatch(/gabarito(?! oculto)/i);
      expect(botao(fixture.nativeElement, 'Concluir revisão').disabled).toBe(true);
    });

    it('accepts with Enter and then allows concluding', async () => {
      await tecla('Enter');
      expect(await questao(17)).toMatchObject({ resposta: 'Letra', letra: 'B', pendente: false });
      expect(botao(fixture.nativeElement, 'Concluir revisão').disabled).toBe(false);
      // Sem pendência, outro Enter não sobrescreve a decisão.
      await tecla('Enter');
      expect((await firstValueFrom(TestBed.inject(CartoesService).obter(cartaoId))).versao).toBe(2);
    });

    it('maps letters, Shift+B and M to decisions', async () => {
      await tecla('d');
      expect(await questao(17)).toMatchObject({ resposta: 'Letra', letra: 'D' });
      await tecla('b');
      expect(await questao(17)).toMatchObject({ resposta: 'Letra', letra: 'B' });
      await tecla('B', { shiftKey: true });
      expect(await questao(17)).toMatchObject({ resposta: 'Branco' });
      await tecla('m');
      expect(await questao(17)).toMatchObject({ resposta: 'Multipla' });
      // A–D é o cartão: E não faz nada; atalho com Ctrl é do navegador.
      await tecla('e');
      await tecla('a', { ctrlKey: true });
      expect(await questao(17)).toMatchObject({ resposta: 'Multipla' });
    });

    it('concludes the review and moves to the next card in the queue', async () => {
      const navegar = vi.spyOn(TestBed.inject(Router), 'navigate').mockResolvedValue(true);
      await tecla('Enter');
      botao(fixture.nativeElement, 'Concluir revisão').click();
      // Há toast aberto (timer de 6 s): `whenStable` esperaria por ele.
      await vi.waitFor(() => {
        fixture.detectChanges();
        expect(navegar).toHaveBeenCalledWith(['/leitura/revisao', id(6003)], {
          queryParamsHandling: 'preserve',
        });
      });
      const cartao = await firstValueFrom(TestBed.inject(CartoesService).obter(cartaoId));
      expect(cartao.estado).toBe('Revisado');
    });

    it('selects another question from the full list', async () => {
      elemento(fixture, '[data-questao="30"]').click();
      await atualizar(fixture);
      expect(textoDe(fixture)).toContain('Questão 30 · o que o motor viu');
      expect(textoDe(fixture)).toContain('Dupla marcação');
    });
  });

  it('offers identification for an unidentified card', async () => {
    const fixture = await renderizar(CartaoComponent, { id: id(6005) });
    expect(textoDe(fixture)).toContain('Vincular aluno');
    expect(textoDe(fixture)).toContain('Matrícula não cadastrada');
  });
});
