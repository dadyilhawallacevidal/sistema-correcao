import { Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { ToastService } from '@shared/services/toast.service';
import { formatarNumero } from '@shared/utils/formatar';
import { CalibracaoForm, PADROES_CALIBRACAO } from '../../forms/calibracao.form';
import { Calibracao, TemplateDetalhe } from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';

@Component({
  selector: 'app-calibracao-aba',
  imports: [
    ReactiveFormsModule,
    AvisoComponent,
    DynamicFormComponent,
    FormAcoesComponent,
    FormSecaoComponent,
  ],
  templateUrl: './calibracao-aba.component.html',
  styles: `
    :host {
      display: block;
    }
  `,
})
export class CalibracaoAbaComponent implements OnInit {
  readonly template = input.required<TemplateDetalhe>();
  readonly podeEditar = input(false);
  readonly salva = output<void>();

  private readonly templates = inject(TemplatesService);
  private readonly toast = inject(ToastService);

  protected readonly form = new CalibracaoForm();
  protected readonly envio = new Envio();
  protected readonly calibracao = signal<Calibracao | null>(null);

  protected readonly campos = computed<CampoConfig[]>(() => {
    const efetivos = this.calibracao()?.efetivos;
    const ajuda = (campo: keyof typeof PADROES_CALIBRACAO, faixa: string) => {
      const n = (v: number) => formatarNumero(v, v < 1 ? 2 : 0);
      const padrao = PADROES_CALIBRACAO[campo] as number;
      const vigor = efetivos ? ` Em vigor: ${n(efetivos[campo] as number)}.` : '';
      return `${faixa}. Vazio = padrão ${n(padrao)}.${vigor}`;
    };
    return [
      {
        nome: 'limiarMarcada',
        rotulo: 'Limiar de marcada',
        tipo: 'number',
        ajuda: ajuda('limiarMarcada', '0,30 a 0,95'),
      },
      {
        nome: 'limiarDuvidoso',
        rotulo: 'Limiar duvidoso',
        tipo: 'number',
        ajuda: ajuda('limiarDuvidoso', '0,10 a 0,90'),
      },
      {
        nome: 'razaoRasura',
        rotulo: 'Razão de rasura',
        tipo: 'number',
        ajuda: ajuda('razaoRasura', '0,50 a 1,00'),
      },
      {
        nome: 'nivelTintaSolida',
        rotulo: 'Nível de tinta sólida',
        tipo: 'number',
        ajuda: ajuda('nivelTintaSolida', '0 a 255, 0 desliga'),
      },
      {
        nome: 'detectarMarcaForaDaBolha',
        rotulo: 'Detectar marca fora da bolha',
        tipo: 'select',
        opcoes: [
          { valor: null, rotulo: 'Herdar padrão (sim)' },
          { valor: true, rotulo: 'Sim' },
          { valor: false, rotulo: 'Não' },
        ],
      },
    ];
  });

  constructor() {
    acompanharFormulario(() => this.form);
  }

  ngOnInit(): void {
    this.templates.calibracao(this.template().id).subscribe((c) => {
      this.form.carregar(c.valores!);
      if (!this.podeEditar()) this.form.disable();
      this.calibracao.set(c);
    });
  }

  protected salvar(): void {
    this.envio.executar(
      this.form,
      (context) => this.templates.salvarCalibracao(this.template().id, this.form.payload, context),
      ({ versao, efetivos }) => {
        this.calibracao.set({ versao, efetivos });
        this.toast.sucesso(`Calibração salva (versão ${versao}).`);
        this.salva.emit();
      },
    );
  }
}
