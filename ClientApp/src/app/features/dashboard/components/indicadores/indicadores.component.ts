import { Component, input } from '@angular/core';
import { KpiComponent } from '@shared/components/kpi';
import { Indicador } from '../../models/indicadores';

@Component({
  selector: 'app-indicadores',
  imports: [KpiComponent],
  template: `
    @for (i of indicadores(); track i.rotulo) {
      <app-kpi [rotulo]="i.rotulo" [valor]="i.valor" [detalhe]="i.detalhe" [tom]="i.tom" [destaque]="!!i.destaque" />
    }
  `,
  styles: `
    :host {
      display: grid;
      grid-template-columns: repeat(5, minmax(0, 1fr));
      gap: 1rem;
    }
    @media (max-width: 1100px) {
      :host {
        grid-template-columns: repeat(2, minmax(0, 1fr));
      }
    }
    @media (max-width: 820px) {
      :host {
        grid-template-columns: minmax(0, 1fr);
      }
    }
  `,
})
export class IndicadoresComponent {
  readonly indicadores = input.required<Indicador[]>();
}
