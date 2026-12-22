import { Component, computed, input } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';

export interface Aba {
  rotulo: string;
  rota: string;
  /** Abas que só diferem na query (ex.: `{ tipo: 'Duplicado' }`). */
  query?: Record<string, string>;
  contador?: number;
}

@Component({
  selector: 'app-abas',
  imports: [RouterLink, RouterLinkActive],
  template: `
    <nav class="abas">
      @for (aba of abas(); track aba.rotulo) {
        <a
          [routerLink]="aba.rota"
          [queryParams]="aba.query"
          routerLinkActive="ativo"
          [routerLinkActiveOptions]="{ exact: comQuery() }"
          >{{ aba.rotulo }}
          @if (aba.contador !== undefined) {
            <span class="pill pill-neutral">{{ aba.contador }}</span>
          }
        </a>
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
  protected readonly comQuery = computed(() => this.abas().some((a) => a.query));
}
