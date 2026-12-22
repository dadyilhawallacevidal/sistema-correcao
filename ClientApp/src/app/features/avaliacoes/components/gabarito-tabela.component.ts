import { Component, input } from '@angular/core';
import { AbstractControl, ReactiveFormsModule } from '@angular/forms';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { mensagemErro } from '@shared/forms/erros';
import { ProvaForm, QuestaoForm } from '../forms/prova.form';

@Component({
  selector: 'app-gabarito-tabela',
  imports: [ReactiveFormsModule],
  template: `
    <div class="table-wrap" [formGroup]="form()">
      <table class="tbl">
        <thead>
          <tr>
            <th class="num">Q</th>
            <th>Gabarito</th>
            <th>Disciplina</th>
            <th>Assunto</th>
            <th>Peso</th>
            <th>Anulada</th>
          </tr>
        </thead>
        <tbody formArrayName="questoes">
          @for (questao of form().questoes; track questao; let i = $index) {
            <tr [formGroupName]="i" [class.anulada]="questao.controls.anulada.value">
              <td class="num mono">{{ i + 1 }}</td>
              <td class="curta">
                <select
                  formControlName="gabarito"
                  [attr.aria-label]="'Gabarito da questão ' + (i + 1)"
                  [attr.aria-invalid]="!!erro(questao.controls.gabarito)"
                >
                  <option [ngValue]="null">—</option>
                  @for (letra of form().letras; track letra) {
                    <option [ngValue]="letra">{{ letra }}</option>
                  }
                </select>
              </td>
              <td>
                <input
                  type="text"
                  formControlName="disciplina"
                  [attr.aria-label]="'Disciplina da questão ' + (i + 1)"
                  [attr.aria-invalid]="!!erro(questao.controls.disciplina)"
                />
              </td>
              <td>
                <input
                  type="text"
                  formControlName="assunto"
                  [attr.aria-label]="'Assunto da questão ' + (i + 1)"
                  [attr.aria-invalid]="!!erro(questao.controls.assunto)"
                />
              </td>
              <td class="curta">
                <input
                  type="number"
                  step="0.5"
                  formControlName="peso"
                  [attr.aria-label]="'Peso da questão ' + (i + 1)"
                  [attr.aria-invalid]="!!erro(questao.controls.peso)"
                />
              </td>
              <td>
                <input
                  type="checkbox"
                  formControlName="anulada"
                  [attr.aria-label]="'Anular a questão ' + (i + 1)"
                />
              </td>
            </tr>
            @if (errosDaLinha(questao); as mensagem) {
              <tr>
                <td></td>
                <td colspan="5">
                  <span class="erro">{{ mensagem }}</span>
                </td>
              </tr>
            }
          }
        </tbody>
      </table>
    </div>
  `,
  styles: `
    :host {
      display: block;
    }
    td {
      padding: 0.35rem 0.5rem;
    }
    .curta {
      width: 110px;
    }
    .anulada {
      background: var(--warning-bg);
    }
  `,
})
export class GabaritoTabelaComponent {
  readonly form = input.required<ProvaForm>();

  constructor() {
    acompanharFormulario(() => this.form());
  }

  protected erro(controle: AbstractControl): string {
    return mensagemErro(controle);
  }

  protected errosDaLinha(questao: QuestaoForm): string {
    const c = questao.controls;
    return (
      [
        ['Gabarito', c.gabarito],
        ['Disciplina', c.disciplina],
        ['Assunto', c.assunto],
        ['Peso', c.peso],
      ] as const
    )
      .map(([nome, controle]) => {
        const mensagem = mensagemErro(controle);
        return mensagem && `${nome}: ${mensagem}`;
      })
      .filter(Boolean)
      .join(' ');
  }
}
