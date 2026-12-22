import { Component, computed, input, signal } from '@angular/core';
import { formatarPercentual } from '@shared/utils/formatar';
import { QuestaoResumo } from '../models/resultados.model';

/** Percentual de acerto de cada questão, com leitura no hover/foco e tabela. */
@Component({
  selector: 'app-grafico-questoes',
  template: `
    <figure class="card">
      <figcaption class="card-head">
        <h3>Acerto por questão</h3>
        <small aria-live="polite">{{ leitura() }}</small>
      </figcaption>
      <div class="card-body">
        <div class="rolagem">
          <div class="eixo" aria-hidden="true">
            <span>100%</span><span>50%</span><span>0%</span>
          </div>
          <ul (mouseleave)="ativa.set(null)">
            @for (q of barras(); track q.numero) {
              <li
                tabindex="0"
                [attr.aria-label]="q.descricao"
                (mouseenter)="ativa.set(q.numero)"
                (focus)="ativa.set(q.numero)"
                (blur)="ativa.set(null)"
              >
                <span class="area">
                  <span
                    class="barra"
                    [class.anulada]="q.anulada"
                    [style.height.%]="q.altura"
                  ></span>
                </span>
                <span class="numero" aria-hidden="true">{{ q.numero }}</span>
              </li>
            }
          </ul>
        </div>
        @if (temAnulada()) {
          <small
            ><i class="amostra" aria-hidden="true"></i> Questão anulada (pontua para todos)</small
          >
        }
        <details>
          <summary>Ver como tabela</summary>
          <div class="table-wrap">
            <table class="tbl">
              <thead>
                <tr>
                  <th>Questão</th>
                  <th>Disciplina</th>
                  <th>Gabarito</th>
                  <th class="num">Acertos</th>
                  <th class="num">Erros</th>
                  <th class="num">Brancos</th>
                  <th class="num">Rasuras</th>
                  <th class="num">Percentual</th>
                </tr>
              </thead>
              <tbody>
                @for (q of barras(); track q.numero) {
                  <tr>
                    <td>{{ q.numero }}{{ q.anulada ? ' (anulada)' : '' }}</td>
                    <td>{{ q.disciplina }}</td>
                    <td>{{ q.gabarito }}</td>
                    <td class="num">{{ q.acertos }} de {{ q.total }}</td>
                    <td class="num">{{ q.erros }}</td>
                    <td class="num">{{ q.brancos }}</td>
                    <td class="num">{{ q.rasuras }}</td>
                    <td class="num">{{ q.percentual }}</td>
                  </tr>
                }
              </tbody>
            </table>
          </div>
        </details>
      </div>
    </figure>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 1rem;
    }
    figure {
      margin: 0;
    }
    .rolagem {
      display: flex;
      gap: 0.5rem;
      overflow-x: auto;
    }
    .eixo {
      display: flex;
      flex-direction: column;
      justify-content: space-between;
      height: 140px;
      font-size: var(--fs-xs);
      color: var(--text-2);
      text-align: right;
    }
    ul {
      flex: 1;
      display: flex;
      gap: 2px;
      margin: 0;
      padding: 0;
      list-style: none;
    }
    li {
      flex: 1;
      min-width: 12px;
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.25rem;
    }
    li:hover,
    li:focus-visible {
      background: var(--brand-tint);
    }
    .area {
      height: 140px;
      width: 100%;
      display: flex;
      align-items: flex-end;
      justify-content: center;
      border-bottom: 1px solid var(--border-strong);
    }
    .barra {
      width: min(16px, 100%);
      background: var(--brand-primary-strong);
      border-radius: 4px 4px 0 0;
    }
    .anulada,
    .amostra {
      background: repeating-linear-gradient(45deg, var(--text-3) 0 3px, var(--surface) 3px 5px);
    }
    .amostra {
      display: inline-block;
      width: 12px;
      height: 12px;
    }
    .numero {
      font-size: 0.625rem;
      color: var(--text-2);
    }
    summary {
      cursor: pointer;
      margin-top: 0.75rem;
      font-size: var(--fs-sm);
    }
  `,
})
export class GraficoQuestoesComponent {
  readonly questoes = input.required<QuestaoResumo[]>();

  protected readonly ativa = signal<number | null>(null);
  protected readonly barras = computed(() =>
    this.questoes().map((q) => {
      const total = q.acertos + q.erros + q.brancos + q.rasuras;
      const percentual = formatarPercentual(
        q.percentualAcerto === null ? null : q.percentualAcerto / 100,
      );
      const gabarito = q.gabarito ?? '—';
      return {
        ...q,
        gabarito,
        total,
        percentual,
        altura: q.percentualAcerto ?? 0,
        descricao: `Questão ${q.numero} · ${q.disciplina} · gabarito ${gabarito} · ${percentual} (${q.acertos} de ${total})${q.anulada ? ' · anulada' : ''}`,
      };
    }),
  );
  protected readonly temAnulada = computed(() => this.questoes().some((q) => q.anulada));
  protected readonly leitura = computed(
    () =>
      this.barras().find((q) => q.numero === this.ativa())?.descricao ??
      'Passe o cursor sobre uma barra.',
  );
}
