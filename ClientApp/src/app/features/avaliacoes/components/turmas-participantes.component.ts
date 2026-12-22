import { Component, inject, input, output } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { SeletorComponent } from '@shared/components/seletor';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { mensagemErro } from '@shared/forms/erros';
import { TurmaRef } from '@shared/models/referencias.model';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { SimuladoForm } from '../forms/simulado.form';

@Component({
  selector: 'app-turmas-participantes',
  imports: [ReactiveFormsModule, FormSecaoComponent, SeletorComponent],
  template: `
    <app-form-secao titulo="Turmas participantes">
      <div [formGroup]="form()">
        <app-seletor
          [fonte]="fonte"
          rotulo="Turmas"
          [multiplo]="true"
          placeholder="Digite a série ou o nome da turma"
          formControlName="turmaIds"
          (selecao)="escolhidas.emit($event)"
        />
        @if (erro(); as mensagem) {
          <span class="erro">{{ mensagem }}</span>
        } @else {
          <span class="ajuda"
            >Só turmas ativas do ano letivo {{ form().controls.anoLetivo.value }}.</span
          >
        }
      </div>
    </app-form-secao>
  `,
})
export class TurmasParticipantesComponent {
  readonly form = input.required<SimuladoForm>();
  readonly escolhidas = output<TurmaRef[]>();

  protected readonly fonte = inject(FontesSeletor).turmas(() => ({
    ativo: true,
    anoLetivo: this.form().controls.anoLetivo.value ?? undefined,
  }));

  constructor() {
    acompanharFormulario(() => this.form());
  }

  protected erro(): string {
    return mensagemErro(this.form().controls.turmaIds);
  }
}
