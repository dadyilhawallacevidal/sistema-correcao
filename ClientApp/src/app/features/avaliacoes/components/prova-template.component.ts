import { Component, inject, input, output } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { SeletorComponent } from '@shared/components/seletor';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { mensagemErro } from '@shared/forms/erros';
import { CampoConfig } from '@shared/models/campo.model';
import { TemplateRef } from '@shared/models/referencias.model';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { ProvaForm } from '../forms/prova.form';

/** Respostas por questão, template compatível (RN-24) e quantidade de questões herdada dele. */
@Component({
  selector: 'app-prova-template',
  imports: [ReactiveFormsModule, FormSecaoComponent, DynamicFormComponent, SeletorComponent],
  template: `
    <app-form-secao titulo="Prova e template de cartão">
      <div class="grade-3" [formGroup]="form()">
        <app-dynamic-form [formulario]="form()" [campos]="campos" [colunas]="1" />
        <div>
          <app-seletor
            [fonte]="fonte"
            rotulo="Template de cartão"
            formControlName="templateId"
            (selecao)="escolher($event)"
          />
          @if (erro(); as mensagem) {
            <span class="erro">{{ mensagem }}</span>
          } @else {
            <span class="ajuda">
              Só templates de prova ativos com
              {{ form().controls.qtdAlternativas.value }} respostas.
            </span>
          }
        </div>
        <div class="campo">
          <label for="qtd-questoes">Nº de questões</label>
          <input
            id="qtd-questoes"
            type="text"
            readonly
            [value]="form().controls.qtdQuestoes.value || '—'"
          />
          <span class="ajuda">Herdado do template.</span>
        </div>
      </div>
    </app-form-secao>
  `,
})
export class ProvaTemplateComponent {
  readonly form = input.required<ProvaForm>();
  readonly escolhido = output<TemplateRef | null>();

  protected readonly campos: CampoConfig[] = [
    {
      nome: 'qtdAlternativas',
      rotulo: 'Respostas por questão',
      tipo: 'select',
      opcoes: [
        { valor: 2 as never, rotulo: '2 (A–B)' },
        { valor: 3 as never, rotulo: '3 (A–C)' },
        { valor: 4 as never, rotulo: '4 (A–D)' },
        { valor: 5 as never, rotulo: '5 (A–E)' },
      ],
    },
  ];
  protected readonly fonte = inject(FontesSeletor).templates(() => ({
    tipo: 'Prova',
    situacao: 'Ativo',
    qtdAlternativas: this.form().controls.qtdAlternativas.value,
  }));

  constructor() {
    acompanharFormulario(() => this.form());
  }

  protected escolher([template]: TemplateRef[]): void {
    this.form().escolherTemplate(template ?? null);
    this.escolhido.emit(template ?? null);
  }

  protected erro(): string {
    return mensagemErro(this.form().controls.templateId);
  }
}
