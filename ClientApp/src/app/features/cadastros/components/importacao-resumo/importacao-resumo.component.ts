import { Component, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AvisoComponent } from '@shared/components/aviso';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { KpiComponent } from '@shared/components/kpi';
import { formatarNumero } from '@shared/utils/formatar';
import { Importacao } from '../../models/cadastros.model';

/** Fim do passo 4. */
@Component({
  selector: 'app-importacao-resumo',
  imports: [RouterLink, AvisoComponent, KpiComponent, FormAcoesComponent],
  template: `
    <app-aviso>Importação concluída.</app-aviso>
    <div class="grade-kpi">
      <app-kpi rotulo="Alunos importados" [valor]="numero(importacao().importadas)" />
      <app-kpi rotulo="Linhas na planilha" [valor]="numero(importacao().totalLinhas)" />
      <app-kpi rotulo="Com aviso" tom="warning" [valor]="numero(importacao().avisos)" />
      <app-kpi
        rotulo="Com erro, não importadas"
        tom="danger"
        [valor]="numero(importacao().erros)"
      />
    </div>
    <app-form-acoes>
      <button type="button" class="btn btn-secondary" (click)="relatorio.emit()">
        Baixar relatório (CSV)
      </button>
      <button type="button" class="btn btn-secondary" (click)="nova.emit()">Nova importação</button>
      <a class="btn btn-primary" routerLink="/cadastros/alunos">Ver alunos</a>
    </app-form-acoes>
  `,
  styles: `
    .grade-kpi {
      margin-bottom: 1rem;
    }
  `,
})
export class ImportacaoResumoComponent {
  readonly importacao = input.required<Importacao>();
  readonly nova = output<void>();
  readonly relatorio = output<void>();

  protected numero(valor: number): string {
    return formatarNumero(valor);
  }
}
