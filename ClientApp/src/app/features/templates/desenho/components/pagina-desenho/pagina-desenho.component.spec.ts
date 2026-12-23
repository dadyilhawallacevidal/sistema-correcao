import { TestBed } from '@angular/core/testing';
import { atualizar, renderizar } from '../../../../../../testing/apoio';
import { EditorDesenho, documentoVazio } from '../../estado/editor-desenho';
import { PALETA } from '../../utils/elementos';
import { mmParaPontos } from '../../utils/geometria';
import { LARGURA_A_100, PaginaDesenhoComponent } from './pagina-desenho.component';

const item = (chave: string) => PALETA.flatMap((g) => g.itens).find((i) => i.chave === chave)!;

/** Retângulo de tela fictício: o jsdom não calcula layout. */
const retangulo = (left: number, top: number, width: number, height: number) =>
  ({ left, top, width, height, right: left + width, bottom: top + height }) as DOMRect;

/** O jsdom não tem `PointerEvent`. */
const ponteiro = (tipo: string, clientX: number, button = 0) =>
  Object.assign(new Event(tipo, { bubbles: true, cancelable: true }), {
    clientX,
    clientY: 0,
    button,
  });

describe('PaginaDesenhoComponent', () => {
  let editor: EditorDesenho;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [EditorDesenho] });
    editor = TestBed.inject(EditorDesenho);
    editor.cartao.set({ qtdQuestoes: 8, qtdAlternativas: 4 });
    editor.perfil.set({ flags: ['ausente'], letrasCodigo: '', porLinha: 5 });
    editor.carregar(documentoVazio());
    for (const chave of ['qr', 'retangulo', 'linha', 'texto', 'grade']) editor.inserir(item(chave));
  });

  async function montar(entradas: Record<string, unknown> = {}) {
    const fixture = await renderizar(PaginaDesenhoComponent, entradas);
    const raiz = fixture.nativeElement as HTMLElement;
    // Página de 1240 px: metade do master, com o canto em (100, 50).
    raiz.querySelector('svg.papel')!.getBoundingClientRect = () => retangulo(100, 50, 1240, 1754);
    raiz.querySelector('.mesa')!.getBoundingClientRect = () => retangulo(0, 0, 1600, 900);
    return { fixture, raiz, componente: fixture.componentInstance };
  }

  it('draws every element on a 2480 × 3508 page with a ruler in millimetres', async () => {
    const { raiz } = await montar();
    const svg = raiz.querySelector('svg.papel')!;
    expect(svg.getAttribute('viewBox')).toBe('0 0 2480 3508');
    expect([...svg.querySelectorAll('g.elemento')].map((g) => g.getAttribute('data-id'))).toEqual([
      'qr', 'retangulo', 'linha', 'texto', 'grade',
    ]);
    expect(svg.querySelectorAll('g[data-id=grade] circle')).toHaveLength(32);
    const rotulos = [...raiz.querySelectorAll('app-regua.topo text')].map((t) => t.textContent);
    expect(rotulos.slice(0, 3)).toEqual(['0', '10', '20']);
    expect(rotulos.at(-1)).toBe('210');
  });

  it('follows the zoom without changing the coordinates', async () => {
    const { fixture, raiz } = await montar();
    const documento = editor.documento();
    editor.definirZoom(200);
    await atualizar(fixture);
    expect(Number(raiz.querySelector('svg.papel')!.getAttribute('width'))).toBeCloseTo(
      2 * LARGURA_A_100,
    );
    editor.definirZoom(25);
    await atualizar(fixture);
    expect(Number(raiz.querySelector('svg.papel')!.getAttribute('width'))).toBeCloseTo(
      LARGURA_A_100 / 4,
    );
    expect(editor.documento()).toBe(documento);
  });

  it('inserts what is dropped from the palette at the point of the page', async () => {
    const { componente } = await montar();
    expect(componente.pontoNaPagina(600, 550)).toEqual({ x: 1000, y: 1000 });
    const id = componente.soltarDaPaleta(item('logo-cliente'), 600, 550)!;
    const logo = editor.documento().elementos.find((e) => e.id === id)!;
    // 1000 pontos ≈ 84,7 mm, encaixado em 85 mm.
    expect([logo.x, logo.y]).toEqual([mmParaPontos(85), mmParaPontos(85)]);
    expect(componente.soltarDaPaleta(item('logo-cliente'), 20, 20)).toBeNull();
  });

  it('selects, highlights problems and offers the handles of each type', async () => {
    const { fixture, raiz } = await montar({ destacados: new Set(['linha']) });
    expect(raiz.querySelector('g[data-id=linha]')!.classList).toContain('com-problema');
    const alcas = () => [...raiz.querySelectorAll('.alca')].map((a) => a.getAttribute('data-alca'));

    editor.selecionar('qr');
    await atualizar(fixture);
    expect(alcas()).toHaveLength(8);
    editor.selecionar('linha');
    await atualizar(fixture);
    expect(alcas()).toEqual(['e', 'w']);
    editor.selecionar('grade');
    await atualizar(fixture);
    expect(alcas()).toEqual(['se']);

    raiz.querySelector('g[data-id=texto]')!.dispatchEvent(new Event('pointerdown', { bubbles: true }));
    expect(editor.selecionadoId()).toBe('texto');
    raiz.querySelector('.mesa')!.dispatchEvent(new Event('pointerdown', { bubbles: true }));
    expect(editor.selecionadoId()).toBeNull();

    editor.somenteLeitura.set(true);
    editor.selecionar('qr');
    await atualizar(fixture);
    expect(alcas()).toEqual([]);
  });

  it('reaches and selects the components by keyboard', async () => {
    const { fixture, raiz } = await montar();
    editor.selecionar(null);
    await atualizar(fixture);
    const componentes = [...raiz.querySelectorAll<SVGGElement>('g.elemento')];
    expect(componentes.map((g) => g.getAttribute('tabindex'))).toEqual(['0', '0', '0', '0', '0']);
    expect(componentes[0].getAttribute('aria-label')).toBe('QR Code');
    const linha = componentes[2];
    linha.focus();
    linha.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
    await atualizar(fixture);
    expect(editor.selecionadoId()).toBe('linha');
    expect(linha.getAttribute('aria-pressed')).toBe('true');
    expect(document.activeElement).toBe(linha);
  });

  it('moves the element by the dragged distance, ignoring a plain click', async () => {
    const { componente } = await montar();
    let resets = 0;
    const source = { reset: () => resets++ };
    const antes = editor.documento();
    componente.aoSoltar('qr', { distance: { x: 3, y: 0 }, source });
    expect(editor.documento()).toBe(antes);
    componente.aoSoltar('qr', { distance: { x: mmParaPontos(10), y: 0 }, source });
    expect(editor.documento().elementos[0].x).toBe(mmParaPontos(18));
    expect(resets).toBe(2);
  });

  it('resizes by dragging a handle, as a single history step', async () => {
    const { fixture, raiz } = await montar();
    editor.encaixe.set(false);
    editor.selecionar('retangulo');
    await atualizar(fixture);
    raiz.querySelector('.alca-e')!.dispatchEvent(ponteiro('pointerdown', 500));
    window.dispatchEvent(ponteiro('pointermove', 520));
    window.dispatchEvent(ponteiro('pointermove', 550));
    window.dispatchEvent(ponteiro('pointerup', 550));
    window.dispatchEvent(ponteiro('pointermove', 900));
    const retang = () => editor.documento().elementos[1] as { largura: number };
    expect(retang().largura).toBe(700);
    editor.desfazer();
    expect(retang().largura).toBe(600);
  });

  it('commits what is being typed and ignores other buttons on a handle', async () => {
    const { fixture, raiz } = await montar();
    editor.selecionar('retangulo');
    await atualizar(fixture);
    const campo = document.body.appendChild(document.createElement('input'));
    campo.focus();
    const antes = editor.documento();
    const alca = () => raiz.querySelector('.alca-e')!;
    alca().dispatchEvent(ponteiro('pointerdown', 500, 2));
    window.dispatchEvent(ponteiro('pointermove', 900));
    expect(editor.documento()).toBe(antes);
    expect(document.activeElement).toBe(campo);
    expect(editor.selecionadoId()).toBe('retangulo');
    alca().dispatchEvent(ponteiro('pointerdown', 500));
    expect(document.activeElement).not.toBe(campo);
    window.dispatchEvent(ponteiro('pointerup', 500));
    campo.remove();
  });
});
