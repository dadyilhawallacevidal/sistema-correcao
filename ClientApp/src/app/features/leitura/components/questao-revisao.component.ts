import { Component, DestroyRef, computed, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { catchError, of, switchMap, tap } from 'rxjs';
import { PercentualPipe } from '@shared/pipes/formato.pipes';
import { QuestaoRevisao } from '../leitura.geometria';
import { explicarRegra, textoResposta } from '../leitura.textos';
import { AcaoDecisao } from '../models/leitura.model';
import { CartoesService } from '../services/leitura.services';

export interface Decisao {
  acao: AcaoDecisao;
  letra?: string;
}

/** Recorte, preenchimento por bolha, regra disparada e os botões de decisão. */
@Component({
  selector: 'app-questao-revisao',
  imports: [PercentualPipe],
  template: `
    <div class="card">
      <div class="card-head">
        <h3>Questão {{ questao().numero }} · o que o motor viu</h3>
        <span class="pill" [class.pill-warning]="questao().pendente" [class.pill-neutral]="!questao().pendente">
          {{ questao().pendente ? 'Pendente' : resposta() }}
        </span>
      </div>
      <div class="card-body stack">
        @if (recorte(); as src) {
          <img class="recorte" [src]="src" [alt]="'Recorte da questão ' + questao().numero" />
        }
        <ul class="bolhas" aria-label="Preenchimento por bolha">
          @for (m of questao().marcas; track m.letra) {
            <li
              [class.marcada]="m.marcada"
              [class.duvidosa]="m.duvidosa"
              [class.rasura]="m.rasura || m.foraDaBolha"
            >
              <strong>{{ m.letra }}</strong>
              <span class="trilho"><span [style.width.%]="m.preenchimento * 100"></span></span>
              <span class="num">{{ m.preenchimento | percentual }}</span>
            </li>
          }
        </ul>
        <div class="regra" data-teste="regra">
          @for (frase of regra(); track $index) {
            <p>{{ frase }}</p>
          }
        </div>
        @if (editavel()) {
          <!-- Sem foco no clique: um Enter depois não repete a decisão na questão seguinte. -->
          <div class="row" (mousedown)="$event.preventDefault()">
            <button type="button" class="btn btn-primary" [disabled]="ocupado()" (click)="decidir.emit({ acao: 'Aceitar' })">
              Aceitar {{ sugestao() }} <kbd>Enter</kbd>
            </button>
            <button type="button" class="btn btn-secondary" [disabled]="ocupado()" (click)="decidir.emit({ acao: 'Branco' })">
              Em branco <kbd>Shift+B</kbd>
            </button>
            <button type="button" class="btn btn-secondary" [disabled]="ocupado()" (click)="decidir.emit({ acao: 'Multipla' })">
              Múltipla <kbd>M</kbd>
            </button>
          </div>
          <div class="row letras" (mousedown)="$event.preventDefault()">
            <small>Corrigir para:</small>
            @for (m of questao().marcas; track m.letra) {
              <button
                type="button"
                class="btn btn-secondary"
                [attr.aria-label]="'Corrigir para ' + m.letra"
                [disabled]="ocupado()"
                (click)="decidir.emit({ acao: 'Corrigir', letra: m.letra })"
              >
                {{ m.letra }}
              </button>
            }
          </div>
        }
      </div>
    </div>
  `,
  styles: `
    .recorte {
      max-width: 100%;
      border: 1px solid var(--border);
      border-radius: var(--radius-sm);
    }
    .bolhas {
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .bolhas li {
      display: flex;
      align-items: center;
      gap: 0.5rem;
      font-size: var(--fs-sm);
    }
    .trilho {
      flex: 1;
      height: 8px;
      background: var(--surface-subtle);
      border-radius: var(--radius-pill);
      overflow: hidden;
    }
    .trilho span {
      display: block;
      height: 100%;
      background: var(--text-3);
    }
    .marcada .trilho span {
      background: var(--text);
    }
    .duvidosa .trilho span {
      background: var(--warning);
    }
    .rasura .trilho span {
      background: var(--danger);
    }
    .num {
      min-width: 3rem;
      text-align: right;
      font-variant-numeric: tabular-nums;
    }
    .regra p {
      margin: 0;
      color: var(--text-2);
      font-size: var(--fs-sm);
    }
    .letras {
      gap: 0.375rem;
    }
    kbd {
      font-size: var(--fs-xs);
      opacity: 0.7;
    }
  `,
})
export class QuestaoRevisaoComponent {
  readonly cartaoId = input.required<string>();
  readonly questao = input.required<QuestaoRevisao>();
  readonly versaoCalibracao = input(0);
  readonly editavel = input(false);
  readonly ocupado = input(false);
  readonly decidir = output<Decisao>();

  protected readonly recorte = signal<string | null>(null);
  protected readonly regra = computed(() => explicarRegra(this.questao(), this.versaoCalibracao()));
  protected readonly resposta = computed(() =>
    textoResposta(this.questao().resposta, this.questao().letra),
  );
  protected readonly sugestao = computed(() => {
    const s = this.questao().sugestao;
    return s.letra ?? textoResposta(s.resposta, s.letra).toLowerCase();
  });

  constructor() {
    const cartoes = inject(CartoesService);
    let endereco: string | null = null;
    const trocar = (imagem: Blob | null) => {
      if (endereco) URL.revokeObjectURL(endereco);
      endereco = imagem ? URL.createObjectURL(imagem) : null;
      this.recorte.set(endereco);
    };
    inject(DestroyRef).onDestroy(() => trocar(null));
    const pedido = computed(() => `${this.cartaoId()}/${this.questao().numero}`);
    toObservable(pedido)
      .pipe(
        tap(() => trocar(null)),
        switchMap(() =>
          cartoes
            .recorte(this.cartaoId(), this.questao().numero)
            .pipe(catchError(() => of(null))),
        ),
        takeUntilDestroyed(),
      )
      .subscribe(trocar);
  }
}
