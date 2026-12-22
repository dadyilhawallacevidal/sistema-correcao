import {
  Component,
  DestroyRef,
  ElementRef,
  computed,
  forwardRef,
  inject,
  input,
  output,
  signal,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ControlValueAccessor, NG_VALUE_ACCESSOR } from '@angular/forms';
import { Subject, catchError, debounceTime, map, of, switchMap } from 'rxjs';
import { FonteSeletor } from '@shared/services/fontes-seletor.service';

const TAMANHO = 10;
let sequencia = 0;

interface Item {
  id: string;
}

/**
 * Autocomplete paginado sobre uma `FonteSeletor` (turmas, unidades, simulados…).
 * Valor do controle: `string | null`, ou `string[]` com `multiplo`.
 */
@Component({
  selector: 'app-seletor',
  template: `
    <div class="campo">
      <label [for]="id">{{ rotulo() }}</label>
      @if (multiplo() && escolhidos().length) {
        <ul class="fichas">
          @for (item of escolhidos(); track item.id) {
            <li class="pill pill-brand">
              {{ fonte().rotulo(item) }}
              <button
                type="button"
                [disabled]="desabilitado()"
                [attr.aria-label]="'Remover ' + fonte().rotulo(item)"
                (click)="remover(item.id)"
              >
                ×
              </button>
            </li>
          }
        </ul>
      }
      <div class="linha">
        <input
          type="text"
          role="combobox"
          autocomplete="off"
          [id]="id"
          [value]="texto()"
          [placeholder]="placeholder()"
          [disabled]="desabilitado()"
          [attr.aria-expanded]="aberto()"
          [attr.aria-controls]="id + '-lista'"
          [attr.aria-activedescendant]="aberto() && ativo() >= 0 ? id + '-' + ativo() : null"
          (focus)="abrir()"
          (click)="abrir()"
          (input)="digitar($event)"
          (keydown)="teclar($event)"
          (blur)="sair()"
        />
        @if (!multiplo() && escolhidos().length && !desabilitado()) {
          <button
            type="button"
            class="btn btn-sm btn-ghost"
            [attr.aria-label]="'Limpar ' + rotulo()"
            (click)="limpar()"
          >
            ×
          </button>
        }
      </div>
      @if (aberto()) {
        <!-- mousedown não pode tirar o foco do campo antes do clique. -->
        <div class="card lista" (mousedown)="$event.preventDefault()">
          <ul role="listbox" [id]="id + '-lista'">
            @for (item of opcoes(); track item.id; let i = $index) {
              <li
                role="option"
                [id]="id + '-' + i"
                [class.ativo]="i === ativo()"
                [attr.aria-selected]="marcado(item.id)"
                (click)="escolher(item)"
              >
                {{ fonte().rotulo(item) }}
                @if (detalhe(item); as d) {
                  <small>{{ d }}</small>
                }
              </li>
            }
          </ul>
          @if (carregando()) {
            <p>Carregando…</p>
          } @else if (falhou()) {
            <p>Não foi possível carregar.</p>
          } @else if (!opcoes().length) {
            <p>Nada encontrado.</p>
          } @else if (opcoes().length < total()) {
            <button type="button" class="btn btn-sm btn-ghost btn-block" (click)="carregarMais()">
              Carregar mais ({{ opcoes().length }} de {{ total() }})
            </button>
          }
        </div>
      }
    </div>
  `,
  styles: `
    :host {
      display: block;
      min-width: 220px;
    }
    .campo {
      position: relative;
    }
    .linha {
      display: flex;
      gap: 0.25rem;
    }
    .fichas {
      display: flex;
      flex-wrap: wrap;
      gap: 0.375rem;
      list-style: none;
      margin: 0;
      padding: 0;
    }
    .fichas button {
      border: 0;
      background: none;
      color: inherit;
      cursor: pointer;
    }
    .lista {
      position: absolute;
      top: 100%;
      left: 0;
      right: 0;
      z-index: 20;
      max-height: 260px;
      overflow-y: auto;
      box-shadow: var(--shadow-md);
    }
    ul[role='listbox'] {
      list-style: none;
      margin: 0;
      padding: 0;
    }
    li[role='option'] {
      padding: 0.5rem 0.75rem;
      cursor: pointer;
      font-size: var(--fs-sm);
    }
    li[role='option'] small {
      display: block;
    }
    li[role='option']:hover,
    li.ativo {
      background: var(--brand-tint);
    }
    li[aria-selected='true'] {
      font-weight: 600;
    }
    p {
      margin: 0;
      padding: 0.5rem 0.75rem;
      color: var(--text-2);
      font-size: var(--fs-sm);
    }
  `,
  providers: [
    { provide: NG_VALUE_ACCESSOR, useExisting: forwardRef(() => SeletorComponent), multi: true },
  ],
})
export class SeletorComponent<T extends Item = Item> implements ControlValueAccessor {
  readonly fonte = input.required<FonteSeletor<T>>();
  readonly rotulo = input.required<string>();
  readonly multiplo = input(false);
  readonly placeholder = input('Digite para buscar');
  /** Itens escolhidos (0 ou 1 sem `multiplo`), com todos os dados da fonte. */
  readonly selecao = output<T[]>();

  protected readonly id = `seletor-${++sequencia}`;
  protected readonly escolhidos = signal<T[]>([]);
  protected readonly opcoes = signal<T[]>([]);
  protected readonly total = signal(0);
  protected readonly aberto = signal(false);
  protected readonly ativo = signal(-1);
  protected readonly carregando = signal(false);
  protected readonly falhou = signal(false);
  protected readonly desabilitado = signal(false);
  private readonly busca = signal<string | null>(null);
  protected readonly texto = computed(
    () =>
      this.busca() ??
      (this.multiplo() || !this.escolhidos()[0] ? '' : this.fonte().rotulo(this.escolhidos()[0])),
  );

  private readonly destruir = inject(DestroyRef);
  private readonly host = inject<ElementRef<HTMLElement>>(ElementRef);
  private readonly pedidos = new Subject<number>();
  private readonly digitacao = new Subject<void>();
  private pagina = 1;
  private valores: string[] = [];
  private aoMudar: (valor: string | string[] | null) => void = () => undefined;
  private aoTocar: () => void = () => undefined;

  constructor() {
    this.pedidos
      .pipe(
        switchMap((pagina) =>
          this.fonte()
            .buscar({ busca: this.busca()?.trim() ?? '', pagina, tamanho: TAMANHO })
            .pipe(
              map((r) => ({ r, pagina })),
              catchError(() => of(null)),
            ),
        ),
        takeUntilDestroyed(),
      )
      .subscribe((resposta) => {
        this.carregando.set(false);
        this.falhou.set(!resposta);
        if (!resposta) return;
        this.pagina = resposta.pagina;
        this.total.set(resposta.r.total);
        this.opcoes.update((atuais) =>
          resposta.pagina === 1 ? resposta.r.itens : [...atuais, ...resposta.r.itens],
        );
      });
    this.digitacao.pipe(debounceTime(300), takeUntilDestroyed()).subscribe(() => this.buscar(1));
  }

  writeValue(valor: string | string[] | null): void {
    this.valores = Array.isArray(valor) ? [...valor] : valor ? [valor] : [];
    this.busca.set(null);
    const conhecidos = new Map(this.escolhidos().map((i) => [i.id, i]));
    this.escolhidos.set(this.valores.flatMap((id) => conhecidos.get(id) ?? []));
    for (const id of this.valores.filter((v) => !conhecidos.has(v))) {
      // O input `fonte` pode ainda não ter chegado quando o formulário escreve.
      queueMicrotask(() => this.carregarRotulo(id));
    }
  }

  registerOnChange(fn: (valor: string | string[] | null) => void): void {
    this.aoMudar = fn;
  }

  registerOnTouched(fn: () => void): void {
    this.aoTocar = fn;
  }

  setDisabledState(desabilitado: boolean): void {
    this.desabilitado.set(desabilitado);
    if (desabilitado) this.aberto.set(false);
  }

  protected abrir(): void {
    if (this.aberto() || this.desabilitado()) return;
    this.aberto.set(true);
    this.buscar(1);
  }

  protected digitar(evento: Event): void {
    this.busca.set((evento.target as HTMLInputElement).value);
    this.aberto.set(true);
    this.digitacao.next();
  }

  protected carregarMais(): void {
    this.buscar(this.pagina + 1);
  }

  protected escolher(item: T): void {
    if (this.multiplo()) {
      if (this.marcado(item.id)) this.remover(item.id);
      else this.definir([...this.escolhidos(), item]);
      return;
    }
    this.definir([item]);
    this.fechar();
  }

  protected remover(id: string): void {
    this.definir(this.escolhidos().filter((i) => i.id !== id));
  }

  protected limpar(): void {
    this.busca.set(null);
    this.definir([]);
    this.host.nativeElement.querySelector('input')?.focus();
  }

  protected marcado(id: string): boolean {
    return this.escolhidos().some((i) => i.id === id);
  }

  protected detalhe(item: T): string {
    return this.fonte().detalhe?.(item) ?? '';
  }

  protected teclar(evento: KeyboardEvent): void {
    if (evento.key === 'ArrowDown' || evento.key === 'ArrowUp') {
      evento.preventDefault();
      if (!this.aberto()) return this.abrir();
      const passo = evento.key === 'ArrowDown' ? 1 : -1;
      this.ativo.update((i) => Math.max(0, Math.min(this.opcoes().length - 1, i + passo)));
    } else if (evento.key === 'Enter' && this.aberto()) {
      evento.preventDefault();
      const item = this.opcoes()[this.ativo()];
      if (item) this.escolher(item);
    } else if (evento.key === 'Escape' && this.aberto()) {
      evento.preventDefault();
      evento.stopPropagation();
      this.fechar();
    }
  }

  protected sair(): void {
    this.fechar();
    this.aoTocar();
  }

  private fechar(): void {
    this.aberto.set(false);
    this.ativo.set(-1);
    this.busca.set(null);
  }

  private buscar(pagina: number): void {
    if (pagina === 1) {
      this.opcoes.set([]);
      this.ativo.set(-1);
    }
    this.carregando.set(true);
    this.falhou.set(false);
    this.pedidos.next(pagina);
  }

  private definir(itens: T[]): void {
    this.escolhidos.set(itens);
    this.valores = itens.map((i) => i.id);
    this.aoMudar(this.multiplo() ? [...this.valores] : (this.valores[0] ?? null));
    this.selecao.emit(itens);
  }

  private carregarRotulo(id: string): void {
    this.fonte()
      .obter(id)
      .pipe(takeUntilDestroyed(this.destruir))
      .subscribe((item) => {
        if (!this.valores.includes(id)) return;
        const conhecidos = new Map([...this.escolhidos(), item].map((i) => [i.id, i]));
        this.escolhidos.set(this.valores.flatMap((v) => conhecidos.get(v) ?? []));
      });
  }
}
