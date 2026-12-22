import { Component, computed, input } from '@angular/core';
import { formatarNota, formatarNumero } from '@shared/utils/formatar';
import { DisciplinaAluno } from '../models/resultados.model';
import { pontos } from '../resultados.rotulos';

@Component({
  selector: 'app-tabela-disciplinas',
  template: `
    <div class="table-wrap">
      <table class="tbl">
        <thead>
          <tr>
            <th>Disciplina</th>
            <th class="num">Nota</th>
            <th class="num">Acertos</th>
            <th class="num">Erros</th>
            <th class="num">Brancos</th>
            <th class="num">Rasuras</th>
            <th class="num">Anuladas</th>
            <th class="num">Pontos</th>
          </tr>
        </thead>
        <tbody>
          @for (d of linhas(); track d.disciplina) {
            <tr>
              <td>{{ d.disciplina }}</td>
              <td class="num">{{ d.textoNota }}</td>
              <td class="num">{{ numero(d.acertos) }}</td>
              <td class="num">{{ numero(d.erros) }}</td>
              <td class="num">{{ numero(d.brancos) }}</td>
              <td class="num">{{ numero(d.rasuras) }}</td>
              <td class="num">{{ numero(d.anuladas) }}</td>
              <td class="num">{{ d.textoPontos }}</td>
            </tr>
          }
        </tbody>
      </table>
    </div>
  `,
})
export class TabelaDisciplinasComponent {
  readonly disciplinas = input.required<DisciplinaAluno[]>();

  protected readonly numero = (v: number | undefined) => formatarNumero(v);
  protected readonly linhas = computed(() =>
    this.disciplinas().map((d) => ({
      ...d,
      textoNota: formatarNota(d.nota),
      textoPontos: `${pontos(d.pontos)} de ${pontos(d.pontosPossiveis)}`,
    })),
  );
}
