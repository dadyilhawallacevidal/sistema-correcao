import { Component, computed, input } from '@angular/core';
import { environment } from '@env/environment';
import { sigla } from '@shared/utils/texto';
import { urlArquivo } from '@shared/utils/url';

/** Logo da empresa/cliente/pessoa; sem imagem, as iniciais. */
@Component({
  selector: 'app-marca',
  template: `
    @if (url(); as src) {
      <img [src]="src" [alt]="'Logo ' + nome()" />
    } @else {
      <span aria-hidden="true">{{ iniciais() }}</span>
    }
  `,
  styles: `
    :host {
      display: grid;
      place-items: center;
      flex: none;
      overflow: hidden;
      width: var(--marca-tamanho, 36px);
      height: var(--marca-tamanho, 36px);
      border-radius: var(--marca-raio, var(--radius-sm));
      background: var(--marca-fundo, var(--brand-tint));
      color: var(--marca-cor, var(--brand-primary));
      font-family: var(--font-ui);
      font-weight: 700;
      font-size: calc(var(--marca-tamanho, 36px) * 0.36);
    }
    img {
      width: 100%;
      height: 100%;
      object-fit: contain;
      background: #fff;
    }
  `,
})
export class MarcaComponent {
  readonly nome = input.required<string>();
  readonly logoUrl = input<string | null | undefined>(null);
  protected readonly url = computed(() => urlArquivo(this.logoUrl(), environment.apiUrl));
  protected readonly iniciais = computed(() => sigla(this.nome()));
}
