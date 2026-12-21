import { Component, input } from '@angular/core';

@Component({
  selector: 'app-kpi',
  template: `
    <div class="card kpi" [class.destaque]="destaque()">
      <div class="rotulo">{{ rotulo() }}</div>
      <div class="valor" [class]="'valor ' + (tom() ?? '')">{{ valor() }}</div>
      <div class="delta">{{ detalhe() }}</div>
    </div>
  `,
  styles: `
    .kpi {
      padding: 1rem 1.25rem;
      display: flex;
      flex-direction: column;
      gap: 0.25rem;
      height: 100%;
    }
    .rotulo {
      color: var(--text-2);
      font-size: var(--fs-sm);
    }
    .valor {
      font-family: var(--font-ui);
      font-size: var(--fs-2xl);
      font-weight: 600;
      line-height: 1.1;
    }
    .warning {
      color: var(--warning);
    }
    .danger {
      color: var(--danger);
    }
    .delta {
      font-size: var(--fs-xs);
      color: var(--text-2);
    }
    .destaque {
      background: linear-gradient(135deg, var(--brand-primary), var(--brand-dark-soft));
      color: var(--on-brand);
      border: 0;
    }
    .destaque .rotulo,
    .destaque .delta {
      color: var(--on-brand-muted);
    }
  `,
})
export class KpiComponent {
  readonly rotulo = input.required<string>();
  readonly valor = input.required<string>();
  readonly detalhe = input('');
  readonly tom = input<'warning' | 'danger' | undefined>(undefined);
  readonly destaque = input(false);
}
