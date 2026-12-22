import { Component, computed, effect, inject, input, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { Observable, Subject, catchError, of, switchMap, tap } from 'rxjs';
import { AcompanharJobComponent } from '@shared/components/acompanhar-job';
import { AvisoComponent } from '@shared/components/aviso';
import { EstadoComponent } from '@shared/components/estado';
import { PageHeaderComponent } from '@shared/components/page-header';
import { VisualizadorImagemComponent } from '@shared/components/visualizador-imagem';
import { PercentualPipe } from '@shared/pipes/formato.pipes';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { IdentificarCartaoComponent } from '../../components/identificar-cartao.component';
import { QuadroAplicadorComponent } from '../../components/quadro-aplicador.component';
import { Decisao, QuestaoRevisaoComponent } from '../../components/questao-revisao.component';
import { RespostasCartaoComponent } from '../../components/respostas-cartao.component';
import {
  CartaoRevisao,
  idQuestao,
  marcacoesDoCartao,
  numeroDaMarcacao,
} from '../../leitura.geometria';
import {
  EDITAVEIS,
  MOTIVOS_SO_DESCARTE,
  NOME_MOTIVO,
  NOME_TIPO_ALERTA,
} from '../../leitura.textos';
import { EstadoCartao, IdentificarRequest, TipoImagemCartao } from '../../models/leitura.model';
import { CartoesService, FiltroFila } from '../../services/leitura.services';

const REPROCESSAVEIS: EstadoCartao[] = [...EDITAVEIS, 'Erro', 'NaoIdentificado', 'Duplicado'];

/** Revisão (e detalhe) de um cartão. Nunca mostra o gabarito. */
@Component({
  selector: 'app-cartao-page',
  imports: [
    RouterLink,
    PageHeaderComponent,
    EstadoComponent,
    AvisoComponent,
    AcompanharJobComponent,
    VisualizadorImagemComponent,
    PercentualPipe,
    QuestaoRevisaoComponent,
    RespostasCartaoComponent,
    QuadroAplicadorComponent,
    IdentificarCartaoComponent,
  ],
  templateUrl: './cartao.component.html',
  styleUrl: './cartao.component.scss',
  host: { '(document:keydown)': 'teclar($event)' },
})
export class CartaoComponent {
  readonly id = input.required<string>();
  /* Filtros da fila, mantidos ao avançar. */
  readonly simuladoId = input<string>();
  readonly turmaId = input<string>();
  readonly loteId = input<string>();

  private readonly cartoes = inject(CartoesService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);

  protected readonly cartao = signal<CartaoRevisao | null>(null);
  protected readonly falhou = signal(false);
  /** Trava decisões até o cartão ser relido (a `versao` muda a cada uma). */
  protected readonly ocupado = signal(false);
  protected readonly selecionada = signal<number | null>(null);
  protected readonly jobId = signal<string | null>(null);
  protected readonly restantes = signal<number | null>(null);
  protected readonly corrigindoIdentificacao = signal(false);
  protected readonly tipoImagem = signal<TipoImagemCartao>('alinhada');
  protected readonly imagem = signal<Blob | null>(null);

  protected readonly nomeTipo = NOME_TIPO_ALERTA;
  protected readonly nomeMotivo = NOME_MOTIVO;

  protected readonly questao = computed(
    () => this.cartao()?.questoes.find((q) => q.numero === this.selecionada()) ?? null,
  );
  protected readonly editavel = computed(() => {
    const c = this.cartao();
    return !!c && EDITAVEIS.includes(c.estado) && c.questoes.length > 0;
  });
  protected readonly pendencias = computed(() => {
    const c = this.cartao();
    if (!c) return 0;
    return (
      c.questoes.filter((q) => q.pendente).length + c.flags.filter((f) => f.marcada === null).length
    );
  });
  protected readonly soDescarte = computed(() => {
    const motivo = this.cartao()?.alerta?.motivo;
    return !!motivo && MOTIVOS_SO_DESCARTE.includes(motivo);
  });
  protected readonly mostraIdentificar = computed(
    () =>
      (this.cartao()?.estado === 'NaoIdentificado' && !this.soDescarte()) ||
      (this.corrigindoIdentificacao() && this.editavel()),
  );
  protected readonly podeReprocessar = computed(() =>
    REPROCESSAVEIS.includes(this.cartao()?.estado as EstadoCartao),
  );
  protected readonly podeDescartar = computed(
    () => !['Processando', 'Descartado', undefined].includes(this.cartao()?.estado),
  );

  /** Sem leitura, só há a imagem original. */
  protected readonly tipoEfetivo = computed<TipoImagemCartao>(() =>
    this.cartao()?.leitura ? this.tipoImagem() : 'original',
  );
  /* As coordenadas valem na imagem alinhada. */
  protected readonly marcacoes = computed(() =>
    this.tipoEfetivo() === 'alinhada'
      ? marcacoesDoCartao(this.cartao()!.questoes, this.selecionada())
      : [],
  );
  protected readonly foco = computed(() =>
    this.tipoEfetivo() === 'alinhada' && this.questao()?.regiao
      ? idQuestao(this.selecionada()!)
      : null,
  );

  private readonly pedidos = new Subject<string>();
  private readonly pedidoImagem = computed(() => {
    const c = this.cartao();
    return c ? `${c.id}|${this.tipoEfetivo()}` : null;
  });

  constructor() {
    this.pedidos
      .pipe(
        switchMap((id) => this.cartoes.obter(id).pipe(catchError(() => of(null)))),
        takeUntilDestroyed(),
      )
      .subscribe((c) => this.receber(c));
    toObservable(this.pedidoImagem)
      .pipe(
        tap(() => this.imagem.set(null)),
        switchMap((pedido) => {
          if (!pedido) return of(null);
          const [id, tipo] = pedido.split('|');
          return this.cartoes
            .imagem(id, tipo as TipoImagemCartao)
            .pipe(catchError(() => of(null)));
        }),
        takeUntilDestroyed(),
      )
      .subscribe((imagem) => this.imagem.set(imagem));
    // A rota reaproveita o componente ao passar para o próximo cartão.
    effect(() => {
      const id = this.id();
      untracked(() => {
        this.cartao.set(null);
        this.falhou.set(false);
        this.ocupado.set(false);
        this.selecionada.set(null);
        this.jobId.set(null);
        this.restantes.set(null);
        this.corrigindoIdentificacao.set(false);
        this.tipoImagem.set('alinhada');
        this.pedidos.next(id);
        this.contarFila();
      });
    });
  }

  protected recarregar(): void {
    this.falhou.set(false);
    this.pedidos.next(this.id());
  }

  protected alternarImagem(): void {
    this.tipoImagem.update((t) => (t === 'alinhada' ? 'original' : 'alinhada'));
  }

  protected escolherMarcacao(id: string): void {
    this.selecionada.set(numeroDaMarcacao(id));
  }

  protected decidir({ acao, letra }: Decisao): void {
    const c = this.cartao();
    const q = this.questao();
    if (!c || !q || !this.editavel() || this.ocupado()) return;
    this.enviar(
      this.cartoes.decidir(c.id, q.numero, { acao, letra, versao: c.versao }),
      (r) => {
        const proxima =
          r.questoesPendentes.find((n) => n > q.numero) ?? r.questoesPendentes[0] ?? q.numero;
        this.selecionada.set(proxima);
        if (r.jobId) this.jobId.set(r.jobId);
      },
    );
  }

  protected marcarFlag({ nome, marcada }: { nome: string; marcada: boolean }): void {
    const c = this.cartao();
    if (!c || this.ocupado()) return;
    this.enviar(
      this.cartoes.marcarFlags(c.id, { flags: { [nome]: marcada }, versao: c.versao }),
      (r) => r.jobId && this.jobId.set(r.jobId),
    );
  }

  protected concluir(): void {
    const c = this.cartao();
    if (!c || this.ocupado()) return;
    this.enviar(this.cartoes.confirmar(c.id, c.versao), () => {
      this.toast.sucesso(`Revisão do cartão #${c.numero} concluída.`);
      this.proximo(true);
    });
  }

  protected identificar(pedido: IdentificarRequest): void {
    this.enviar(this.cartoes.identificar(this.id(), pedido), (r) => {
      this.corrigindoIdentificacao.set(false);
      this.jobId.set(r.jobId);
    });
  }

  protected async tornarValido(): Promise<void> {
    const c = this.cartao()!;
    const ok = await this.dialogos.confirmar(
      'Tornar válido',
      `O cartão #${c.numero} passa a valer no lugar do anterior, e o resultado é recalculado.`,
      'Tornar válido',
    );
    if (ok) {
      this.enviar(this.cartoes.tornarValido(c.id, c.versao), (r) => this.jobId.set(r.jobId));
    }
  }

  protected async reprocessar(): Promise<void> {
    const c = this.cartao()!;
    const motivo = await this.dialogos.pedirTexto(
      'Reprocessar cartão',
      'O cartão será lido de novo; as decisões já tomadas são preservadas.',
    );
    if (motivo !== null) {
      this.enviar(this.cartoes.reprocessar(c.id, motivo), (r) => this.jobId.set(r.jobId));
    }
  }

  protected async descartar(): Promise<void> {
    const c = this.cartao()!;
    const motivo = await this.dialogos.pedirTexto(
      'Descartar cartão',
      'O cartão não será corrigido. A imagem é mantida.',
      undefined,
      'Descartar',
      true,
    );
    if (motivo !== null) {
      this.enviar(this.cartoes.descartar(c.id, { motivo, versao: c.versao }), () =>
        this.toast.sucesso('Cartão descartado.'),
      );
    }
  }

  /** Próximo da fila; depois de concluir, fila vazia volta para a lista. */
  protected proximo(concluido = false): void {
    const c = this.cartao();
    this.cartoes.proximo(this.filtro(), c?.numero, this.id()).subscribe((p) => {
      if (p) {
        void this.router.navigate(['/leitura/revisao', p.cartaoId], {
          queryParamsHandling: 'preserve',
        });
        return;
      }
      this.toast.info('Não há outro cartão para revisar.');
      if (concluido) {
        void this.router.navigate(['/leitura/revisao'], { queryParamsHandling: 'preserve' });
      }
    });
  }

  protected teclar(evento: KeyboardEvent): void {
    // `defaultPrevented`: as setas já moveram a imagem.
    if (evento.defaultPrevented || evento.ctrlKey || evento.metaKey || evento.altKey) return;
    if (evento.repeat || this.dialogos.atual()) return;
    const alvo = evento.target instanceof HTMLElement ? evento.target : null;
    if (alvo?.closest('input, select, textarea, [contenteditable]')) return;

    if (evento.key === 'ArrowRight') {
      evento.preventDefault();
      if (!this.ocupado()) this.proximo();
      return;
    }
    const q = this.questao();
    if (!q || !this.editavel()) return;
    const tecla = evento.key.toUpperCase();
    let decisao: Decisao | null = null;
    if (evento.key === 'Enter') {
      // Num botão, Enter é o clique dele; questão já decidida não é sobrescrita.
      if (alvo?.closest('button, a') || !q.pendente) return;
      decisao = { acao: 'Aceitar' };
    } else if (tecla === 'B' && evento.shiftKey) {
      decisao = { acao: 'Branco' };
    } else if (tecla === 'M') {
      decisao = { acao: 'Multipla' };
    } else if (q.marcas.some((m) => m.letra === tecla)) {
      decisao = { acao: 'Corrigir', letra: tecla };
    }
    if (!decisao) return;
    evento.preventDefault();
    this.decidir(decisao);
  }

  /** Trava a tela, executa e relê o cartão (também no erro: 409 = versão velha). */
  private enviar<T>(operacao: Observable<T>, sucesso: (resposta: T) => void): void {
    const cartaoId = this.id();
    this.ocupado.set(true);
    operacao.subscribe({
      next: (resposta) => {
        if (cartaoId !== this.id()) return;
        sucesso(resposta);
        this.recarregar();
      },
      error: () => {
        if (cartaoId === this.id()) this.recarregar();
      },
    });
  }

  private receber(c: CartaoRevisao | null): void {
    this.ocupado.set(false);
    if (!c) {
      this.falhou.set(true);
      return;
    }
    this.cartao.set(c);
    if (!c.questoes.some((q) => q.numero === this.selecionada())) {
      const inicial =
        c.questoes.find((q) => q.pendente) ??
        c.questoes.find((q) => q.marcas.some((m) => m.rasura)) ??
        c.questoes[0];
      this.selecionada.set(inicial?.numero ?? null);
    }
  }

  private contarFila(): void {
    this.cartoes.proximo(this.filtro()).subscribe((p) => this.restantes.set(p?.restantes ?? 0));
  }

  private filtro(): FiltroFila {
    return { simuladoId: this.simuladoId(), turmaId: this.turmaId(), loteId: this.loteId() };
  }
}
