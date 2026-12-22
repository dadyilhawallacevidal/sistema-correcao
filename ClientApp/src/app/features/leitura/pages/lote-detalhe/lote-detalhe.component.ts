import { Component, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AcompanharJobComponent } from '@shared/components/acompanhar-job';
import { AvisoComponent } from '@shared/components/aviso';
import { ConsultaComponent } from '@shared/components/consulta';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { EstadoComponent } from '@shared/components/estado';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { KpiComponent } from '@shared/components/kpi';
import { PageHeaderComponent } from '@shared/components/page-header';
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { AcaoLinha, Coluna, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { ToastService } from '@shared/services/toast.service';
import { classeEstado, opcoesEstado, rotuloEstado } from '@shared/utils/estados';
import { ReprocessarLoteForm } from '../../forms/lote.form';
import { nomeDoAluno, textoPendencias } from '../../leitura.textos';
import { Cartao, EstadoCartao, LoteDetalhe } from '../../models/leitura.model';
import { CartoesService, LotesService } from '../../services/leitura.services';

@Component({
  selector: 'app-lote-detalhe-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    AcompanharJobComponent,
    ConsultaComponent,
    DynamicFormComponent,
    EstadoComponent,
    FormAcoesComponent,
    FormSecaoComponent,
    KpiComponent,
  ],
  templateUrl: './lote-detalhe.component.html',
  styleUrl: './lote-detalhe.component.scss',
})
export class LoteDetalheComponent {
  readonly id = input.required<string>();
  /** Filtro inicial dos cartões. */
  readonly estado = input<EstadoCartao>();

  private readonly lotes = inject(LotesService);
  private readonly cartoes = inject(CartoesService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild<ConsultaComponent<Cartao>>(ConsultaComponent);

  protected readonly lote = signal<LoteDetalhe | null>(null);
  protected readonly falhou = signal(false);
  protected readonly reprocessando = signal(false);
  protected readonly form = new ReprocessarLoteForm();
  protected readonly envio = new Envio();
  protected readonly campos: CampoConfig[] = [
    { nome: 'erro', rotulo: 'Com erro', tipo: 'checkbox' },
    { nome: 'naoIdentificado', rotulo: 'Não identificados', tipo: 'checkbox' },
    { nome: 'requerRevisao', rotulo: 'Em revisão', tipo: 'checkbox' },
    { nome: 'duplicado', rotulo: 'Duplicados', tipo: 'checkbox' },
    { nome: 'lido', rotulo: 'Lidos', tipo: 'checkbox' },
    { nome: 'motivo', rotulo: 'Motivo', tipo: 'textarea', inteira: true },
  ];

  protected readonly emAndamento = computed(() =>
    ['Recebido', 'Dividindo', 'Lendo'].includes(this.lote()?.estado ?? ''),
  );
  protected readonly indicadores = computed(() => {
    const c = this.lote()?.contadores ?? {};
    return [
      { rotulo: 'Lidos', valor: (c.lido ?? 0) + (c.revisado ?? 0), tom: undefined },
      { rotulo: 'Em revisão', valor: c.requerRevisao ?? 0, tom: 'warning' as const },
      { rotulo: 'Não identificados', valor: c.naoIdentificado ?? 0, tom: 'danger' as const },
      { rotulo: 'Duplicados', valor: c.duplicado ?? 0, tom: 'warning' as const },
      { rotulo: 'Erros', valor: c.erro ?? 0, tom: 'danger' as const },
      { rotulo: 'Na fila', valor: (c.recebido ?? 0) + (c.processando ?? 0), tom: undefined },
    ];
  });

  protected readonly buscar = (p: ParametrosListagem) =>
    this.cartoes.listar({ ...p, loteId: this.id() });
  protected readonly filtros = computed<FiltroSelect[]>(() => [
    {
      nome: 'estado',
      rotulo: 'Estado',
      opcoes: opcoesEstado('cartao'),
      valorInicial: this.estado() ?? '',
    },
  ]);
  protected readonly colunas: Coluna<Cartao>[] = [
    { titulo: 'Cartão', texto: (c) => `#${c.numero}`, detalhe: (c) => `Página ${c.pagina}` },
    { titulo: 'Aluno', texto: nomeDoAluno, detalhe: (c) => c.matricula ?? '' },
    { titulo: 'Turma', texto: (c) => c.turmaNome ?? '—' },
    {
      titulo: 'Estado',
      texto: (c) => rotuloEstado('cartao', c.estado),
      pill: (c) => classeEstado('cartao', c.estado),
    },
    {
      titulo: 'Pendências',
      texto: (c) => (c.estado === 'RequerRevisao' ? textoPendencias(c) : '—'),
    },
  ];
  protected readonly acoes: AcaoLinha<Cartao>[] = [
    {
      rotulo: (c) => (c.estado === 'RequerRevisao' ? 'Revisar' : 'Abrir'),
      executar: (c) =>
        void this.router.navigate(['/leitura/revisao', c.id], { queryParams: { loteId: this.id() } }),
    },
  ];

  constructor() {
    effect(() => {
      this.id();
      untracked(() => {
        this.lote.set(null);
        this.carregar();
      });
    });
  }

  protected carregar(): void {
    this.falhou.set(false);
    this.lotes.obter(this.id()).subscribe({
      next: (lote) => this.lote.set(lote),
      error: () => this.falhou.set(true),
    });
  }

  /** O job andou: contadores e cartões mudaram. */
  protected atualizar(): void {
    this.carregar();
    this.consulta()?.recarregar();
  }

  protected reprocessar(): void {
    this.envio.executar(
      this.form,
      (context) => this.lotes.reprocessar(this.id(), this.form.payload, context),
      ({ cartoes }) => {
        this.toast.sucesso(`${cartoes} cartão(ões) enviado(s) para releitura.`);
        this.reprocessando.set(false);
        this.atualizar();
      },
    );
  }
}
