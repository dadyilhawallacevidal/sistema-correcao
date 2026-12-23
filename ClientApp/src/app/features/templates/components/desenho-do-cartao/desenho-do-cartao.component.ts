import { Component, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AvisoComponent } from '@shared/components/aviso';
import { TemplateDetalhe } from '../../models/templates.model';

/** No lugar do envio de master e da extração quando o cartão é desenhado no sistema. */
@Component({
  selector: 'app-desenho-do-cartao',
  imports: [RouterLink, AvisoComponent],
  template: `
    <section class="card">
      <div class="card-head">
        <h3>Cartão desenhado no sistema</h3>
        <span
          class="pill"
          [class.pill-success]="template().temMaster"
          [class.pill-warning]="!template().temMaster"
        >
          {{ template().temMaster ? 'Com master' : 'Sem master' }}
        </span>
      </div>
      <div class="card-body">
        @if (template().emUso) {
          <app-aviso tipo="warning">
            Template em uso: não gera versão nova. Copie o desenho para um template novo.
          </app-aviso>
        }
        <p class="muted">
          O master, a geometria de leitura e as posições dos campos saem do desenho.
          {{
            template().temDesenho
              ? 'O master muda quando uma versão gerada é publicada.'
              : 'Ainda não há desenho salvo.'
          }}
        </p>
        <a
          class="btn"
          [class.btn-primary]="podeEditar()"
          [class.btn-secondary]="!podeEditar()"
          [routerLink]="['/templates', template().id, 'desenho']"
        >
          {{ podeEditar() ? 'Abrir editor' : 'Ver desenho' }}
        </a>
      </div>
    </section>
  `,
  styles: `
    :host {
      display: block;
    }
  `,
})
export class DesenhoDoCartaoComponent {
  readonly template = input.required<TemplateDetalhe>();
  readonly podeEditar = input(false);
}
