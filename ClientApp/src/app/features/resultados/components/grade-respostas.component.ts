import { Component, computed, input } from '@angular/core';
import { QuestaoResultado } from '../models/resultados.model';
import { CLASSES } from '../resultados.rotulos';

/** Visão rápida do cartão: resposta por questão, com símbolo além da cor. */
@Component({
  selector: 'app-grade-respostas',
  template: `
    <ul class="legenda">
      @for (c of legenda; track c.rotulo) {
        <li>
          <span class="pill pill-{{ c.tom }}">{{ c.simbolo }}</span> {{ c.rotulo }}
        </li>
      }
      <li><span class="revisada amostra"></span> Revisada</li>
    </ul>
    <ol class="grade">
      @for (q of celulas(); track q.numero) {
        <li
          class="pill pill-{{ q.tom }}"
          [class.revisada]="q.revisada"
          [title]="q.descricao"
          [attr.aria-label]="q.descricao"
        >
          <small aria-hidden="true">{{ q.numero }}</small>
          <b aria-hidden="true">{{ q.resposta ?? '–' }}</b>
          <span aria-hidden="true">{{ q.simbolo }}</span>
        </li>
      }
    </ol>
  `,
  styles: `
    ul,
    ol {
      display: flex;
      flex-wrap: wrap;
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .legenda {
      gap: 0.75rem;
      font-size: var(--fs-xs);
      color: var(--text-2);
      margin-bottom: 0.75rem;
    }
    .grade {
      gap: 0.3rem;
    }
    .grade li {
      flex-direction: column;
      gap: 0;
      width: 40px;
      padding: 0.25rem 0;
      border-radius: var(--radius-xs);
    }
    .grade small {
      font-size: 0.625rem;
      color: inherit;
    }
    .revisada {
      outline: 2px solid var(--brand-accent);
      outline-offset: 1px;
    }
    .amostra {
      display: inline-block;
      width: 12px;
      height: 12px;
      border-radius: 3px;
    }
  `,
})
export class GradeRespostasComponent {
  readonly questoes = input.required<QuestaoResultado[]>();

  protected readonly legenda = Object.values(CLASSES);
  protected readonly celulas = computed(() =>
    this.questoes().map((q) => {
      const classe = CLASSES[q.classe];
      return {
        ...q,
        tom: classe.tom,
        simbolo: classe.simbolo,
        descricao: `Questão ${q.numero}: ${classe.rotulo}, resposta ${q.resposta ?? 'nenhuma'}, gabarito ${q.gabarito}${q.revisada ? ', revisada' : ''}`,
      };
    }),
  );
}
