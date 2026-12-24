import { TestBed } from '@angular/core/testing';
import { atualizar, botao, elemento, renderizar, textoDe } from '../../../../../../testing/apoio';
import {
  ElementoGradeDeQuestoes,
  ElementoQuadroDeFlags,
  ElementoTexto,
} from '../../../models/desenho.model';
import { EditorDesenho, documentoVazio } from '../../estado/editor-desenho';
import { PALETA } from '../../utils/elementos';
import { mmParaPontos } from '../../utils/geometria';
import { PainelPropriedadesComponent } from './painel-propriedades.component';

const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;

describe('PainelPropriedadesComponent', () => {
  let editor: EditorDesenho;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [EditorDesenho] });
    editor = TestBed.inject(EditorDesenho);
    editor.cartao.set({ qtdQuestoes: 40, qtdAlternativas: 4 });
    editor.perfil.set({ flags: ['ausente', 'deficiente'], letrasCodigo: '', porLinha: 5 });
    editor.carregar(documentoVazio());
  });

  const montar = () => renderizar(PainelPropriedadesComponent);

  function digitar(campo: HTMLInputElement | HTMLTextAreaElement, valor: string): void {
    campo.value = valor;
    campo.dispatchEvent(new Event('input', { bubbles: true }));
    campo.dispatchEvent(new Event('change', { bubbles: true }));
  }

  it('edits radius and stroke of the card when nothing is selected', async () => {
    const fixture = await montar();
    expect(textoDe(fixture)).toContain('Raio da bolha');
    digitar(elemento<HTMLInputElement>(fixture, '#campo-raio'), '2');
    expect(editor.documento().bolha).toEqual({ raio: mmParaPontos(2), espessura: 3 });
  });

  it('edits the selected element in millimetres, one history step per field', async () => {
    editor.inserir(item('texto'));
    const fixture = await montar();
    digitar(elemento<HTMLInputElement>(fixture, '#campo-x'), '12');
    await atualizar(fixture);
    digitar(elemento<HTMLTextAreaElement>(fixture, '#campo-texto'), 'Prova bimestral');
    await atualizar(fixture);
    expect(editor.documento().elementos[0]).toMatchObject({
      x: mmParaPontos(12),
      texto: 'Prova bimestral',
    } satisfies Partial<ElementoTexto>);
    editor.desfazer();
    await atualizar(fixture);
    expect((editor.documento().elementos[0] as ElementoTexto).texto).toBe('Cartão-resposta');
    expect(elemento<HTMLTextAreaElement>(fixture, '#campo-texto').value).toBe('Cartão-resposta');
  });

  it('does not apply an invalid value and shows why', async () => {
    editor.inserir(item('qr'));
    const fixture = await montar();
    const antes = editor.documento();
    digitar(elemento<HTMLInputElement>(fixture, '#campo-largura'), '10');
    await atualizar(fixture);
    expect(editor.documento()).toBe(antes);
    expect(textoDe(fixture)).toContain('O mínimo é 25.4');
  });

  it('adjusts the total of a grid when the questions per column change', async () => {
    editor.inserir(item('grade'));
    editor.atualizar('grade', { colunas: 2, questoesPorColuna: 25, quantidade: 40 });
    const fixture = await montar();
    digitar(elemento<HTMLInputElement>(fixture, '#campo-questoesPorColuna'), '15');
    await atualizar(fixture);
    expect(editor.documento().elementos[0]).toMatchObject({ questoesPorColuna: 15, quantidade: 30 });
    digitar(elemento<HTMLInputElement>(fixture, '#campo-quantidade'), '5');
    await atualizar(fixture);
    expect(editor.documento().elementos[0]).toMatchObject({ quantidade: 30 });
    expect(textoDe(fixture)).toContain('entre 16 e 30');
  });

  it('adds flag items and duplicates or deletes the element', async () => {
    editor.inserir(item('flags'));
    editor.atualizar('flags', { itens: [{ nome: 'ausente', rotulo: 'Ausente' }] } as Partial<
      ElementoQuadroDeFlags
    >);
    const fixture = await montar();
    botao(fixture.nativeElement, 'Incluir item').click();
    await atualizar(fixture);
    expect((editor.documento().elementos[0] as ElementoQuadroDeFlags).itens).toEqual([
      { nome: 'ausente', rotulo: 'Ausente' },
      { nome: 'deficiente', rotulo: 'Deficiente' },
    ]);
    botao(fixture.nativeElement, 'Duplicar').click();
    await atualizar(fixture);
    expect(editor.documento().elementos).toHaveLength(2);
    botao(fixture.nativeElement, 'Excluir').click();
    expect(editor.documento().elementos).toHaveLength(1);
  });

  it('gives each flag item its own ids, so each label points to its own field', async () => {
    editor.inserir(item('flags'));
    const fixture = await montar();
    const raiz = fixture.nativeElement as HTMLElement;
    const ids = [...raiz.querySelectorAll('[id]')].map((e) => e.id);
    expect(new Set(ids).size).toBe(ids.length);
    const rotulos = [...raiz.querySelectorAll<HTMLLabelElement>('label[for$=campo-rotulo]')];
    expect(rotulos.map((l) => l.htmlFor)).toEqual(['item-0-campo-rotulo', 'item-1-campo-rotulo']);
    for (const [i, rotulo] of rotulos.entries()) {
      expect(rotulo.control!.closest('[data-item]')!.getAttribute('data-item')).toBe(String(i));
    }
  });

  it('is disabled and without actions in read-only mode', async () => {
    editor.inserir(item('qr'));
    editor.somenteLeitura.set(true);
    const fixture = await montar();
    expect(elemento<HTMLInputElement>(fixture, '#campo-x').disabled).toBe(true);
    expect((fixture.nativeElement as HTMLElement).querySelectorAll('button')).toHaveLength(0);
  });

  it('changes the style and the color of a text', async () => {
    editor.inserir(item('texto'));
    const fixture = await montar();
    elemento<HTMLInputElement>(fixture, '#campo-italico').click();
    await atualizar(fixture);
    const seletor = elemento<HTMLInputElement>(fixture, '[data-teste=cor]');
    digitar(seletor, '#336699');
    await atualizar(fixture);
    expect(editor.documento().elementos[0]).toMatchObject({ italico: true, cor: '#336699' });
  });

  it('turns the gray numbering background on and colors the bubbles of a grid', async () => {
    editor.inserir(item('grade'));
    const fixture = await montar();
    elemento<HTMLInputElement>(fixture, '#campo-fundoCinza').click();
    await atualizar(fixture);
    digitar(elemento<HTMLInputElement>(fixture, '[data-teste=corBolha]'), '#1f4e9c');
    await atualizar(fixture);
    expect(editor.documento().elementos[0]).toMatchObject({
      fundoNumeracao: 'cinza',
      corBolha: '#1f4e9c',
    });
    expect((editor.documento().elementos[0] as ElementoGradeDeQuestoes).corNumeracao).toBeUndefined();
  });
});
