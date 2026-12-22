import { Component, computed, input } from '@angular/core';
import { QuestaoResultado } from '../models/resultados.model';
import { CLASSES, pontos } from '../resultados.rotulos';

/** Respostas × gabarito, questão a questão. */
@Component({
  selector: 'app-tabela-questoes',
  template: `
    <div class="table-wrap">
      <table class="tbl">
        <thead>
          <tr>
            <th class="num">Questão</th>
            <th>Disciplina</th>
            <th>Resposta</th>
            <th>Gabarito</th>
            <th>Correção</th>
            @if (comPeso()) {
              <th class="num">Peso</th>
            }
            <th class="num">Pontos</th>
          </tr>
        </thead>
        <tbody>
          @for (q of linhas(); track q.numero) {
            <tr>
              <td class="num">{{ q.numero }}</td>
              <td>{{ q.disciplina }}</td>
              <td>{{ q.textoResposta }}</td>
              <td>{{ q.gabarito }}</td>
              <td>
                <span class="pill pill-{{ q.tom }}">{{ q.rotulo }}</span>
                @if (q.revisada) {
                  <small> revisada</small>
                }
              </td>
              @if (comPeso()) {
                <td class="num">{{ q.textoPeso }}</td>
              }
              <td class="num">{{ q.textoPontos }}</td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class TabelaQuestoesComponent {
  readonly questoes = input.required<QuestaoResultado[]>();

  protected readonly comPeso = computed(() => this.questoes().some((q) => q.peso !== null));
  protected readonly linhas = computed(() =>
    this.questoes().map((q) => ({
      ...q,
      tom: CLASSES[q.classe].tom,
      rotulo: CLASSES[q.classe].rotulo,
      textoResposta:
        q.resposta ??
        (q.classe === 'Rasura' ? 'Múltipla' : q.classe === 'Branco' ? 'Em branco' : '—'),
      textoPeso: q.peso === null ? '—' : pontos(q.peso),
      textoPontos: pontos(q.pontos),
    })),
  );
}
