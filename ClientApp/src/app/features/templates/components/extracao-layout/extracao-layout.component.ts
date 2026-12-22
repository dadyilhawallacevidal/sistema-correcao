import { Component, inject, input, output } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { ExtracaoForm } from '../../forms/extracao.form';
import { ExtrairLayoutAceito, Regiao, TemplateDetalhe } from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';

@Component({
  selector: 'app-extracao-layout',
  imports: [
    ReactiveFormsModule,
    AvisoComponent,
    DynamicFormComponent,
    FormAcoesComponent,
    FormSecaoComponent,
  ],
  templateUrl: './extracao-layout.component.html',
  styles: `
    :host {
      display: block;
    }
  `,
})
export class ExtracaoLayoutComponent {
  readonly template = input.required<TemplateDetalhe>();
  readonly extraindo = input(false);
  readonly iniciada = output<ExtrairLayoutAceito>();

  private readonly templates = inject(TemplatesService);

  protected readonly form = new ExtracaoForm();
  protected readonly envio = new Envio();
  protected readonly campos: CampoConfig[] = [
    {
      nome: 'motivo',
      rotulo: 'Motivo',
      tipo: 'textarea',
      inteira: true,
      ajuda: 'Fica no histórico da versão.',
    },
    { nome: 'qrX', rotulo: 'QR: x', tipo: 'number', ajuda: 'Pixels do master (2480 de largura).' },
    { nome: 'qrY', rotulo: 'QR: y', tipo: 'number' },
    { nome: 'qrLargura', rotulo: 'QR: largura', tipo: 'number' },
    { nome: 'qrAltura', rotulo: 'QR: altura', tipo: 'number' },
    {
      nome: 'minimoAlternativas',
      rotulo: 'Mínimo de alternativas',
      tipo: 'number',
      ajuda: '0 = sem mínimo.',
    },
    { nome: 'minimoLinhasPorColuna', rotulo: 'Mínimo de linhas por coluna', tipo: 'number' },
  ];

  preencher(qr: Regiao, motivo: string): void {
    this.form.preencher(qr, motivo);
    document.getElementById('campo-motivo')?.focus();
  }

  protected extrair(): void {
    this.envio.executar(
      this.form,
      (context) => this.templates.extrair(this.template().id, this.form.payload, context),
      (aceito) => {
        this.form.controls.motivo.reset();
        this.iniciada.emit(aceito);
      },
    );
  }
}
