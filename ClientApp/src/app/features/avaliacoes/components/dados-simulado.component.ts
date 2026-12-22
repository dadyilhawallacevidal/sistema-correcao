import { Component, input } from '@angular/core';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { CampoConfig } from '@shared/models/campo.model';
import { SimuladoForm } from '../forms/simulado.form';

@Component({
  selector: 'app-dados-simulado',
  imports: [FormSecaoComponent, DynamicFormComponent],
  template: `
    <app-form-secao titulo="Dados básicos">
      <app-dynamic-form [formulario]="form()" [campos]="campos" />
    </app-form-secao>
  `,
})
export class DadosSimuladoComponent {
  readonly form = input.required<SimuladoForm>();

  protected readonly campos: CampoConfig[] = [
    { nome: 'nome', rotulo: 'Nome do simulado', inteira: true },
    { nome: 'anoLetivo', rotulo: 'Ano letivo', tipo: 'number' },
    { nome: 'periodoInicio', rotulo: 'Início da aplicação', tipo: 'date' },
    { nome: 'periodoFim', rotulo: 'Fim da aplicação', tipo: 'date' },
  ];
}
