import {
  Component,
  DestroyRef,
  ElementRef,
  computed,
  effect,
  inject,
  input,
  output,
  signal,
  viewChild,
} from '@angular/core';

export interface Marcacao {
  id: string;
  /** Pixels no espaço de `larguraReferencia` (padrão: o da própria imagem). */
  x: number;
  y: number;
  largura: number;
  altura: number;
  tipo?: 'destaque' | 'duvida' | 'perigo' | 'info';
  rotulo?: string;
}

export const ZOOM_MINIMO = 0.05;
export const ZOOM_MAXIMO = 8;
const PASSO = 1.25;
/** Movimento menor que isto é clique, não arrasto. */
const FOLGA = 4;

/** Imagem com zoom, arrasto e retângulos sobrepostos (revisão OMR, prévia de layout). */
@Component({
  selector: 'app-visualizador-imagem',
  template: `
    <div class="barra row">
      <button
        type="button"
        class="btn btn-sm btn-secondary"
        aria-label="Reduzir"
        (click)="reduzir()"
      >
        −
      </button>
      <span data-teste="zoom">{{ porcentagem() }}%</span>
      <button
        type="button"
        class="btn btn-sm btn-secondary"
        aria-label="Ampliar"
        (click)="ampliar()"
      >
        +
      </button>
      <button type="button" class="btn btn-sm btn-secondary" (click)="ajustar()">Ajustar</button>
      <button type="button" class="btn btn-sm btn-secondary" (click)="zoomPara(1)">100%</button>
      <ng-content />
    </div>
    <div
      #area
      class="area"
      tabindex="0"
      role="group"
      [attr.aria-label]="descricao() + ' (setas movem, + e - aproximam, 0 ajusta)'"
      [class.arrastando]="arrastando()"
      [style.height]="altura()"
      (wheel)="rolar($event)"
      (pointerdown)="pegar($event)"
      (pointermove)="mover($event)"
      (pointerup)="soltar()"
      (pointercancel)="soltar()"
      (keydown)="teclar($event)"
    >
      @if (endereco(); as src) {
        <div class="conteudo" [style.transform]="transformacao()">
          <img [src]="src" [alt]="descricao()" draggable="false" (load)="carregou($event)" />
          @if (natural(); as n) {
            <svg [attr.width]="n.largura" [attr.height]="n.altura" [attr.viewBox]="caixa()">
              @for (m of marcacoes(); track m.id) {
                <rect
                  [attr.x]="m.x"
                  [attr.y]="m.y"
                  [attr.width]="m.largura"
                  [attr.height]="m.altura"
                  [attr.data-id]="m.id"
                  [class]="m.tipo ?? 'destaque'"
                  [class.focada]="m.id === foco()"
                  (click)="clicar(m.id)"
                >
                  @if (m.rotulo) {
                    <title>{{ m.rotulo }}</title>
                  }
                </rect>
              }
            </svg>
          }
        </div>
      } @else {
        <p class="vazio">Sem imagem.</p>
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
    }
    .barra {
      margin-bottom: 0.5rem;
      font-size: var(--fs-sm);
    }
    .area {
      position: relative;
      overflow: hidden;
      background: var(--surface-subtle);
      border: 1px solid var(--border);
      border-radius: var(--radius-md);
      cursor: grab;
      touch-action: none;
    }
    .arrastando {
      cursor: grabbing;
    }
    .conteudo {
      position: absolute;
      top: 0;
      left: 0;
      transform-origin: 0 0;
    }
    img {
      display: block;
      max-width: none;
      user-select: none;
    }
    svg {
      position: absolute;
      top: 0;
      left: 0;
      overflow: visible;
    }
    rect {
      fill: color-mix(in srgb, var(--cor) 14%, transparent);
      stroke: var(--cor);
      stroke-width: 2;
      vector-effect: non-scaling-stroke;
      cursor: pointer;
    }
    .destaque {
      --cor: var(--brand-primary-strong);
    }
    .duvida {
      --cor: var(--warning);
    }
    .perigo {
      --cor: var(--danger);
    }
    .info {
      --cor: var(--info);
    }
    .focada {
      stroke-width: 4;
      fill: color-mix(in srgb, var(--cor) 28%, transparent);
    }
    .vazio {
      padding: 2rem;
      text-align: center;
      color: var(--text-2);
    }
  `,
})
export class VisualizadorImagemComponent {
  /** `Blob` (baixado com autenticação) ou endereço já utilizável (`data:`/`blob:`). */
  readonly imagem = input.required<Blob | string | null>();
  readonly marcacoes = input<Marcacao[]>([]);
  /** Largura do espaço de coordenadas das marcações (ex.: 2480 do master numa prévia de 1240). */
  readonly larguraReferencia = input<number>();
  /** Id da marcação a centralizar. */
  readonly foco = input<string | null>(null);
  readonly descricao = input('Imagem do cartão');
  readonly altura = input('70vh');
  readonly marcacaoClicada = output<string>();

  readonly zoom = signal(1);
  readonly deslocamento = signal({ x: 0, y: 0 });
  protected readonly natural = signal<{ largura: number; altura: number } | null>(null);
  protected readonly endereco = signal<string | null>(null);
  protected readonly arrastando = signal(false);
  protected readonly porcentagem = computed(() => Math.round(this.zoom() * 100));
  protected readonly transformacao = computed(() => {
    const d = this.deslocamento();
    return `translate(${d.x}px, ${d.y}px) scale(${this.zoom()})`;
  });
  private readonly escalaReferencia = computed(() => {
    const n = this.natural();
    const referencia = this.larguraReferencia();
    return n && referencia ? n.largura / referencia : 1;
  });
  protected readonly caixa = computed(() => {
    const n = this.natural();
    const escala = this.escalaReferencia();
    return n ? `0 0 ${n.largura / escala} ${n.altura / escala}` : null;
  });

  private readonly area = viewChild.required<ElementRef<HTMLElement>>('area');
  private inicio: { x: number; y: number; dx: number; dy: number } | null = null;
  private arrastou = false;

  constructor() {
    const destruir = inject(DestroyRef);
    let criado: string | null = null;
    const liberar = () => {
      if (criado) URL.revokeObjectURL(criado);
      criado = null;
    };
    effect(() => {
      const imagem = this.imagem();
      liberar();
      if (imagem instanceof Blob) criado = URL.createObjectURL(imagem);
      this.natural.set(null);
      this.endereco.set(criado ?? (imagem as string | null));
    });
    destruir.onDestroy(liberar);
    effect(() => {
      if (this.foco() && this.natural()) this.centralizar(this.foco()!);
    });
  }

  ampliar(): void {
    this.zoomPara(this.zoom() * PASSO);
  }

  reduzir(): void {
    this.zoomPara(this.zoom() / PASSO);
  }

  /** Mantém parado o ponto (`px`, `py`) da área; sem ponto, o centro. */
  zoomPara(valor: number, px?: number, py?: number): void {
    const novo = Math.min(ZOOM_MAXIMO, Math.max(ZOOM_MINIMO, valor));
    const elemento = this.area().nativeElement;
    const x = px ?? elemento.clientWidth / 2;
    const y = py ?? elemento.clientHeight / 2;
    const fator = novo / this.zoom();
    this.deslocamento.update((d) => ({ x: x - (x - d.x) * fator, y: y - (y - d.y) * fator }));
    this.zoom.set(novo);
  }

  /** Encaixa a largura da imagem na área. */
  ajustar(): void {
    const n = this.natural();
    const largura = this.area().nativeElement.clientWidth;
    this.zoom.set(
      n && largura ? Math.min(ZOOM_MAXIMO, Math.max(ZOOM_MINIMO, largura / n.largura)) : 1,
    );
    this.deslocamento.set({ x: 0, y: 0 });
  }

  centralizar(id: string): void {
    const marcacao = this.marcacoes().find((m) => m.id === id);
    if (!marcacao) return;
    const elemento = this.area().nativeElement;
    const escala = this.escalaReferencia() * this.zoom();
    this.deslocamento.set({
      x: elemento.clientWidth / 2 - (marcacao.x + marcacao.largura / 2) * escala,
      y: elemento.clientHeight / 2 - (marcacao.y + marcacao.altura / 2) * escala,
    });
  }

  protected carregou(evento: Event): void {
    const imagem = evento.target as HTMLImageElement;
    this.natural.set({ largura: imagem.naturalWidth, altura: imagem.naturalHeight });
    this.ajustar();
  }

  protected rolar(evento: WheelEvent): void {
    evento.preventDefault();
    const retangulo = this.area().nativeElement.getBoundingClientRect();
    this.zoomPara(
      this.zoom() * (evento.deltaY < 0 ? PASSO : 1 / PASSO),
      evento.clientX - retangulo.left,
      evento.clientY - retangulo.top,
    );
  }

  protected pegar(evento: PointerEvent): void {
    if (evento.button !== 0) return;
    const d = this.deslocamento();
    this.inicio = { x: evento.clientX, y: evento.clientY, dx: d.x, dy: d.y };
    this.arrastou = false;
  }

  protected mover(evento: PointerEvent): void {
    if (!this.inicio) return;
    const x = evento.clientX - this.inicio.x;
    const y = evento.clientY - this.inicio.y;
    if (!this.arrastou && Math.hypot(x, y) < FOLGA) return;
    if (!this.arrastou) {
      // Só captura quando é arrasto: capturar no toque roubaria o clique do retângulo.
      this.area().nativeElement.setPointerCapture?.(evento.pointerId);
      this.arrastou = true;
      this.arrastando.set(true);
    }
    this.deslocamento.set({ x: this.inicio.dx + x, y: this.inicio.dy + y });
  }

  protected soltar(): void {
    this.inicio = null;
    this.arrastando.set(false);
  }

  protected clicar(id: string): void {
    if (!this.arrastou) this.marcacaoClicada.emit(id);
  }

  protected teclar(evento: KeyboardEvent): void {
    if (evento.ctrlKey || evento.metaKey || evento.altKey) return;
    const mover = (x: number, y: number) =>
      this.deslocamento.update((d) => ({ x: d.x + x, y: d.y + y }));
    const acoes: Record<string, () => void> = {
      '+': () => this.ampliar(),
      '=': () => this.ampliar(),
      '-': () => this.reduzir(),
      '0': () => this.ajustar(),
      ArrowLeft: () => mover(40, 0),
      ArrowRight: () => mover(-40, 0),
      ArrowUp: () => mover(0, 40),
      ArrowDown: () => mover(0, -40),
    };
    const acao = acoes[evento.key];
    if (!acao) return;
    evento.preventDefault();
    acao();
  }
}
