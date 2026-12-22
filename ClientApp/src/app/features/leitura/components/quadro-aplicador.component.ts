import { Component, input, output } from '@angular/core';
import { nomeFlag } from '../leitura.textos';
import { FlagCartao } from '../models/leitura.model';

@Component({
  selector: 'app-quadro-aplicador',
  template: `
    <div class="card">
      <div class="card-head"><h3>Quadro do aplicador</h3></div>
      <ul class="card-body">
        @for (flag of flags(); track flag.nome) {
          <li [class.pendente]="flag.marcada === null" [attr.data-flag]="flag.nome">
            <span class="nome">{{ nome(flag.nome) }}</span>
            @if (flag.marcada === null) {
              <span class="pill pill-warning">Pendente</span>
            }
            <span class="row" role="group" [attr.aria-label]="nome(flag.nome)" (mousedown)="$event.preventDefault()">
              @for (opcao of opcoes; track opcao.rotulo) {
                <button
                  type="button"
                  class="btn btn-sm"
                  [class.btn-primary]="flag.marcada === opcao.valor"
                  [class.btn-secondary]="flag.marcada !== opcao.valor"
                  [attr.aria-pressed]="flag.marcada === opcao.valor"
                  [disabled]="!editavel() || ocupado()"
                  (click)="alterar.emit({ nome: flag.nome, marcada: opcao.valor })"
                >
                  {{ opcao.rotulo }}
                </button>
              }
            </span>
          </li>
        }
      </ul>
    </div>
  `,
  styles: `
    ul {
      list-style: none;
      margin: 0;
    }
    li {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      padding: 0.25rem 0;
      font-size: var(--fs-sm);
    }
    .nome {
      flex: 1;
    }
    .pendente .nome {
      font-weight: 600;
    }
  `,
})
export class QuadroAplicadorComponent {
  readonly flags = input.required<FlagCartao[]>();
  readonly editavel = input(false);
  readonly ocupado = input(false);
  readonly alterar = output<{ nome: string; marcada: boolean }>();

  protected readonly opcoes = [
    { rotulo: 'Marcado', valor: true },
    { rotulo: 'Não marcado', valor: false },
  ];
  protected readonly nome = nomeFlag;
}
