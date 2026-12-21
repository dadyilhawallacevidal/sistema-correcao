import { Component } from '@angular/core';

@Component({
  selector: 'app-form-acoes',
  template: `<ng-content />`,
  styles: `
    :host {
      display: flex;
      justify-content: flex-end;
      gap: 0.5rem;
      flex-wrap: wrap;
      margin-bottom: 1rem;
    }
  `,
})
export class FormAcoesComponent {}
