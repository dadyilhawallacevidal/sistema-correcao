import { Component, computed, input } from '@angular/core';
import { ALTURA_PAGINA, LARGURA_PAGINA, PONTOS_POR_MM } from '../../utils/geometria';

interface Marca {
  posicao: number;
  maior: boolean;
  rotulo: string;
}

/** Régua em mm, na mesma escala da página. */
@Component({
  selector: 'app-regua',
  template: `
    <svg [attr.width]="largura()" [attr.height]="altura()" aria-hidden="true">
      @for (m of marcas(); track m.posicao) {
        @if (eixo() === 'x') {
          <line [attr.x1]="m.posicao" [attr.x2]="m.posicao" y1="100%" [attr.y2]="m.maior ? '45%' : '70%'" />
          @if (m.rotulo) {
            <text [attr.x]="m.posicao + 2" y="40%">{{ m.rotulo }}</text>
          }
        } @else {
          <line x1="100%" [attr.x2]="m.maior ? '45%' : '70%'" [attr.y1]="m.posicao" [attr.y2]="m.posicao" />
          @if (m.rotulo) {
            <text x="1" [attr.y]="m.posicao - 2">{{ m.rotulo }}</text>
          }
        }
      }
    </svg>
  `,
  styles: `
    :host {
      display: block;
      background: var(--surface-subtle);
    }
    svg {
      display: block;
    }
    line {
      stroke: var(--editor-guia);
    }
    text {
      font-size: 9px;
      fill: var(--text-2);
    }
  `,
})
export class ReguaComponent {
  readonly eixo = input.required<'x' | 'y'>();
  /** Pixels de tela por ponto do master. */
  readonly escala = input.required<number>();

  private readonly pontos = computed(() => (this.eixo() === 'x' ? LARGURA_PAGINA : ALTURA_PAGINA));
  protected readonly largura = computed(() =>
    this.eixo() === 'x' ? this.pontos() * this.escala() : '100%',
  );
  protected readonly altura = computed(() =>
    this.eixo() === 'y' ? this.pontos() * this.escala() : '100%',
  );

  /** Traço a cada 5 mm; número a cada 10 mm (20 mm quando apertado). */
  readonly marcas = computed<Marca[]>(() => {
    const mm = this.pontos() / PONTOS_POR_MM;
    const passoDoRotulo = 10 * PONTOS_POR_MM * this.escala() < 20 ? 20 : 10;
    return Array.from({ length: Math.floor(mm / 5) + 1 }, (_, i) => {
      const valor = i * 5;
      return {
        posicao: valor * PONTOS_POR_MM * this.escala(),
        maior: valor % 10 === 0,
        rotulo: valor % passoDoRotulo === 0 ? String(valor) : '',
      };
    });
  });
}
