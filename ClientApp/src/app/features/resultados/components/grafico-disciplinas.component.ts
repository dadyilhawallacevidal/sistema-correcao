import { Component, computed, input } from '@angular/core';
import { formatarNota } from '@shared/utils/formatar';

export interface NotaDisciplina {
  disciplina: string;
  /** 0 a 10. */
  valor: number | null;
  detalhe?: string;
}

/** Barras horizontais de nota por disciplina, com o valor escrito ao lado. */
@Component({
  selector: 'app-grafico-disciplinas',
  template: `
    <figure class="card">
      <figcaption class="card-head">
        <h3>{{ titulo() }}</h3>
        <small>0 a 10</small>
      </figcaption>
      <ul class="card-body">
        @for (item of itens(); track item.disciplina) {
          <li [title]="item.descricao">
            <span class="nome">{{ item.disciplina }}</span>
            <strong>{{ item.texto }}</strong>
            <span class="trilho" aria-hidden="true">
              <span class="barra" [style.width.%]="item.largura"></span>
            </span>
            @if (item.detalhe) {
              <small>{{ item.detalhe }}</small>
            }
          </li>
        } @empty {
          <li><small>Sem alunos corrigidos.</small></li>
        }
      </ul>
    </figure>
  `,
  styles: `
    figure {
      margin: 0;
      height: 100%;
    }
    ul {
      display: flex;
      flex-direction: column;
      gap: 0.875rem;
      margin: 0;
      list-style: none;
    }
    li {
      display: grid;
      grid-template-columns: 1fr auto;
      gap: 0.25rem 0.75rem;
    }
    strong {
      font-variant-numeric: tabular-nums;
    }
    .trilho,
    li > small {
      grid-column: 1 / -1;
    }
    .trilho {
      height: 10px;
      background: var(--surface-subtle);
    }
    .barra {
      display: block;
      height: 100%;
      background: var(--brand-primary-strong);
      border-radius: 0 4px 4px 0;
    }
  `,
})
export class GraficoDisciplinasComponent {
  readonly disciplinas = input.required<NotaDisciplina[]>();
  readonly titulo = input('Média por disciplina');

  protected readonly itens = computed(() =>
    this.disciplinas().map((d) => ({
      ...d,
      texto: formatarNota(d.valor),
      largura: Math.min(100, Math.max(0, (d.valor ?? 0) * 10)),
      descricao: `${d.disciplina}: ${formatarNota(d.valor)}`,
    })),
  );
}
