import { Component, input, output } from '@angular/core';
import { AvisoComponent } from '@shared/components/aviso';
import { VisualizadorImagemComponent } from '@shared/components/visualizador-imagem';
import { AvisoDeLayout } from '../../../models/desenho.model';

/** A imagem que o servidor desenha, do rascunho salvo ou de uma versão gerada. */
@Component({
  selector: 'app-previa-desenho',
  imports: [AvisoComponent, VisualizadorImagemComponent],
  template: `
    <section class="card" aria-label="Prévia">
      <div class="card-head">
        <h3>{{ titulo() }}</h3>
        <button type="button" class="btn btn-sm btn-ghost" (click)="fechar.emit()">
          Fechar prévia
        </button>
      </div>
      <div class="card-body">
        @for (a of avisos(); track $index) {
          <app-aviso tipo="warning">{{ a.mensagem }}</app-aviso>
        }
        @if (imagem()) {
          <app-visualizador-imagem
            [imagem]="imagem()"
            [larguraReferencia]="2480"
            [descricao]="titulo()"
          />
        } @else {
          <p class="muted">Gerando a prévia…</p>
        }
      </div>
    </section>
  `,
  styles: `
    :host {
      display: block;
    }
    app-visualizador-imagem {
      display: block;
      max-width: 40rem;
      margin: 0 auto;
    }
  `,
})
export class PreviaDesenhoComponent {
  readonly titulo = input.required<string>();
  readonly imagem = input<Blob | null>(null);
  readonly avisos = input<AvisoDeLayout[]>([]);
  readonly fechar = output<void>();
}
