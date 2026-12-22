import { Component, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { map, tap } from 'rxjs';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { AcaoLinha, Coluna } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { ToastService } from '@shared/services/toast.service';
import { FiltroLeituraComponent } from '../../components/filtro-leitura.component';
import { nomeDoAluno, textoPendencias } from '../../leitura.textos';
import { Cartao } from '../../models/leitura.model';
import { CartoesService, FiltroFila } from '../../services/leitura.services';

@Component({
  selector: 'app-fila-revisao-page',
  imports: [RouterLink, PageHeaderComponent, ConsultaComponent, FiltroLeituraComponent],
  templateUrl: './fila.component.html',
})
export class FilaComponent {
  readonly simuladoId = input<string>();
  readonly turmaId = input<string>();
  readonly loteId = input<string>();

  private readonly cartoes = inject(CartoesService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild<ConsultaComponent<Cartao>>(ConsultaComponent);

  /** `null` enquanto carrega. */
  protected readonly total = signal<number | null>(null);
  protected readonly buscandoProximo = signal(false);
  /** Ordem na fila: o menor número é revisado primeiro (contrato, item 58). */
  private readonly ordem = new Map<string, number>();

  protected readonly buscar = (p: ParametrosListagem) =>
    this.cartoes.listar({ ...p, ...this.filtro(), estado: 'RequerRevisao' }).pipe(
      tap((r) => {
        this.total.set(r.total);
        this.ordem.clear();
      }),
      map((r) => ({ ...r, itens: [...r.itens].sort((a, b) => a.numero - b.numero) })),
      tap((r) =>
        r.itens.forEach((c, i) => this.ordem.set(c.id, (r.pagina - 1) * r.tamanho + i + 1)),
      ),
    );

  protected readonly colunas: Coluna<Cartao>[] = [
    { titulo: 'Prioridade', texto: (c) => `${this.ordem.get(c.id)}º`, num: true },
    { titulo: 'Cartão', texto: (c) => `#${c.numero}`, detalhe: (c) => `${c.loteCodigo} · pág. ${c.pagina}` },
    { titulo: 'Aluno', texto: nomeDoAluno, detalhe: (c) => c.matricula ?? '' },
    { titulo: 'Turma', texto: (c) => c.turmaNome ?? '—' },
    { titulo: 'Pendências', texto: textoPendencias },
  ];
  protected readonly acoes: AcaoLinha<Cartao>[] = [
    { rotulo: 'Revisar', executar: (c) => this.abrir(c.id) },
  ];

  constructor() {
    effect(() => {
      this.simuladoId();
      this.turmaId();
      this.loteId();
      untracked(() => this.consulta()?.irPara(1));
    });
  }

  protected revisarProximo(): void {
    this.buscandoProximo.set(true);
    this.cartoes.proximo(this.filtro()).subscribe({
      next: (p) => {
        this.buscandoProximo.set(false);
        if (p) this.abrir(p.cartaoId);
        else this.toast.info('Não há cartões para revisar.');
      },
      error: () => this.buscandoProximo.set(false),
    });
  }

  private filtro(): FiltroFila {
    return { simuladoId: this.simuladoId(), turmaId: this.turmaId(), loteId: this.loteId() };
  }

  private abrir(id: string): void {
    void this.router.navigate(['/leitura/revisao', id], { queryParams: this.filtro() });
  }
}
