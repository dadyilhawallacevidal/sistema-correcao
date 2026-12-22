import { Component, computed, inject, input, output } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { startWith, switchMap } from 'rxjs';
import { ConsultaComponent } from '@shared/components/consulta';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { KpiComponent } from '@shared/components/kpi';
import { Coluna, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { formatarNumero } from '@shared/utils/formatar';
import { ConfirmacaoImportacaoForm } from '../../forms/importacao.form';
import { Importacao, ImportacaoLinha, ResultadoLinha } from '../../models/cadastros.model';
import { ImportacoesAlunosService } from '../../services/cadastros.services';

const PILL_RESULTADO: Record<ResultadoLinha, string> = {
  Pronta: 'pill-success',
  Aviso: 'pill-warning',
  Erro: 'pill-danger',
};

/** Passo 3: relatório ok/aviso/erro antes de gravar. */
@Component({
  selector: 'app-importacao-validacao',
  imports: [ReactiveFormsModule, KpiComponent, ConsultaComponent, FormAcoesComponent],
  template: `
    <div class="grade-kpi">
      <app-kpi rotulo="Prontas para importar" [valor]="numero(importacao().prontas)" />
      <app-kpi
        rotulo="Com aviso"
        tom="warning"
        [valor]="numero(importacao().avisos)"
        detalhe="importam, salvo se ignoradas"
      />
      <app-kpi
        rotulo="Com erro"
        tom="danger"
        [valor]="numero(importacao().erros)"
        detalhe="não são importadas"
      />
    </div>

    <app-consulta
      rotuloBusca="Buscar por matrícula ou nome"
      vazio="Nenhuma linha neste filtro."
      [colunas]="colunas"
      [buscar]="buscar"
      [filtros]="filtros"
      [chave]="chave"
    />

    <form class="card card-body row between opcoes" [formGroup]="form()">
      <label class="check">
        <input type="checkbox" formControlName="ignorarAvisos" />
        Ignorar linhas com aviso
      </label>
      <button type="button" class="btn btn-sm btn-secondary" (click)="relatorio.emit()">
        Baixar relatório (CSV)
      </button>
    </form>

    <app-form-acoes>
      <button type="button" class="btn btn-ghost" [disabled]="ocupado()" (click)="cancelar.emit()">
        Cancelar importação
      </button>
      <button
        type="button"
        class="btn btn-secondary"
        [disabled]="ocupado()"
        (click)="voltar.emit()"
      >
        Voltar ao mapeamento
      </button>
      <button
        type="button"
        class="btn btn-primary"
        [disabled]="ocupado() || total() === 0"
        (click)="confirmar.emit(total())"
      >
        Importar {{ numero(total()) }} linha(s)
      </button>
    </app-form-acoes>
  `,
  styles: `
    .grade-kpi,
    .opcoes {
      margin-bottom: 1rem;
    }
    .opcoes {
      margin-top: 1rem;
    }
  `,
})
export class ImportacaoValidacaoComponent {
  readonly importacao = input.required<Importacao>();
  readonly form = input.required<ConfirmacaoImportacaoForm>();
  readonly ocupado = input(false);
  readonly confirmar = output<number>();
  readonly voltar = output<void>();
  readonly cancelar = output<void>();
  readonly relatorio = output<void>();

  private readonly importacoes = inject(ImportacoesAlunosService);

  private readonly ignorarAvisos = toSignal(
    toObservable(this.form).pipe(
      switchMap((f) =>
        f.controls.ignorarAvisos.valueChanges.pipe(startWith(f.controls.ignorarAvisos.value)),
      ),
    ),
    { initialValue: false },
  );
  protected readonly total = computed(() => {
    const { prontas, avisos } = this.importacao();
    return prontas + (this.ignorarAvisos() ? 0 : avisos);
  });

  protected readonly buscar = (p: ParametrosListagem) =>
    this.importacoes.linhas(this.importacao().id, p);
  protected readonly chave = (linha: ImportacaoLinha) => linha.linha;
  protected readonly filtros: FiltroSelect[] = [
    {
      nome: 'resultado',
      rotulo: 'Resultado',
      opcoes: [
        { valor: '', rotulo: 'Todos' },
        { valor: 'Pronta', rotulo: 'Prontas' },
        { valor: 'Aviso', rotulo: 'Com aviso' },
        { valor: 'Erro', rotulo: 'Com erro' },
      ],
    },
  ];
  protected readonly colunas: Coluna<ImportacaoLinha>[] = [
    { titulo: 'Linha', texto: (l) => String(l.linha) },
    { titulo: 'Matrícula', texto: (l) => l.matricula || '—' },
    { titulo: 'Nome', texto: (l) => l.nome || '—' },
    { titulo: 'Unidade', texto: (l) => l.unidadeTexto || '—' },
    { titulo: 'Turma', texto: (l) => l.turmaTexto || '—' },
    {
      titulo: 'Resultado',
      texto: (l) => (l.resultado === 'Erro' ? 'Erro' : `${l.resultado} · ${l.acao}`),
      pill: (l) => PILL_RESULTADO[l.resultado],
      detalhe: (l) => l.mensagens.map((m) => m.texto).join(' '),
    },
  ];

  protected numero(valor: number): string {
    return formatarNumero(valor);
  }
}
