import { Component, computed, input } from '@angular/core';
import { Distribuicao, FAIXAS_DISTRIBUICAO } from '../models/resultados.model';

/** Alunos corrigidos por faixa de nota (0 a 10). Os valores ficam sobre as barras. */
@Component({
  selector: 'app-grafico-distribuicao',
  template: `
    <figure class="card">
      <figcaption class="card-head">
        <h3>Distribuição de notas</h3>
        <small>alunos por faixa, de 0 a 10</small>
      </figcaption>
      <ul class="card-body">
        @for (faixa of faixas(); track faixa.rotulo) {
          <li [title]="faixa.descricao" [attr.aria-label]="faixa.descricao">
            <div class="area">
              <span class="valor">{{ faixa.total }}</span>
              <span class="barra" [style.height.%]="faixa.altura"></span>
            </div>
            <span class="rotulo">{{ faixa.rotulo }}</span>
          </li>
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
      gap: 2px;
      margin: 0;
      list-style: none;
    }
    li {
      flex: 1;
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.375rem;
    }
    .area {
      height: 160px;
      width: 100%;
      display: flex;
      flex-direction: column;
      justify-content: flex-end;
      align-items: center;
      border-bottom: 1px solid var(--border-strong);
    }
    .barra {
      width: min(48px, 80%);
      max-height: calc(100% - 1.5rem);
      background: var(--brand-primary-strong);
      border-radius: 4px 4px 0 0;
    }
    li:hover .barra {
      filter: brightness(1.2);
    }
    .valor {
      font-size: var(--fs-sm);
      font-variant-numeric: tabular-nums;
    }
    .rotulo {
      font-size: var(--fs-xs);
      color: var(--text-2);
    }
  `,
})
export class GraficoDistribuicaoComponent {
  readonly distribuicao = input.required<Distribuicao>();

  protected readonly faixas = computed(() => {
    const maior = Math.max(1, ...this.distribuicao());
    return this.distribuicao().map((total, i) => ({
      rotulo: FAIXAS_DISTRIBUICAO[i],
      total,
      altura: (total / maior) * 100,
      descricao: `Notas de ${FAIXAS_DISTRIBUICAO[i]}: ${total} ${total === 1 ? 'aluno' : 'alunos'}`,
    }));
  });
}
