import { Component, input } from '@angular/core';

@Component({
  selector: 'app-form-secao',
  template: `
    <section class="card">
      <div class="card-head">
        <h3>{{ titulo() }}</h3>
      </div>
      <div class="card-body"><ng-content /></div>
    </section>
  `,
  styles: `
    :host {
      display: block;
      margin-bottom: 1rem;
    }
  `,
})
export class FormSecaoComponent {
  readonly titulo = input.required<string>();
}
