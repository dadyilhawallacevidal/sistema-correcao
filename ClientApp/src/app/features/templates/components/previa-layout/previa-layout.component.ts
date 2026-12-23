import { Component, computed, input } from '@angular/core';
import { AvisoComponent } from '@shared/components/aviso';
import { Marcacao, VisualizadorImagemComponent } from '@shared/components/visualizador-imagem';
import { LayoutDetalhe, Posicao } from '../../models/templates.model';
import { bloqueia } from '../../utils/avisos';
import { ROTULO_ORIGEM } from '../../utils/rotulos';

const ROTULO_CAMPO = {
  Qr: 'QR',
  Nome: 'Nome do aluno',
  Matricula: 'Matrícula',
  Turma: 'Turma',
  Unidade: 'Unidade',
};

/**
 * A imagem com as bolhas vem do servidor (`.../previa`); por cima vão a região do QR do
 * JSON do layout e as posições de impressão: as da própria versão, quando desenhada, ou as
 * do template.
 */
@Component({
  selector: 'app-previa-layout',
  imports: [AvisoComponent, VisualizadorImagemComponent],
  templateUrl: './previa-layout.component.html',
  styles: `
    :host {
      display: block;
    }
    .selos {
      display: flex;
      gap: 0.5rem;
    }
    app-aviso {
      display: block;
      margin-bottom: 0.5rem;
    }
    dl {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(150px, 1fr));
      gap: 0.75rem;
      margin: 0 0 1rem;
    }
    dt {
      font-size: var(--fs-xs);
      color: var(--text-2);
    }
    dd {
      margin: 0;
      font-weight: 600;
    }
  `,
})
export class PreviaLayoutComponent {
  readonly detalhe = input.required<LayoutDetalhe | null>();
  readonly previa = input<Blob | null>(null);
  readonly posicoes = input<Posicao[]>([]);

  protected readonly origens = ROTULO_ORIGEM;
  /** Os avisos que impedem publicar este rascunho. */
  protected readonly bloqueios = computed(() => {
    const d = this.detalhe();
    return d?.situacao === 'Rascunho' ? d.avisos.filter(bloqueia) : [];
  });

  /** Os demais: o que já aparece como bloqueio não se repete. */
  protected readonly ressalvas = computed(
    () => this.detalhe()?.avisos.filter((a) => !this.bloqueios().includes(a)) ?? [],
  );

  protected readonly marcacoes = computed<Marcacao[]>(() => {
    const d = this.detalhe();
    if (!d) return [];
    return [
      { id: 'qr', ...d.qr, tipo: 'info', rotulo: 'Região do QR (layout)' },
      ...(d.posicoes ?? this.posicoes())
        .filter((p) => p.campo !== 'Qr')
        .map(({ campo, x, y, largura, altura }) => ({
          id: campo,
          x,
          y,
          largura,
          altura,
          rotulo: ROTULO_CAMPO[campo],
        })),
    ];
  });
}
