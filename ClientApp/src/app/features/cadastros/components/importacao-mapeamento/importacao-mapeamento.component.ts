import { Component, computed, input, output } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { CampoConfig } from '@shared/models/campo.model';
import { MapeamentoForm } from '../../forms/importacao.form';
import {
  CAMPOS_IMPORTACAO,
  CAMPOS_IMPORTACAO_OBRIGATORIOS,
  CampoImportacao,
  ImportacaoEnviada,
} from '../../models/cadastros.model';

export const ROTULO_CAMPO: Record<CampoImportacao, string> = {
  Matricula: 'Matrícula',
  Nome: 'Nome',
  DataNascimento: 'Data de nascimento',
  Unidade: 'Unidade (INEP ou nome)',
  Turma: 'Turma',
  Serie: 'Série ou etapa',
  Turno: 'Turno',
  Situacao: 'Situação',
};

/** Passo 2: qual coluna alimenta cada campo. */
@Component({
  selector: 'app-importacao-mapeamento',
  imports: [ReactiveFormsModule, DynamicFormComponent, FormSecaoComponent, FormAcoesComponent],
  template: `
    <form [formGroup]="form()" (ngSubmit)="mapear.emit()" novalidate>
      <app-form-secao
        [titulo]="
          'Colunas de ' + planilha().nomeArquivo + ' (' + planilha().totalLinhas + ' linhas)'
        "
      >
        <app-dynamic-form [formulario]="form()" [campos]="campos()" />
      </app-form-secao>

      <app-form-secao titulo="Amostras da planilha">
        <div class="table-wrap">
          <table class="tbl">
            <thead>
              <tr>
                <th>Coluna</th>
                <th>Primeiros valores</th>
              </tr>
            </thead>
            <tbody>
              @for (coluna of planilha().colunas; track coluna.nome) {
                <tr>
                  <td class="mono">{{ coluna.nome }}</td>
                  <td>{{ coluna.amostras.join(' · ') }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
      </app-form-secao>

      <app-form-acoes>
        <button
          type="button"
          class="btn btn-ghost"
          [disabled]="salvando()"
          (click)="cancelar.emit()"
        >
          Cancelar importação
        </button>
        <button type="submit" class="btn btn-primary" [disabled]="salvando()">Validar</button>
      </app-form-acoes>
    </form>
  `,
})
export class ImportacaoMapeamentoComponent {
  readonly form = input.required<MapeamentoForm>();
  readonly planilha = input.required<ImportacaoEnviada>();
  readonly salvando = input(false);
  readonly mapear = output<void>();
  readonly cancelar = output<void>();

  protected readonly campos = computed<CampoConfig[]>(() => {
    const opcoes = [
      { valor: '', rotulo: 'Não importar' },
      ...this.planilha().colunas.map((c) => ({ valor: c.nome, rotulo: c.nome })),
    ];
    return [
      ...CAMPOS_IMPORTACAO.map((campo): CampoConfig => ({
        nome: `mapeamento.${campo}`,
        rotulo: ROTULO_CAMPO[campo],
        tipo: 'select',
        opcoes,
        ajuda: CAMPOS_IMPORTACAO_OBRIGATORIOS.includes(campo) ? 'Obrigatório.' : 'Opcional.',
      })),
      {
        nome: 'atualizarExistentes',
        rotulo: 'Atualizar alunos existentes pela matrícula',
        tipo: 'checkbox',
        inteira: true,
        ajuda: 'Desmarcado, matrícula já cadastrada é erro.',
      },
    ];
  });
}
