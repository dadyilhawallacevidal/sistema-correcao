import { Component, inject, input, output } from '@angular/core';
import { ToastService } from '@shared/services/toast.service';
import { MarcaComponent } from '../marca';

export const TIPOS_LOGO = ['image/png', 'image/jpeg', 'image/svg+xml'];
export const TAMANHO_MAXIMO_LOGO = 1_048_576;

/** Validação local só antecipa a resposta: o servidor detecta o tipo pelo conteúdo. */
export function problemaDaLogo(arquivo: { type: string; size: number }): string | null {
  if (!TIPOS_LOGO.includes(arquivo.type)) return 'Envie uma imagem PNG, JPEG ou SVG.';
  if (arquivo.size > TAMANHO_MAXIMO_LOGO) return 'A logo deve ter no máximo 1 MB.';
  return null;
}

@Component({
  selector: 'app-logo-upload',
  imports: [MarcaComponent],
  template: `
    <div class="grade">
      <label class="area">
        <strong>Enviar logo</strong>
        <span>PNG, JPEG ou SVG · máx. 1 MB · até 2000 × 2000 px</span>
        <input type="file" accept=".png,.jpg,.jpeg,.svg" (change)="escolher($event)" />
      </label>
      <div class="row">
        <div class="amostra escura">
          <app-marca [nome]="nome()" [logoUrl]="logoUrl()" />
          <small>menu</small>
        </div>
        <div class="amostra">
          <app-marca [nome]="nome()" [logoUrl]="logoUrl()" />
          <small>login e PDF</small>
        </div>
        @if (logoUrl()) {
          <button type="button" class="btn btn-sm btn-secondary" (click)="remover.emit()">Remover logo</button>
        }
      </div>
    </div>
  `,
  styles: `
    .grade {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
      gap: 1rem;
      align-items: center;
    }
    .area {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.5rem;
      text-align: center;
      border: 2px dashed var(--border-strong);
      border-radius: var(--radius-lg);
      padding: 1.25rem;
      background: var(--surface-subtle);
      color: var(--text-2);
      cursor: pointer;
    }
    input {
      max-width: 100%;
    }
    .amostra {
      display: flex;
      flex-direction: column;
      align-items: center;
      gap: 0.5rem;
      padding: 1rem;
      border: 1px solid var(--border);
      border-radius: var(--radius-md);
      --marca-tamanho: 48px;
    }
    .escura {
      background: var(--brand-primary);
      color: var(--on-brand);
    }
    .escura small {
      color: var(--on-brand);
    }
  `,
})
export class LogoUploadComponent {
  readonly nome = input.required<string>();
  readonly logoUrl = input<string | null>(null);
  readonly enviar = output<File>();
  readonly remover = output<void>();
  private readonly toast = inject(ToastService);

  protected escolher(evento: Event): void {
    const campo = evento.target as HTMLInputElement;
    const arquivo = campo.files?.[0];
    campo.value = '';
    if (!arquivo) return;
    const problema = problemaDaLogo(arquivo);
    if (problema) this.toast.erro(problema);
    else this.enviar.emit(arquivo);
  }
}
