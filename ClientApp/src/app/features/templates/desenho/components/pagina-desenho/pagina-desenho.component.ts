import { CdkDrag, CdkDragEnd } from '@angular/cdk/drag-drop';
import { Component, DestroyRef, ElementRef, computed, inject, input, signal, viewChild } from '@angular/core';
import { EditorDesenho, Alca } from '../../estado/editor-desenho';
import { ImagensDoEditor } from '../../estado/imagens-do-editor';
import { ItemDaPaleta, nomeDoElemento } from '../../utils/elementos';
import {
  ALTURA_PAGINA,
  Caixa,
  LARGURA_PAGINA,
  caixaDaMarca,
  caixaDoElemento,
  limpeza,
} from '../../utils/geometria';
import { primitivas } from '../../utils/primitivas';
import { Elemento } from '../../../models/desenho.model';
import { ReguaComponent } from './regua.component';

/** Largura de uma A4 (210 mm) a 96 dpi: o 100% do zoom. */
export const LARGURA_A_100 = 794;
/** Movimento menor que isto (px de tela) é um clique, não um arraste. */
const ARRASTE_MINIMO = 4;

export interface Ponto {
  x: number;
  y: number;
}

interface Manipulador {
  alca: Alca;
  x: number;
  y: number;
}

/** Alças de cada tipo: caixas têm as oito; a linha, as pontas; os grupos de bolhas, o canto. */
function alcasDe(e: Elemento, c: Caixa): Manipulador[] {
  const xs = { w: c.x, m: c.x + c.largura / 2, e: c.x + c.largura };
  const ys = { n: c.y, m: c.y + c.altura / 2, s: c.y + c.altura };
  const todas: Manipulador[] = [
    { alca: 'nw', x: xs.w, y: ys.n },
    { alca: 'n', x: xs.m, y: ys.n },
    { alca: 'ne', x: xs.e, y: ys.n },
    { alca: 'e', x: xs.e, y: ys.m },
    { alca: 'se', x: xs.e, y: ys.s },
    { alca: 's', x: xs.m, y: ys.s },
    { alca: 'sw', x: xs.w, y: ys.s },
    { alca: 'w', x: xs.w, y: ys.m },
  ];
  switch (e.tipo) {
    case 'Linha': {
      const pontas: Alca[] = e.orientacao === 'horizontal' ? ['w', 'e'] : ['n', 's'];
      return todas.filter((m) => pontas.includes(m.alca));
    }
    case 'GradeDeQuestoes':
    case 'QuadroDeFlags':
    case 'CodigoDeficiencia':
      return todas.filter((m) => m.alca === 'se');
    case 'Imagem':
      return todas;
    default:
      return todas;
  }
}

/** A página do cartão em SVG (2480 × 3508), com régua, zoom, arraste e alças. */
@Component({
  selector: 'app-pagina-desenho',
  imports: [CdkDrag, ReguaComponent],
  templateUrl: './pagina-desenho.component.html',
  styleUrl: './pagina-desenho.component.scss',
})
export class PaginaDesenhoComponent {
  /** Elementos com problema no último rascunho salvo. */
  readonly destacados = input<ReadonlySet<string>>(new Set<string>());

  protected readonly editor = inject(EditorDesenho);
  private readonly imagens = inject(ImagensDoEditor, { optional: true });
  /** `blob:` por imagem; sem a entrada, a página mostra o lugar dela. */
  protected readonly urls = computed<Record<string, string>>(() => this.imagens?.urls() ?? {});

  /** O que fica sob os componentes: fundo, marca d'água e a limpeza sob as bolhas e o QR. */
  protected readonly camada = computed(() => {
    const documento = this.editor.documento();
    const { fundo, marcaDagua } = documento.pagina;
    const imagem = marcaDagua && this.imagens?.imagem(marcaDagua.imagemId);
    let marca = null;
    if (marcaDagua && imagem) {
      const c = caixaDaMarca(marcaDagua, documento.pagina, imagem);
      marca = {
        ...c,
        href: this.urls()[marcaDagua.imagemId],
        opacidade: marcaDagua.opacidade,
        giro: `rotate(${marcaDagua.rotacao} ${c.x + c.largura / 2} ${c.y + c.altura / 2})`,
      };
    }
    return {
      cor: fundo?.tipo === 'cor' ? fundo.cor : null,
      fundo:
        fundo?.tipo === 'imagem' && fundo.imagemId
          ? { href: this.urls()[fundo.imagemId], opacidade: fundo.opacidade ?? 0.3 }
          : null,
      marca,
      ...limpeza(documento, this.editor.perfil()),
    };
  });
  private readonly mesa = viewChild.required<ElementRef<HTMLElement>>('mesa');
  private readonly pagina = viewChild.required<ElementRef<SVGSVGElement>>('pagina');

  protected readonly arrastando = signal<string | null>(null);
  private soltarAlca: (() => void) | null = null;

  /** Pixels de tela por ponto do master. */
  readonly escala = computed(() => (LARGURA_A_100 * this.editor.zoom()) / 100 / LARGURA_PAGINA);
  protected readonly largura = computed(() => LARGURA_PAGINA * this.escala());
  protected readonly altura = computed(() => ALTURA_PAGINA * this.escala());

  protected readonly elementos = computed(() => {
    const { elementos, bolha } = this.editor.documento();
    const perfil = this.editor.perfil();
    return elementos.map((e) => ({
      elemento: e,
      nome: nomeDoElemento(e),
      // Moldura sem preenchimento: o miolo não a seleciona nem a arrasta, só o contorno.
      vazado: e.tipo === 'Retangulo' && e.preenchimento === 'nenhum',
      caixa: caixaDoElemento(e, bolha, perfil),
      ...primitivas(e, bolha, perfil),
    }));
  });

  protected readonly selecao = computed(() => {
    const e = this.editor.selecionado();
    if (!e || this.arrastando()) return null;
    const caixa = caixaDoElemento(e, this.editor.documento().bolha, this.editor.perfil());
    return {
      caixa,
      alcas: this.editor.somenteLeitura() ? [] : alcasDe(e, caixa),
      /** 9 px de tela, em pontos. */
      lado: 9 / this.escala(),
    };
  });

  constructor() {
    inject(DestroyRef).onDestroy(() => this.soltarAlca?.());
  }

  /** Coordenadas do cliente (pointer) → pontos da página. */
  pontoNaPagina(clientX: number, clientY: number): Ponto {
    const r = this.pagina().nativeElement.getBoundingClientRect();
    const fator = r.width ? LARGURA_PAGINA / r.width : 1 / this.escala();
    return { x: (clientX - r.left) * fator, y: (clientY - r.top) * fator };
  }

  /** Soltura vinda da paleta; fora da área visível da página, nada acontece. */
  soltarDaPaleta(item: ItemDaPaleta, clientX: number, clientY: number): string | null {
    const area = this.mesa().nativeElement.getBoundingClientRect();
    const { x, y } = this.pontoNaPagina(clientX, clientY);
    const naArea =
      clientX >= area.left && clientX <= area.right && clientY >= area.top && clientY <= area.bottom;
    if (!naArea || x < 0 || y < 0 || x > LARGURA_PAGINA || y > ALTURA_PAGINA) return null;
    return this.editor.inserir(item, { x, y });
  }

  protected selecionar(id: string | null, evento: Event): void {
    evento.stopPropagation();
    this.confirmarDigitacao();
    this.editor.selecionar(id);
  }

  /** Sem `blur`: o foco fica no componente, para as setas e o Delete continuarem nele. */
  protected selecionarPeloTeclado(id: string, evento: Event): void {
    evento.preventDefault();
    this.editor.selecionar(id);
  }

  /** O CDK e as alças impedem o `blur` no mousedown: sem isto, o que se digitava se perderia. */
  private confirmarDigitacao(): void {
    (document.activeElement as HTMLElement | null)?.blur?.();
  }

  aoSoltar(id: string, evento: Pick<CdkDragEnd, 'distance'> & { source: { reset(): void } }): void {
    evento.source.reset();
    this.arrastando.set(null);
    const { x, y } = evento.distance;
    if (Math.hypot(x, y) * this.escala() >= ARRASTE_MINIMO) this.editor.mover(id, x, y);
  }

  protected iniciarAlca(alca: Alca, evento: PointerEvent): void {
    evento.stopPropagation();
    evento.preventDefault();
    if (evento.button !== 0) return;
    this.confirmarDigitacao();
    const id = this.editor.selecionadoId();
    if (!id) return;
    const inicio = this.pontoNaPagina(evento.clientX, evento.clientY);
    const mover = (m: PointerEvent) => {
      const p = this.pontoNaPagina(m.clientX, m.clientY);
      this.editor.redimensionarNoGesto(id, alca, p.x - inicio.x, p.y - inicio.y);
    };
    const fim = () => {
      window.removeEventListener('pointermove', mover);
      window.removeEventListener('pointerup', fim);
      window.removeEventListener('pointercancel', fim);
      this.soltarAlca = null;
      this.editor.concluirGesto();
    };
    window.addEventListener('pointermove', mover);
    window.addEventListener('pointerup', fim);
    window.addEventListener('pointercancel', fim);
    this.soltarAlca = fim;
  }
}
