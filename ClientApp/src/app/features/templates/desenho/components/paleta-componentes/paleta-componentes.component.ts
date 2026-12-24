import { CdkDrag, CdkDragEnd, CdkDropList } from '@angular/cdk/drag-drop';
import { Component, computed, inject, output, signal } from '@angular/core';
import { ImagemDoDesenho } from '../../../models/desenho.model';
import { EditorDesenho } from '../../estado/editor-desenho';
import { ItemDaPaleta, PALETA } from '../../utils/elementos';
import { ImagensDoTemplateComponent } from '../imagens-do-template';

export interface SolturaDaPaleta {
  item: ItemDaPaleta;
  clientX: number;
  clientY: number;
}

/**
 * Componentes do cartão. Arraste para a página ou clique para inserir na posição padrão
 * (também pelo teclado).
 */
@Component({
  selector: 'app-paleta-componentes',
  imports: [CdkDrag, CdkDropList, ImagensDoTemplateComponent],
  templateUrl: './paleta-componentes.component.html',
  styleUrl: './paleta-componentes.component.scss',
})
export class PaletaComponentesComponent {
  readonly soltar = output<SolturaDaPaleta>();

  protected readonly editor = inject(EditorDesenho);
  private arrastou = false;
  /** A imagem precisa ser escolhida: o botão abre o painel em vez de inserir. */
  protected readonly comImagens = signal(false);

  protected readonly grupos = computed(() => {
    const perfil = this.editor.perfil();
    const leitura = this.editor.somenteLeitura();
    return PALETA.map((g) => ({
      grupo: g.grupo,
      itens: g.itens.map((item) => {
        const bloqueio =
          item.tipo === 'CodigoDeficiencia' && !perfil.letrasCodigo
            ? 'O template não tem letras de código de deficiência.'
            : item.tipo === 'QuadroDeFlags' && !perfil.flags.length
              ? 'O template não tem flags.'
              : '';
        return { item, bloqueio, desabilitado: leitura || !!bloqueio };
      }),
    }));
  });

  protected inserirImagem(imagem: ImagemDoDesenho): void {
    this.editor.inserir({ chave: 'imagem', tipo: 'Imagem', rotulo: 'Imagem', imagem });
  }

  protected clicar(item: ItemDaPaleta): void {
    // O fim de um arraste também dispara `click` no botão.
    if (this.arrastou) {
      this.arrastou = false;
      return;
    }
    this.editor.inserir(item);
  }

  protected iniciarArraste(): void {
    this.arrastou = true;
  }

  aoSoltar(
    item: ItemDaPaleta,
    evento: Pick<CdkDragEnd, 'dropPoint'> & { source: { reset(): void } },
  ): void {
    evento.source.reset();
    this.soltar.emit({ item, clientX: evento.dropPoint.x, clientY: evento.dropPoint.y });
    setTimeout(() => (this.arrastou = false));
  }
}
