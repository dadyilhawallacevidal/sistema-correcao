import { Component, inject, input, output } from '@angular/core';
import { RouterLink } from '@angular/router';
import { AvisoComponent } from '@shared/components/aviso';
import { LayoutDetalhe } from '../../../models/templates.model';
import { EditorDesenho } from '../../estado/editor-desenho';

/**
 * Avisos do topo do editor: falha ao carregar, somente leitura, limites do documento, recusas do
 * servidor e a versão gerada.
 */
@Component({
  selector: 'app-avisos-editor',
  imports: [RouterLink, AvisoComponent],
  templateUrl: './avisos-editor.component.html',
  styleUrl: './avisos-editor.component.scss',
})
export class AvisosEditorComponent {
  readonly templateId = input.required<string>();
  readonly falhaAoCarregar = input('');
  readonly motivoDeLeitura = input('');
  readonly emUso = input(false);
  readonly conflito = input(false);
  readonly erros = input<string[]>([]);
  readonly versaoGerada = input<LayoutDetalhe | null>(null);
  readonly tentarNovamente = output<void>();
  readonly recarregar = output<void>();
  readonly verVersao = output<LayoutDetalhe>();

  protected readonly editor = inject(EditorDesenho);
}
