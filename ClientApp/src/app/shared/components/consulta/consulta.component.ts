import { Component, DestroyRef, OnInit, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { Observable, Subject, catchError, debounceTime, map, of, switchMap, tap } from 'rxjs';
import { ConsultaFiltroForm } from '@shared/forms/consulta-filtro.form';
import { AcaoLinha, Coluna, FiltroSelect } from '@shared/models/consulta.model';
import { Pagina, ParametrosListagem, TAMANHO_PADRAO } from '@shared/models/pagina.model';
import { MarcaComponent } from '../marca';

/** Listagem paginada com busca e filtros, sempre resolvida no servidor. */
@Component({
  selector: 'app-consulta',
  imports: [ReactiveFormsModule, MarcaComponent],
  templateUrl: './consulta.component.html',
  styleUrl: './consulta.component.scss',
})
export class ConsultaComponent<T extends object> implements OnInit {
  readonly colunas = input.required<Coluna<T>[]>();
  readonly buscar = input.required<(p: ParametrosListagem) => Observable<Pagina<T>>>();
  readonly acoes = input<AcaoLinha<T>[]>([]);
  readonly filtros = input<FiltroSelect[]>([]);
  readonly rotuloBusca = input('Buscar');
  readonly vazio = input('Nenhum registro encontrado.');
  /** Identidade da linha, quando o item não tem `id` (ex.: resultados por `alunoId`). */
  readonly chave = input<(item: T) => unknown>((item) => (item as { id?: string }).id ?? item);
  /** Ex.: `-criadoEm`. Vazio = padrão do servidor. */
  readonly ordenacaoInicial = input('');

  protected readonly ordenacao = signal('');

  protected form = new ConsultaFiltroForm();
  protected readonly pagina = signal(1);
  protected readonly resultado = signal<Pagina<T> | null>(null);
  protected readonly carregando = signal(true);
  protected readonly falhou = signal(false);
  protected readonly tamanho = TAMANHO_PADRAO;

  protected readonly totalPaginas = computed(() =>
    Math.max(1, Math.ceil((this.resultado()?.total ?? 0) / this.tamanho)),
  );
  protected readonly intervalo = computed(() => {
    const r = this.resultado();
    if (!r || r.total === 0) return 'Nenhum registro';
    const inicio = (r.pagina - 1) * r.tamanho + 1;
    return `Mostrando ${inicio}–${inicio + r.itens.length - 1} de ${r.total}`;
  });

  private readonly destruir = inject(DestroyRef);
  private readonly pedidos = new Subject<void>();

  ngOnInit(): void {
    this.form = new ConsultaFiltroForm(this.filtros());
    this.ordenacao.set(this.ordenacaoInicial());
    this.pedidos
      .pipe(
        tap(() => {
          this.carregando.set(true);
          this.falhou.set(false);
        }),
        // switchMap descarta respostas atrasadas de buscas anteriores.
        switchMap(() =>
          this.buscar()({
            ...this.form.parametros,
            ...(this.ordenacao() ? { ordenar: this.ordenacao() } : {}),
            pagina: this.pagina(),
            tamanho: this.tamanho,
          }).pipe(
            map((r) => ({ r, ok: true })),
            catchError(() => of({ r: null, ok: false })),
          ),
        ),
        takeUntilDestroyed(this.destruir),
      )
      .subscribe(({ r, ok }) => {
        // Página que deixou de existir (ex.: após desativar o último item).
        if (r && r.itens.length === 0 && r.pagina > 1) {
          this.irPara(r.pagina - 1);
          return;
        }
        this.resultado.set(r);
        this.falhou.set(!ok);
        this.carregando.set(false);
      });
    this.form.valueChanges
      .pipe(debounceTime(300), takeUntilDestroyed(this.destruir))
      .subscribe(() => this.irPara(1));
    this.recarregar();
  }

  recarregar(): void {
    this.pedidos.next();
  }

  irPara(pagina: number): void {
    this.pagina.set(pagina);
    this.recarregar();
  }

  protected ordenarPor(campo: string): void {
    const atual = this.ordenacao();
    this.ordenacao.set(atual === campo ? `-${campo}` : atual === `-${campo}` ? '' : campo);
    this.irPara(1);
  }

  protected sentido(campo: string | undefined): 'ascending' | 'descending' | null {
    if (!campo) return null;
    return this.ordenacao() === campo ? 'ascending' : this.ordenacao() === `-${campo}` ? 'descending' : null;
  }

  protected rotulo(acao: AcaoLinha<T>, item: T): string {
    return typeof acao.rotulo === 'string' ? acao.rotulo : acao.rotulo(item);
  }
}
