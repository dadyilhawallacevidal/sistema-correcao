import { Component, input } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { FaixaDisciplinaForm } from '../forms/gabarito-ferramentas.form';
import { ProvaForm } from '../forms/prova.form';
import { GabaritoTabelaComponent } from './gabarito-tabela.component';
import { ImportarGabaritoComponent } from './importar-gabarito.component';

/** Importação, preenchimento de disciplina por faixa e tabela do gabarito avulso. */
@Component({
  selector: 'app-gabarito-editor',
  imports: [
    ReactiveFormsModule,
    FormSecaoComponent,
    ImportarGabaritoComponent,
    GabaritoTabelaComponent,
  ],
  template: `
    <app-form-secao titulo="Gabarito avulso">
      @if (!form().questoes.length) {
        <p class="muted">Escolha um template para montar a tabela.</p>
      } @else {
        <div class="stack">
          <app-importar-gabarito
            [qtdQuestoes]="form().questoes.length"
            [qtdAlternativas]="form().controls.qtdAlternativas.value"
            (aplicar)="form().aplicarImportacao($event)"
          />
          <form class="filtros" [formGroup]="faixa" (ngSubmit)="preencher()" novalidate>
            <div class="campo">
              <label for="faixa-de">Da questão</label>
              <input id="faixa-de" type="number" formControlName="de" />
            </div>
            <div class="campo">
              <label for="faixa-ate">até a</label>
              <input id="faixa-ate" type="number" formControlName="ate" />
            </div>
            <div class="campo">
              <label for="faixa-disciplina">Disciplina</label>
              <input id="faixa-disciplina" type="text" formControlName="disciplina" />
            </div>
            <button type="submit" class="btn btn-secondary" [disabled]="faixa.invalid">
              Preencher disciplina
            </button>
          </form>
          <app-gabarito-tabela [form]="form()" />
          @if (form().resumo; as resumo) {
            <small data-teste="resumo-gabarito">
              {{ resumo.preenchidas }} de {{ resumo.total }} respostas ·
              {{ resumo.anuladas }} anulada(s)
              @if (resumo.pesoTotal !== null) {
                · soma dos pesos {{ resumo.pesoTotal }}
              }
            </small>
          }
          @if (form().controls.questoes.errors?.['pesoIncompleto']) {
            <span class="erro">Informe peso em todas as questões ou em nenhuma.</span>
          }
        </div>
      }
    </app-form-secao>
  `,
})
export class GabaritoEditorComponent {
  readonly form = input.required<ProvaForm>();

  protected readonly faixa = new FaixaDisciplinaForm();

  constructor() {
    acompanharFormulario(() => this.form());
    acompanharFormulario(() => this.faixa);
  }

  protected preencher(): void {
    if (this.faixa.invalid) return;
    const { de, ate, disciplina } = this.faixa.getRawValue();
    this.form().preencherDisciplina(de!, ate!, disciplina.trim());
  }
}
