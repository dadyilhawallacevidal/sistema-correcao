import { Component, input, output } from '@angular/core';
import { PercentualPipe } from '@shared/pipes/formato.pipes';
import { QuestaoRevisao } from '../leitura.geometria';
import { textoResposta } from '../leitura.textos';

/** Todas as respostas lidas; o gabarito nunca chega à revisão. */
@Component({
  selector: 'app-respostas-cartao',
  imports: [PercentualPipe],
  template: `
    <div class="card">
      <div class="card-head">
        <h3>Respostas lidas · {{ questoes().length }} questões</h3>
        <small>gabarito oculto ao revisor</small>
      </div>
      <div class="card-body grade">
        @for (q of questoes(); track q.numero) {
          <button
            type="button"
            [class.duvida]="q.pendente"
            [class.atual]="q.numero === selecionada()"
            [attr.aria-current]="q.numero === selecionada() ? 'true' : null"
            [attr.data-questao]="q.numero"
            (click)="selecionar.emit(q.numero)"
          >
            <span class="q">{{ q.numero }}</span>
            <span class="letras">
              @for (m of q.marcas; track m.letra) {
                <i [class.marcada]="m.marcada" [class.fraca]="m.duvidosa" [class.rasura]="m.rasura">{{ m.letra }}</i>
              }
            </span>
            <span class="resposta">{{ texto(q) }}</span>
            <small title="Preenchimento da bolha mais marcada">{{ maior(q) | percentual }}</small>
          </button>
        }
      </div>
    </div>
  `,
  styles: `
    .grade {
      display: grid;
      grid-template-columns: repeat(auto-fill, minmax(190px, 1fr));
      gap: 0.25rem;
      max-height: 24rem;
      overflow-y: auto;
    }
    button {
      display: flex;
      align-items: center;
      gap: 0.4rem;
      padding: 0.25rem 0.4rem;
      border: 1px solid transparent;
      border-radius: var(--radius-sm);
      background: none;
      font: inherit;
      font-size: var(--fs-xs);
      cursor: pointer;
    }
    .duvida {
      background: var(--warning-bg);
      border-color: var(--warning-border);
    }
    .atual {
      border-color: var(--brand-primary-strong);
    }
    .q {
      min-width: 1.4rem;
      font-variant-numeric: tabular-nums;
    }
    .letras {
      display: flex;
      gap: 2px;
    }
    i {
      font-style: normal;
      width: 1.1rem;
      height: 1.1rem;
      border-radius: 50%;
      border: 1px solid var(--border-strong);
      display: grid;
      place-items: center;
      font-size: 0.65rem;
    }
    i.marcada {
      background: var(--text);
      color: var(--surface);
    }
    i.fraca {
      background: var(--warning);
      color: var(--surface);
    }
    i.rasura {
      background: var(--danger);
      color: var(--surface);
    }
    .resposta {
      flex: 1;
      text-align: left;
      font-weight: 600;
    }
  `,
})
export class RespostasCartaoComponent {
  readonly questoes = input.required<QuestaoRevisao[]>();
  readonly selecionada = input<number | null>(null);
  readonly selecionar = output<number>();

  protected texto(q: QuestaoRevisao): string {
    return textoResposta(q.resposta, q.letra);
  }

  protected maior(q: QuestaoRevisao): number {
    return Math.max(0, ...q.marcas.map((m) => m.preenchimento));
  }
}
