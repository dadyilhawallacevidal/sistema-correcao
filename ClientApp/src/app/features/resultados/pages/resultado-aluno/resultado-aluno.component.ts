import { HttpContext } from '@angular/common/http';
import { Component, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { catchError, of, switchMap, tap } from 'rxjs';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { AvisoComponent } from '@shared/components/aviso';
import { EstadoComponent } from '@shared/components/estado';
import { KpiComponent } from '@shared/components/kpi';
import { PageHeaderComponent } from '@shared/components/page-header';
import { lerProblema } from '@shared/models/problema.model';
import { formatarDataHora, formatarNota, formatarNumero } from '@shared/utils/formatar';
import { GradeRespostasComponent } from '../../components/grade-respostas.component';
import { GraficoDisciplinasComponent } from '../../components/grafico-disciplinas.component';
import { TabelaDisciplinasComponent } from '../../components/tabela-disciplinas.component';
import { TabelaQuestoesComponent } from '../../components/tabela-questoes.component';
import { ResultadoDetalhe } from '../../models/resultados.model';
import { rotuloFlag, rotuloMotivo } from '../../resultados.rotulos';
import { ResultadosService } from '../../services/resultados.service';

@Component({
  selector: 'app-resultado-aluno-page',
  imports: [
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    EstadoComponent,
    KpiComponent,
    GraficoDisciplinasComponent,
    TabelaDisciplinasComponent,
    GradeRespostasComponent,
    TabelaQuestoesComponent,
  ],
  templateUrl: './resultado-aluno.component.html',
  styles: `
    .bloco {
      margin-bottom: 1rem;
    }
    app-grafico-disciplinas {
      display: block;
    }
  `,
})
export class ResultadoAlunoComponent {
  readonly simuladoId = input.required<string>();
  readonly alunoId = input.required<string>();
  /* Recorte da lista de origem, para o "Voltar". */
  readonly unidadeId = input<string>();
  readonly turmaId = input<string>();

  private readonly resultados = inject(ResultadosService);

  protected readonly resultado = signal<ResultadoDetalhe | null>(null);
  protected readonly erro = signal('');

  protected readonly voltar = computed(() => ({
    simuladoId: this.simuladoId(),
    ...(this.unidadeId() ? { unidadeId: this.unidadeId() } : {}),
    ...(this.turmaId() ? { turmaId: this.turmaId() } : {}),
    visao: 'alunos',
  }));
  protected readonly titulo = computed(() => this.resultado()?.aluno.nome ?? 'Resultado do aluno');
  protected readonly descricao = computed(() => {
    const r = this.resultado();
    return r ? `Matrícula ${r.aluno.matricula} · ${r.turmaNome} · ${r.unidadeNome}` : '';
  });
  protected readonly motivo = computed(() => rotuloMotivo(this.resultado()?.motivo));
  protected readonly flags = computed(() => this.resultado()?.flags.map(rotuloFlag) ?? []);
  protected readonly calculadoEm = computed(() => {
    const em = this.resultado()?.calculadoEm;
    return em ? formatarDataHora(em) : '';
  });
  protected readonly indicadores = computed(() => {
    const r = this.resultado();
    if (!r) return null;
    return {
      nota: formatarNota(r.nota),
      maxima: r.notaMaxima === null ? '' : `de ${formatarNota(r.notaMaxima)}`,
      acertos: formatarNumero(r.acertos),
      erros: formatarNumero(r.erros),
      brancos: formatarNumero(r.brancos),
      rasuras: formatarNumero(r.rasuras),
      anuladas: formatarNumero(r.anuladas),
    };
  });
  protected readonly notasDisciplinas = computed(
    () =>
      this.resultado()?.disciplinas.map((d) => ({ disciplina: d.disciplina, valor: d.nota })) ?? [],
  );
  protected readonly anuladas = computed(
    () =>
      this.resultado()
        ?.questoes.filter((q) => q.classe === 'Anulada')
        .map((q) => q.numero)
        .join(', ') ?? '',
  );

  constructor() {
    toObservable(computed(() => [this.simuladoId(), this.alunoId()] as const))
      .pipe(
        tap(() => {
          this.resultado.set(null);
          this.erro.set('');
        }),
        switchMap(([simuladoId, alunoId]) =>
          this.resultados.obter(simuladoId, alunoId, new HttpContext().set(SEM_TOAST, true)).pipe(
            catchError((erro) => {
              this.erro.set(lerProblema(erro).title);
              return of(null);
            }),
          ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((r) => this.resultado.set(r));
  }
}
