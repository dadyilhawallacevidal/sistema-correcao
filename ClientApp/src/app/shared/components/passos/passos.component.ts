import { Component, input } from '@angular/core';

/** Indicador de etapas de um fluxo longo; `atual` começa em 0. */
@Component({
  selector: 'app-passos',
  template: `
    <ol>
      @for (passo of passos(); track passo; let i = $index) {
        <li
          [class.feito]="i < atual()"
          [class.ativo]="i === atual()"
          [attr.aria-current]="i === atual() ? 'step' : null"
        >
          <span class="numero">{{ i + 1 }}</span> {{ passo }}
        </li>
      }
    </ol>
  `,
  styles: `
    ol {
      display: flex;
      gap: 1.25rem;
      flex-wrap: wrap;
      list-style: none;
      margin: 0 0 1rem;
      padding: 0;
      color: var(--text-2);
      font-size: var(--fs-sm);
    }
    li {
      display: flex;
      align-items: center;
      gap: 0.5rem;
    }
    .numero {
      display: grid;
      place-items: center;
      width: 24px;
      height: 24px;
      border-radius: 50%;
      border: 1px solid var(--border-strong);
      font-size: var(--fs-xs);
    }
    .ativo {
      color: var(--text);
      font-weight: 600;
    }
    .ativo .numero {
      background: var(--brand-primary-strong);
      border-color: var(--brand-primary-strong);
      color: var(--on-brand);
    }
    .feito .numero {
      background: var(--success-bg);
      border-color: var(--success-border);
      color: var(--success);
    }
  `,
})
export class PassosComponent {
  readonly passos = input.required<string[]>();
  readonly atual = input(0);
}
