import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { Coluna } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { atualizar, elemento, renderizar, textoDe } from '../../../../testing/apoio';
import { ConsultaComponent } from './consulta.component';

interface Linha {
  alunoId: string;
  nota: number;
}

describe('ConsultaComponent sorting', () => {
  beforeEach(() => TestBed.configureTestingModule({}));

  it('cycles ascending, descending and default through `ordenar`, keeping date filters', async () => {
    const pedidos: ParametrosListagem[] = [];
    const colunas: Coluna<Linha>[] = [
      { titulo: 'Nota', texto: (l) => String(l.nota), ordenar: 'nota', num: true },
    ];
    const fixture = await renderizar(ConsultaComponent<Linha>, {
      colunas,
      chave: (l: Linha) => l.alunoId,
      ordenacaoInicial: '-nome',
      filtros: [{ nome: 'de', rotulo: 'De', tipo: 'data', valorInicial: '2027-03-09', opcoes: [] }],
      buscar: (p: ParametrosListagem) => {
        pedidos.push(p);
        return of({ itens: [{ alunoId: 'a', nota: 7 }], total: 1, pagina: 1, tamanho: 20 });
      },
    });
    const cabecalho = () => elemento<HTMLButtonElement>(fixture, 'th button');
    for (const esperado of ['nota', '-nota', undefined]) {
      cabecalho().click();
      await atualizar(fixture);
      expect(pedidos.at(-1)!.ordenar).toBe(esperado);
    }
    expect(pedidos[0]).toMatchObject({ ordenar: '-nome', de: '2027-03-09' });
    expect(elemento(fixture, 'td.num').textContent).toContain('7');
    expect(elemento<HTMLInputElement>(fixture, 'input[type=date]').value).toBe('2027-03-09');
    expect(textoDe(fixture)).toContain('1–1 de 1');
  });
});
