import { Component, input } from '@angular/core';

@Component({
  selector: 'app-aviso',
  template: `<div class="alert alert-{{ tipo() }}" [attr.role]="tipo() === 'danger' ? 'alert' : 'note'"><ng-content /></div>`,
  styles: `
    :host {
      display: block;
      margin-bottom: 1rem;
    }
  `,
})
export class AvisoComponent {
  readonly tipo = input<'info' | 'warning' | 'danger'>('info');
}
