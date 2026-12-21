import { Component, input } from '@angular/core';

@Component({
  selector: 'app-page-header',
  template: `
    <div class="cabeca">
      <div>
        <h1>{{ titulo() }}</h1>
        @if (descricao()) {
          <p>{{ descricao() }}</p>
        }
      </div>
      <div class="row"><ng-content /></div>
    </div>
  `,
  styles: `
    .cabeca {
      display: flex;
      align-items: flex-end;
      justify-content: space-between;
      gap: 1rem;
      margin-bottom: 1.25rem;
      flex-wrap: wrap;
    }
    p {
      color: var(--text-2);
      margin: 0.25rem 0 0;
    }
  `,
})
export class PageHeaderComponent {
  readonly titulo = input.required<string>();
  readonly descricao = input('');
}
