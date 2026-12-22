import { Component, input, output } from '@angular/core';
import { EstadoComponent } from '@shared/components/estado';
import { LayoutResumo, SituacaoTemplate } from '../../models/templates.model';

@Component({
  selector: 'app-versoes-layout',
  imports: [EstadoComponent],
  templateUrl: './versoes-layout.component.html',
  styles: `
    :host {
      display: block;
    }
    tr.selecionada {
      background: var(--brand-tint);
    }
    .nota {
      padding: 0.75rem 1.25rem;
    }
  `,
})
export class VersoesLayoutComponent {
  /** `null` enquanto carrega. */
  readonly versoes = input.required<LayoutResumo[] | null>();
  readonly selecionada = input<number | null>(null);
  readonly situacaoTemplate = input.required<SituacaoTemplate>();
  readonly podeEditar = input(false);

  readonly ver = output<number>();
  readonly publicar = output<number>();
  readonly arquivar = output<number>();
  readonly reextrair = output<number>();

  /** Contrato 2.5: a única publicada de um template ativo não é arquivada. */
  protected podeArquivar(v: LayoutResumo): boolean {
    return (
      v.situacao === 'Rascunho' ||
      (v.situacao === 'Publicada' && this.situacaoTemplate() !== 'Ativo')
    );
  }
}
