import { Component, inject, input, output } from '@angular/core';
import {
  EditorDesenho,
  PASSOS_DE_ENCAIXE_MM,
  ZOOM_MAXIMO,
  ZOOM_MINIMO,
} from '../../estado/editor-desenho';

/** Desfazer, encaixe, zoom e as ações do desenho (salvar, prévia, partir de, renderizar). */
@Component({
  selector: 'app-barra-editor',
  templateUrl: './barra-editor.component.html',
  styleUrl: './barra-editor.component.scss',
})
export class BarraEditorComponent {
  readonly revisao = input.required<number>();
  readonly salvando = input(false);
  readonly gerando = input(false);
  /** Template em uso: salva o rascunho, mas não gera versão. */
  readonly emUso = input(false);
  readonly salvar = output<void>();
  readonly verPrevia = output<void>();
  readonly partir = output<void>();
  readonly renderizar = output<void>();

  protected readonly editor = inject(EditorDesenho);
  protected readonly passos = PASSOS_DE_ENCAIXE_MM;
  protected readonly zoomMinimo = ZOOM_MINIMO;
  protected readonly zoomMaximo = ZOOM_MAXIMO;

  protected valorDe(evento: Event): number {
    return Number((evento.target as HTMLInputElement | HTMLSelectElement).value);
  }

  protected marcado(evento: Event): boolean {
    return (evento.target as HTMLInputElement).checked;
  }
}
