import { Component, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

export interface Aba {
  rotulo: string;
  rota: string;
}

@Component({
  selector: 'app-abas',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="abas">
      @for (aba of abas(); track aba.rota) {
        <a [routerLink]="aba.rota" routerLinkActive="ativo">{{ aba.rotulo }}</a>
      }
    </nav>
  `,
  styles: `
    .abas {
      display: flex;
      gap: 0.25rem;
      border-bottom: 1px solid var(--border);
      margin-bottom: 1rem;
      overflow-x: auto;
    }
    a {
      padding: 0.625rem 0.875rem;
      color: var(--text-2);
      font-size: var(--fs-sm);
      font-weight: 500;
      border-bottom: 2px solid transparent;
      white-space: nowrap;
    }
    a.ativo {
      color: var(--brand-primary-strong);
      border-color: var(--brand-primary-strong);
    }
  `,
})
export class AbasComponent {
  readonly abas = input.required<Aba[]>();
}
