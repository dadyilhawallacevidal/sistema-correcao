import { Component, computed, input } from '@angular/core';

/** `valor` de 0 a 100; `null` = andamento sem medida. */
@Component({
  selector: 'app-barra-progresso',
  template: `
    <div
      class="trilho"
      role="progressbar"
      [attr.aria-label]="rotulo()"
      aria-valuemin="0"
      aria-valuemax="100"
      [attr.aria-valuenow]="percentual()"
    >
      <div
        class="preenchido"
        [class.indefinido]="percentual() === null"
        [class.sucesso]="tom() === 'success'"
        [class.perigo]="tom() === 'danger'"
        [style.width.%]="percentual() ?? 35"
      ></div>
    </div>
  `,
  styles: `
    :host {
      display: block;
    }
    .trilho {
      height: 8px;
      border-radius: var(--radius-pill);
      background: var(--brand-tint);
      overflow: hidden;
    }
    .preenchido {
      height: 100%;
      background: var(--brand-primary-strong);
      transition: width 0.3s;
    }
    .sucesso {
      background: var(--success);
    }
    .perigo {
      background: var(--danger);
    }
    .indefinido {
      animation: deslizar 1.2s ease-in-out infinite alternate;
    }
    @keyframes deslizar {
      from {
        margin-left: 0;
      }
      to {
        margin-left: 65%;
      }
    }
  `,
})
export class BarraProgressoComponent {
  readonly valor = input.required<number | null>();
  readonly rotulo = input('Progresso');
  readonly tom = input<'brand' | 'success' | 'danger'>('brand');

  protected readonly percentual = computed(() => {
    const v = this.valor();
    return v === null ? null : Math.round(Math.min(100, Math.max(0, v)));
  });
}
