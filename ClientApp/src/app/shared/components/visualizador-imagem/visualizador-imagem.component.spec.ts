import { TestBed } from '@angular/core/testing';
import { atualizar, elemento, renderizar, textoDe } from '../../../../testing/apoio';
import { VisualizadorImagemComponent } from './visualizador-imagem.component';

describe('VisualizadorImagemComponent', () => {
  const originais = { criar: URL.createObjectURL, revogar: URL.revokeObjectURL };
  let revogados: string[];
  let proximo = 0;

  beforeEach(() => {
    revogados = [];
    URL.createObjectURL = () => `blob:${++proximo}`;
    URL.revokeObjectURL = (u) => void revogados.push(u);
    TestBed.configureTestingModule({});
  });
  afterEach(() => {
    URL.createObjectURL = originais.criar;
    URL.revokeObjectURL = originais.revogar;
  });

  const carregar = async (entradas: Record<string, unknown> = {}) => {
    const fixture = await renderizar(VisualizadorImagemComponent, {
      imagem: new Blob(['x']),
      marcacoes: [
        {
          id: 'q17',
          x: 1000,
          y: 2000,
          largura: 200,
          altura: 100,
          tipo: 'duvida',
          rotulo: 'Questão 17',
        },
      ],
      larguraReferencia: 2480,
      ...entradas,
    });
    const area = elemento(fixture, '.area');
    Object.defineProperty(area, 'clientWidth', { value: 620 });
    Object.defineProperty(area, 'clientHeight', { value: 400 });
    const imagem = elemento<HTMLImageElement>(fixture, 'img');
    Object.defineProperty(imagem, 'naturalWidth', { value: 1240 });
    Object.defineProperty(imagem, 'naturalHeight', { value: 1754 });
    imagem.dispatchEvent(new Event('load'));
    await atualizar(fixture);
    return { fixture, area, visor: fixture.componentInstance };
  };

  it('fits the width and places the overlay in the reference coordinates', async () => {
    const { fixture, visor } = await carregar();
    expect(visor.zoom()).toBe(0.5);
    expect(elemento(fixture, 'svg').getAttribute('viewBox')).toBe('0 0 2480 3508');
    expect(elemento(fixture, 'rect').getAttribute('class')).toContain('duvida');
    expect(textoDe(fixture)).toContain('50%');
  });

  it('zooms around the center, pans with keys and drag, and reports clicks only without dragging', async () => {
    const { fixture, area, visor } = await carregar();
    const cliques: string[] = [];
    visor.marcacaoClicada.subscribe((id) => cliques.push(id));

    visor.ampliar();
    expect(visor.zoom()).toBeCloseTo(0.625);
    expect(visor.deslocamento()).toEqual({ x: -77.5, y: -50 });
    visor.ajustar();
    area.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowLeft' }));
    expect(visor.deslocamento()).toEqual({ x: 40, y: 0 });

    const rect = elemento<SVGRectElement>(fixture, 'rect');
    rect.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    // Ponteiro sintético não existe para o jsdom capturar.
    area.setPointerCapture = () => undefined;
    area.dispatchEvent(new MouseEvent('pointerdown', { clientX: 0, clientY: 0, button: 0 }));
    area.dispatchEvent(new MouseEvent('pointermove', { clientX: 30, clientY: 10 }));
    area.dispatchEvent(new MouseEvent('pointerup'));
    rect.dispatchEvent(new MouseEvent('click', { bubbles: true }));
    expect(visor.deslocamento()).toEqual({ x: 70, y: 10 });
    expect(cliques).toEqual(['q17']);
  });

  it('centers the focused mark and releases the object URL', async () => {
    const { fixture, visor } = await carregar({ foco: 'q17' });
    // Centro da marca (1100, 2050) na escala 0,5 (imagem/referência) × 0,5 (zoom).
    expect(visor.deslocamento()).toEqual({ x: 310 - 275, y: 200 - 512.5 });

    const antes = elemento<HTMLImageElement>(fixture, 'img').getAttribute('src')!;
    fixture.componentRef.setInput('imagem', null);
    await atualizar(fixture);
    expect(revogados).toEqual([antes]);
    expect(textoDe(fixture)).toContain('Sem imagem.');
  });
});
