import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { QuestaoEdicaoForm } from '../forms/questao-edicao.form';
import { ProvaQuestao, QuestaoPatchResposta } from '../models/avaliacoes.model';
import { SimuladosService } from '../services/simulados.service';
import { letrasDe } from '../utils/gabarito';

/** Alteração de uma questão com a aplicação em andamento: motivo obrigatório e recálculo. */
@Component({
  selector: 'app-questao-edicao',
  imports: [ReactiveFormsModule, FormSecaoComponent, DynamicFormComponent],
  template: `
    <app-form-secao [titulo]="'Editar questão ' + questao().numero">
      @if (envio.erros()) {
        <div class="alert alert-danger" role="alert">{{ envio.erros() }}</div>
      }
      <form [formGroup]="form" (ngSubmit)="salvar()" novalidate>
        <app-dynamic-form [formulario]="form" [campos]="campos()" />
        <div class="row rodape">
          <button type="submit" class="btn btn-primary" [disabled]="envio.salvando()">
            Aplicar alteração
          </button>
          <button type="button" class="btn btn-secondary" (click)="cancelar.emit()">
            Cancelar
          </button>
          @if (semMudanca()) {
            <span class="erro">Nenhum campo foi alterado.</span>
          }
        </div>
      </form>
    </app-form-secao>
  `,
  styles: `
    .rodape {
      margin-top: 1rem;
    }
  `,
})
export class QuestaoEdicaoComponent {
  readonly simuladoId = input.required<string>();
  readonly questao = input.required<ProvaQuestao>();
  readonly qtdAlternativas = input.required<number>();
  readonly comPeso = input.required<boolean>();
  readonly salva = output<QuestaoPatchResposta>();
  readonly cancelar = output<void>();

  private readonly simulados = inject(SimuladosService);
  protected readonly form = new QuestaoEdicaoForm();
  protected readonly envio = new Envio();
  protected readonly semMudanca = signal(false);

  protected readonly campos = computed<CampoConfig[]>(() => [
    {
      nome: 'gabarito',
      rotulo: 'Resposta correta',
      tipo: 'select',
      opcoes: letrasDe(this.qtdAlternativas()).map((l) => ({ valor: l, rotulo: l })),
    },
    ...(this.comPeso() ? [{ nome: 'peso', rotulo: 'Peso', tipo: 'number' as const }] : []),
    { nome: 'disciplina', rotulo: 'Disciplina' },
    { nome: 'assunto', rotulo: 'Assunto' },
    { nome: 'anulada', rotulo: 'Questão anulada (pontua para todos)', tipo: 'checkbox' },
    {
      nome: 'motivo',
      rotulo: 'Motivo (vai para o histórico)',
      tipo: 'textarea',
      inteira: true,
    },
  ]);

  constructor() {
    acompanharFormulario(() => this.form);
    effect(() => {
      this.form.carregar(this.questao(), this.comPeso());
      this.semMudanca.set(false);
    });
  }

  protected salvar(): void {
    const patch = this.form.patch;
    this.semMudanca.set(!patch);
    if (!patch && this.form.valid) return;
    this.envio.executar(
      this.form,
      (context) =>
        this.simulados.editarQuestao(this.simuladoId(), this.questao().numero, patch!, context),
      (resposta) => this.salva.emit(resposta),
    );
  }
}
