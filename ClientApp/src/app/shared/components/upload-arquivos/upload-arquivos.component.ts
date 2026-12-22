import { Component, computed, input, model, signal } from '@angular/core';
import { LimitesArquivo, filtrarArquivos } from '@shared/utils/arquivo';
import { formatarBytes } from '@shared/utils/formatar';
import { BarraProgressoComponent } from '../barra-progresso';

/**
 * Escolha de arquivo(s) por clique ou arrastar e soltar. Só escolhe e valida: o
 * envio é de quem usa (`enviarComProgresso`), que devolve o andamento em `progresso`.
 */
@Component({
  selector: 'app-upload-arquivos',
  imports: [BarraProgressoComponent],
  template: `
    <label
      class="area"
      [class.sobre]="sobre()"
      [class.desabilitada]="bloqueado()"
      (dragover)="arrastar($event)"
      (dragleave)="sobre.set(false)"
      (drop)="soltar($event)"
    >
      <strong>{{ rotulo() }}</strong>
      <span>{{ ajuda() || ajudaPadrao() }}</span>
      <input
        type="file"
        [accept]="aceitos().join(',')"
        [multiple]="multiplo()"
        [disabled]="bloqueado()"
        (change)="escolher($event)"
      />
    </label>

    @if (recusas().length) {
      <ul class="alert alert-danger recusas" role="alert">
        @for (recusa of recusas(); track $index) {
          <li>{{ recusa }}</li>
        }
      </ul>
    }

    @if (arquivos().length) {
      <ul class="lista">
        @for (arquivo of arquivos(); track $index) {
          <li>
            <span class="nome">{{ arquivo.name }}</span>
            <span class="muted">{{ tamanho(arquivo) }}</span>
            <button
              type="button"
              class="btn btn-sm btn-ghost"
              [disabled]="bloqueado()"
              [attr.aria-label]="'Remover ' + arquivo.name"
              (click)="remover($index)"
            >
              Remover
            </button>
          </li>
        }
      </ul>
    }

    @if (progresso() !== null) {
      <div class="envio">
        <app-barra-progresso [valor]="progresso()" rotulo="Envio do arquivo" />
        <small>{{ progresso()! < 100 ? 'Enviando ' + progresso() + '%' : 'Processando…' }}</small>
      </div>
    }
  `,
  styles: `
    .area {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.5rem;
      text-align: center;
      border: 2px dashed var(--border-strong);
      border-radius: var(--radius-lg);
      padding: 1.5rem;
      background: var(--surface-subtle);
      color: var(--text-2);
      cursor: pointer;
    }
    .sobre {
      border-color: var(--brand-primary-strong);
      background: var(--brand-tint);
    }
    .desabilitada {
      opacity: 0.6;
      cursor: not-allowed;
    }
    input {
      max-width: 100%;
    }
    ul {
      list-style: none;
      margin: 0.75rem 0 0;
    }
    .lista {
      padding: 0;
    }
    .lista li {
      display: flex;
      align-items: center;
      gap: 0.75rem;
      padding: 0.25rem 0;
      font-size: var(--fs-sm);
    }
    .nome {
      flex: 1;
      min-width: 0;
      overflow-wrap: anywhere;
    }
    .envio {
      margin-top: 0.75rem;
    }
  `,
})
export class UploadArquivosComponent {
  readonly arquivos = model<File[]>([]);
  readonly aceitos = input<string[]>([]);
  readonly multiplo = input(false);
  /** Bytes por arquivo. */
  readonly tamanhoMaximo = input<number>();
  readonly tamanhoTotalMaximo = input<number>();
  readonly quantidadeMaxima = input<number>();
  /** 0 a 100 enquanto envia; `null` parado. */
  readonly progresso = input<number | null>(null);
  readonly desabilitado = input(false);
  readonly rotulo = input('Arraste o arquivo ou clique para escolher');
  readonly ajuda = input('');

  protected readonly recusas = signal<string[]>([]);
  protected readonly sobre = signal(false);
  protected readonly bloqueado = computed(() => this.desabilitado() || this.progresso() !== null);
  protected readonly ajudaPadrao = computed(() => {
    const partes = [this.aceitos().join(', ')];
    const maximo = this.tamanhoMaximo();
    if (maximo) partes.push(`até ${formatarBytes(maximo)} por arquivo`);
    const quantidade = this.quantidadeMaxima();
    if (this.multiplo() && quantidade) partes.push(`até ${quantidade} arquivos`);
    const total = this.tamanhoTotalMaximo();
    if (total) partes.push(`${formatarBytes(total)} no total`);
    return partes.filter(Boolean).join(' · ');
  });

  adicionar(novos: File[]): void {
    if (this.bloqueado() || novos.length === 0) return;
    const limites: LimitesArquivo = {
      aceitos: this.aceitos(),
      tamanhoMaximo: this.tamanhoMaximo(),
      tamanhoTotalMaximo: this.tamanhoTotalMaximo(),
      quantidadeMaxima: this.multiplo() ? this.quantidadeMaxima() : 1,
    };
    // Sem `multiplo`, um novo arquivo substitui o anterior.
    const { arquivos, recusas } = filtrarArquivos(
      this.multiplo() ? this.arquivos() : [],
      this.multiplo() ? novos : novos.slice(0, 1),
      limites,
    );
    this.recusas.set(recusas);
    if (arquivos.length) this.arquivos.set(arquivos);
  }

  limpar(): void {
    this.arquivos.set([]);
    this.recusas.set([]);
  }

  protected remover(indice: number): void {
    this.arquivos.set(this.arquivos().filter((_, i) => i !== indice));
  }

  protected escolher(evento: Event): void {
    const campo = evento.target as HTMLInputElement;
    this.adicionar([...(campo.files ?? [])]);
    // Permite escolher de novo o mesmo arquivo.
    campo.value = '';
  }

  protected arrastar(evento: DragEvent): void {
    evento.preventDefault();
    this.sobre.set(!this.bloqueado());
  }

  protected soltar(evento: DragEvent): void {
    evento.preventDefault();
    this.sobre.set(false);
    this.adicionar([...(evento.dataTransfer?.files ?? [])]);
  }

  protected tamanho(arquivo: File): string {
    return formatarBytes(arquivo.size);
  }
}
