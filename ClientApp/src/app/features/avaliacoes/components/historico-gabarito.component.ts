import { Component, effect, inject, input, signal, untracked } from '@angular/core';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { DataHoraPipe } from '@shared/pipes/formato.pipes';
import { HistoricoQuestao } from '../models/avaliacoes.model';
import { SimuladosService } from '../services/simulados.service';

@Component({
  selector: 'app-historico-gabarito',
  imports: [FormSecaoComponent, DataHoraPipe],
  template: `
    <app-form-secao titulo="Histórico de alterações">
      @if (!itens().length) {
        <p class="muted">Nenhuma alteração registrada.</p>
      } @else {
        <div class="table-wrap">
          <table class="tbl">
            <thead>
              <tr>
                <th>Questão</th>
                <th>Campo</th>
                <th>De</th>
                <th>Para</th>
                <th>Motivo</th>
                <th>Quem</th>
                <th>Quando</th>
              </tr>
            </thead>
            <tbody>
              @for (item of itens(); track $index) {
                <tr>
                  <td>{{ item.numero }}</td>
                  <td>{{ item.campo }}</td>
                  <td>{{ item.valorAnterior ?? '—' }}</td>
                  <td>{{ item.valorNovo ?? '—' }}</td>
                  <td>{{ item.motivo }}</td>
                  <td>{{ item.usuarioNome }}</td>
                  <td>{{ item.em | dataHora }}</td>
                </tr>
              }
            </tbody>
          </table>
        </div>
        @if (itens().length < total()) {
          <button type="button" class="btn btn-sm btn-ghost" (click)="carregarMais()">
            Carregar mais ({{ itens().length }} de {{ total() }})
          </button>
        }
      }
    </app-form-secao>
  `,
})
export class HistoricoGabaritoComponent {
  readonly simuladoId = input.required<string>();
  /** Mudar o valor recarrega a lista. */
  readonly versao = input(0);

  private readonly simulados = inject(SimuladosService);
  protected readonly itens = signal<HistoricoQuestao[]>([]);
  protected readonly total = signal(0);
  private pagina = 1;

  constructor() {
    effect(() => {
      this.simuladoId();
      this.versao();
      untracked(() => this.carregar(1));
    });
  }

  protected carregarMais(): void {
    this.carregar(this.pagina + 1);
  }

  private carregar(pagina: number): void {
    this.simulados.historico(this.simuladoId(), { pagina }).subscribe((r) => {
      this.pagina = pagina;
      this.total.set(r.total);
      this.itens.update((atuais) => (pagina === 1 ? r.itens : [...atuais, ...r.itens]));
    });
  }
}
