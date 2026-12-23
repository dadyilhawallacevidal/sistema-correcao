import { Component, input, output } from '@angular/core';
import { EstadoComponent } from '@shared/components/estado';
import { LayoutResumo, SituacaoTemplate } from '../../models/templates.model';
import { ROTULO_ORIGEM } from '../../utils/rotulos';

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
  /** O master do template é desenhado no sistema: não há extração a partir de arquivo. */
  readonly desenhado = input(false);
  readonly emUso = input(false);
  /** Versão que os avisos impedem de publicar. */
  readonly bloqueada = input<number | null>(null);

  readonly ver = output<number>();
  readonly publicar = output<number>();
  readonly arquivar = output<number>();
  readonly reextrair = output<number>();

  protected readonly origens = ROTULO_ORIGEM;

  /** Por que o rascunho não pode ser publicado; vazio quando pode. */
  protected impedimento(v: LayoutResumo): string {
    if (!v.consistente) return 'O layout diverge do cadastro.';
    if (v.versao === this.bloqueada()) return 'O alinhamento da leitura é fraco.';
    if (v.origem !== 'Desenho') return '';
    if (!this.desenhado()) return 'A origem do master deste template voltou a ser arquivo.';
    return this.emUso() ? 'Template em uso não troca o master.' : '';
  }

  /** Contrato 2.5: a única publicada de um template ativo não é arquivada. */
  protected podeArquivar(v: LayoutResumo): boolean {
    return (
      v.situacao === 'Rascunho' ||
      (v.situacao === 'Publicada' && this.situacaoTemplate() !== 'Ativo')
    );
  }
}
