import { HttpContext } from '@angular/common/http';
import { Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, forkJoin, map, of, switchMap, tap } from 'rxjs';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { environment } from '@env/environment';
import { SimuladoDetalhe } from '@features/avaliacoes/models/avaliacoes.model';
import { Aba, AbasComponent } from '@shared/components/abas';
import { AcompanharJobComponent } from '@shared/components/acompanhar-job';
import { AvisoComponent } from '@shared/components/aviso';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, FiltroSelect } from '@shared/models/consulta.model';
import { jobTerminado } from '@shared/models/job.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { lerProblema } from '@shared/models/problema.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { JobService } from '@shared/services/job.service';
import { opcoesEstado } from '@shared/utils/estados';
import { FiltrosResultadosComponent } from '../../components/filtros-resultados.component';
import { GraficoDisciplinasComponent } from '../../components/grafico-disciplinas.component';
import { GraficoDistribuicaoComponent } from '../../components/grafico-distribuicao.component';
import { GraficoQuestoesComponent } from '../../components/grafico-questoes.component';
import { ResumoGeralComponent } from '../../components/resumo-geral.component';
import { ResultadosFiltroForm, SelecaoResultados } from '../../forms/resultados-filtro.form';
import {
  ResultadoAluno,
  ResumoSimulado,
  ResumoTurma,
  ResumoUnidade,
} from '../../models/resultados.model';
import { colunasAlunos, colunasTurmas, colunasUnidades } from '../../resultados.colunas';
import { FormatoExportacao, ResultadosService } from '../../services/resultados.service';

type Visao = 'turmas' | 'unidades' | 'alunos';

@Component({
  selector: 'app-resultados-page',
  imports: [
    PageHeaderComponent,
    FiltrosResultadosComponent,
    AvisoComponent,
    AcompanharJobComponent,
    ResumoGeralComponent,
    GraficoDistribuicaoComponent,
    GraficoDisciplinasComponent,
    GraficoQuestoesComponent,
    AbasComponent,
    ConsultaComponent,
  ],
  templateUrl: './resultados.component.html',
  styles: `
    .graficos {
      margin-bottom: 1rem;
    }
  `,
})
export class ResultadosComponent implements OnInit {
  /* Query params da rota. */
  readonly simuladoId = input<string>();
  readonly unidadeId = input<string>();
  readonly turmaId = input<string>();
  /** Ausente = `turmas`. */
  readonly visao = input<string>();

  private readonly resultados = inject(ResultadosService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly jobs = inject(JobService);
  private readonly dialogos = inject(DialogoService);
  private readonly fontes = inject(FontesSeletor);
  private readonly destruir = inject(DestroyRef);

  protected readonly form = new ResultadosFiltroForm();
  protected readonly simulado = signal<SimuladoDetalhe | null>(null);
  protected readonly resumo = signal<ResumoSimulado | null>(null);
  protected readonly erro = signal('');
  protected readonly jobId = signal<string | null>(null);
  protected readonly exportando = signal(false);
  /** Muda para refazer as consultas depois de um recálculo. */
  private readonly versao = signal(0);
  private readonly pedido = computed(() => ({
    id: this.simuladoId(),
    versao: this.versao(),
  }));

  protected readonly visaoAtual = computed<Visao>(() => {
    const v = this.visao();
    return v === 'unidades' || v === 'alunos' ? v : 'turmas';
  });
  private readonly gestor = computed(
    () => temPerfilMinimo(this.auth.perfil(), 'AdminCliente') && !this.auth.restritoAUnidade(),
  );
  protected readonly podeRecalcular = computed(() => {
    const s = this.simulado();
    return this.gestor() && !!s && s.situacao !== 'Rascunho';
  });
  protected readonly descricao = computed(() => {
    const s = this.simulado();
    return s
      ? `${s.nome} · código ${s.codigo} · ${s.anoLetivo}`
      : 'Consulta por simulado, turma e aluno.';
  });

  private readonly disciplinas = computed(
    () => this.resumo()?.disciplinas.map((d) => d.disciplina) ?? [],
  );
  protected readonly notasDisciplinas = computed(
    () =>
      this.resumo()?.disciplinas.map((d) => ({ disciplina: d.disciplina, valor: d.media })) ?? [],
  );
  protected readonly colunasTurmas = computed(() => colunasTurmas(this.disciplinas()));
  protected readonly colunasUnidades = computed(() => colunasUnidades(this.disciplinas()));
  protected readonly colunasAlunos = computed(() => colunasAlunos(this.disciplinas()));

  protected readonly abas = computed<Aba[]>(() => {
    const base = this.query({});
    return [
      { rotulo: 'Por turma', rota: '/resultados', query: base },
      { rotulo: 'Por unidade', rota: '/resultados', query: { ...base, visao: 'unidades' } },
      { rotulo: 'Alunos', rota: '/resultados', query: { ...base, visao: 'alunos' } },
    ];
  });
  /** Recria a tabela quando o recorte muda. */
  protected readonly chaveTabela = computed(() =>
    [this.simuladoId(), this.unidadeId(), this.turmaId(), this.visaoAtual(), this.versao()].join(
      '|',
    ),
  );
  /** Nome da turma do recorte, para o título da lista de alunos. */
  protected readonly turmaEscolhida = signal('');

  protected readonly filtrosAlunos: FiltroSelect[] = [
    { nome: 'situacao', rotulo: 'Situação', opcoes: opcoesEstado('resultado', 'Todas') },
  ];
  protected readonly chaveAluno = (a: ResultadoAluno) => a.alunoId;
  protected readonly chaveTurma = (t: ResumoTurma) => t.turmaId;
  protected readonly chaveUnidade = (u: ResumoUnidade) => u.unidadeId;

  protected readonly buscarTurmas = (p: ParametrosListagem) =>
    this.resultados.turmas(this.simuladoId()!, { ...p, unidadeId: this.unidadeId() });
  protected readonly buscarUnidades = (p: ParametrosListagem) =>
    this.resultados.unidades(this.simuladoId()!, p);
  protected readonly buscarAlunos = (p: ParametrosListagem) =>
    this.resultados.listar(this.simuladoId()!, {
      ...p,
      unidadeId: this.unidadeId(),
      turmaId: this.turmaId(),
    });

  protected readonly acoesTurmas: AcaoLinha<ResumoTurma>[] = [
    {
      rotulo: 'Ver alunos',
      executar: (t) => this.navegar({ turmaId: t.turmaId, visao: 'alunos' }),
    },
    { rotulo: 'Exportar CSV', executar: (t) => this.exportar({ turmaId: t.turmaId }) },
    { rotulo: 'Exportar XLSX', executar: (t) => this.exportar({ turmaId: t.turmaId }, 'xlsx') },
  ];
  protected readonly acoesUnidades: AcaoLinha<ResumoUnidade>[] = [
    {
      rotulo: 'Ver turmas',
      executar: (u) =>
        this.navegar({ unidadeId: u.unidadeId, turmaId: undefined, visao: undefined }),
    },
  ];
  protected readonly acoesAlunos: AcaoLinha<ResultadoAluno>[] = [
    {
      rotulo: 'Detalhe',
      executar: (a) =>
        void this.router.navigate(['/resultados', this.simuladoId(), 'alunos', a.alunoId], {
          queryParams: { unidadeId: this.unidadeId(), turmaId: this.turmaId() },
        }),
    },
  ];

  constructor() {
    let anterior: string | undefined;
    toObservable(this.pedido)
      .pipe(
        tap(({ id }) => {
          this.erro.set('');
          // Recalcular mantém a tela; trocar de simulado a limpa.
          if (id === anterior) return;
          anterior = id;
          this.simulado.set(null);
          this.resumo.set(null);
          this.jobId.set(null);
        }),
        switchMap(({ id }) => (id ? this.carregar(id) : of(null))),
        takeUntilDestroyed(),
      )
      .subscribe((dados) => {
        if (!dados) return;
        this.simulado.set(dados.simulado);
        this.resumo.set(dados.resumo);
        this.retomarRecalculo(dados.resumo);
      });

    toObservable(this.turmaId)
      .pipe(
        switchMap((id) => {
          this.turmaEscolhida.set('');
          if (!id) return of('');
          const fonte = this.fontes.turmas();
          return fonte.obter(id).pipe(
            map((t) => fonte.rotulo(t)),
            catchError(() => of('')),
          );
        }),
        takeUntilDestroyed(),
      )
      .subscribe((nome) => this.turmaEscolhida.set(nome));

    toObservable(
      computed(() => ({
        simuladoId: this.simuladoId(),
        unidadeId: this.unidadeId(),
        turmaId: this.turmaId(),
      })),
    )
      .pipe(takeUntilDestroyed())
      .subscribe((selecao) => this.form.carregar(selecao));
  }

  ngOnInit(): void {
    this.form.valueChanges
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe(() => this.selecionar(this.form.selecao));
  }

  protected exportar(
    filtro: { unidadeId?: string; turmaId?: string },
    formato: FormatoExportacao = 'csv',
  ): void {
    if (this.exportando()) return;
    this.exportando.set(true);
    this.resultados
      .exportar(this.simuladoId()!, filtro, formato)
      .pipe(finalize(() => this.exportando.set(false)))
      .subscribe({ error: () => undefined });
  }

  protected exportarRecorte(formato: FormatoExportacao = 'csv'): void {
    this.exportar({ unidadeId: this.unidadeId(), turmaId: this.turmaId() }, formato);
  }

  protected async recalcular(): Promise<void> {
    const id = this.simuladoId()!;
    const confirmado = await this.dialogos.confirmar(
      'Recalcular resultados',
      'As notas serão refeitas com o gabarito atual e as respostas já lidas. As imagens não são relidas.',
      'Recalcular',
    );
    if (!confirmado) return;
    this.resultados.recalcular(id).subscribe({
      next: ({ jobId }) => this.jobId.set(jobId),
      error: () => undefined,
    });
  }

  protected atualizar(): void {
    this.versao.update((v) => v + 1);
  }

  private carregar(
    id: string,
  ): Observable<{ simulado: SimuladoDetalhe; resumo: ResumoSimulado } | null> {
    const context = new HttpContext().set(SEM_TOAST, true);
    return forkJoin({
      simulado: this.fontes.simulados().obter(id) as Observable<SimuladoDetalhe>,
      resumo: this.resultados.resumo(id, context),
    }).pipe(
      catchError((erro) => {
        this.erro.set(lerProblema(erro).title);
        return of(null);
      }),
    );
  }

  /** Recálculo iniciado em outra visita: volta a acompanhar (`/jobs` exige Operador). */
  private retomarRecalculo(resumo: ResumoSimulado): void {
    if (!resumo.recalculando || this.jobId() || !temPerfilMinimo(this.auth.perfil(), 'Operador')) {
      return;
    }
    const referenciaId = this.simuladoId()!;
    this.jobs
      .listar({ tipo: 'CorrigirSimulado', referenciaId })
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe((pagina) => {
        const emAndamento = pagina.itens.find((j) => !jobTerminado(j));
        if (emAndamento && referenciaId === this.simuladoId()) this.jobId.set(emAndamento.id);
      });
  }

  private selecionar(selecao: SelecaoResultados): void {
    const trocouSimulado = (selecao.simuladoId ?? undefined) !== this.simuladoId();
    const trocouUnidade = (selecao.unidadeId ?? undefined) !== this.unidadeId();
    this.navegar({
      simuladoId: selecao.simuladoId,
      unidadeId: trocouSimulado ? undefined : selecao.unidadeId,
      // Turma de outra unidade deixa de valer.
      turmaId: trocouSimulado || trocouUnidade ? undefined : selecao.turmaId,
      visao: trocouSimulado ? undefined : this.visao(),
    });
  }

  /** Query params do recorte atual com as mudanças; vazios ficam fora da URL. */
  private query(mudancas: Record<string, string | undefined>): Record<string, string> {
    const todos = {
      simuladoId: this.simuladoId(),
      unidadeId: this.unidadeId(),
      turmaId: this.turmaId(),
      ...mudancas,
    };
    return Object.fromEntries(
      Object.entries(todos).filter((par): par is [string, string] => !!par[1]),
    );
  }

  private navegar(mudancas: Record<string, string | undefined>): void {
    void this.router.navigate(['/resultados'], { queryParams: this.query(mudancas) });
  }
}
