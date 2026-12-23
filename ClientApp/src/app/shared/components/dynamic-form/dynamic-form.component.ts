import { Component, input } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { mensagemErro } from '@shared/forms/erros';
import { CampoConfig } from '@shared/models/campo.model';

@Component({
  selector: 'app-dynamic-form',
  imports: [ReactiveFormsModule],
  template: `
    <div class="grade" [class.uma]="colunas() === 1">
      @for (campo of campos(); track campo.nome) {
        <div class="campo" [class.inteira]="campo.inteira">
          @if (campo.tipo === 'checkbox') {
            <label class="check">
              <input type="checkbox" [id]="idDe(campo)" [formControl]="controle(campo)" />
              {{ campo.rotulo }}
            </label>
          } @else {
            <label [for]="idDe(campo)">{{ campo.rotulo }}</label>
            @if (campo.tipo === 'select') {
              <select [id]="idDe(campo)" [formControl]="controle(campo)" [attr.aria-invalid]="!!erro(campo)">
                @for (o of campo.opcoes; track o.valor) {
                  <option [ngValue]="o.valor">{{ o.rotulo }}</option>
                }
              </select>
            } @else if (campo.tipo === 'textarea') {
              <textarea rows="3" [id]="idDe(campo)" [formControl]="controle(campo)" [attr.aria-invalid]="!!erro(campo)"></textarea>
            } @else if (campo.tipo === 'number') {
              <!-- type estático: só assim o valor do controle é número. -->
              <input type="number" [id]="idDe(campo)" [formControl]="controle(campo)" [attr.aria-invalid]="!!erro(campo)" />
            } @else if (campo.tipo === 'date') {
              <input type="date" [id]="idDe(campo)" [formControl]="controle(campo)" [attr.aria-invalid]="!!erro(campo)" />
            } @else {
              <input
                [type]="campo.tipo ?? 'text'"
                [id]="idDe(campo)"
                [formControl]="controle(campo)"
                [attr.autocomplete]="campo.autocomplete ?? 'off'"
                [attr.list]="campo.sugestoes ? idDe(campo) + '-lista' : null"
                [attr.aria-invalid]="!!erro(campo)"
              />
              @if (campo.sugestoes) {
                <datalist [id]="idDe(campo) + '-lista'">
                  @for (s of campo.sugestoes; track s) {
                    <option [value]="s"></option>
                  }
                </datalist>
              }
            }
          }
          @if (erro(campo); as mensagem) {
            <span class="erro">{{ mensagem }}</span>
          } @else if (campo.ajuda) {
            <span class="ajuda">{{ campo.ajuda }}</span>
          }
        </div>
      }
    </div>
  `,
  styles: `
    .grade {
      display: grid;
      grid-template-columns: repeat(2, minmax(0, 1fr));
      gap: 1rem;
    }
    .grade.uma {
      grid-template-columns: minmax(0, 1fr);
    }
    .inteira {
      grid-column: 1 / -1;
    }
    @media (max-width: 820px) {
      .grade {
        grid-template-columns: minmax(0, 1fr);
      }
    }
  `,
})
export class DynamicFormComponent {
  readonly formulario = input.required<FormGroup>();
  readonly campos = input.required<CampoConfig[]>();
  readonly colunas = input<1 | 2>(2);
  /** Antecede os ids, quando a tela tem mais de um formulário com os mesmos campos. */
  readonly prefixo = input('');

  constructor() {
    acompanharFormulario(() => this.formulario());
  }

  protected controle(campo: CampoConfig): FormControl {
    return this.formulario().get(campo.nome) as FormControl;
  }

  protected erro(campo: CampoConfig): string {
    return mensagemErro(this.controle(campo));
  }

  protected idDe(campo: CampoConfig): string {
    return this.prefixo() + 'campo-' + campo.nome.replaceAll('.', '-');
  }
}
