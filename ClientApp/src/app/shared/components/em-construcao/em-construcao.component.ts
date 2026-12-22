import { Component, input } from '@angular/core';
import { PageHeaderComponent } from '../page-header';

/** Página provisória; o `titulo` chega do `data` da rota (`withComponentInputBinding`). */
@Component({
  selector: 'app-em-construcao',
  imports: [PageHeaderComponent],
  template: `
    <app-page-header [titulo]="titulo()" />
    <div class="card card-body">
      <p><strong>Em construção</strong></p>
      <p class="muted">Esta tela faz parte do piloto e ainda não foi entregue.</p>
    </div>
  `,
})
export class EmConstrucaoComponent {
  readonly titulo = input('Módulo');
}
