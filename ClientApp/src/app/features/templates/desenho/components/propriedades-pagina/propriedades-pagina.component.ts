import { Component, computed, inject, linkedSignal, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { ImagemDoDesenho, TipoDeFundo } from '../../../models/desenho.model';
import { EditorDesenho } from '../../estado/editor-desenho';
import {
  FundoForm,
  MARCA_PADRAO,
  MarcaForm,
  OPACIDADE_DO_FUNDO,
  tipoDeFundo,
} from '../../forms/pagina.form';
import { luminancia } from '../../utils/geometria';
import { ImagensDoTemplateComponent } from '../imagens-do-template';

/** Fundo e marca d'água, com desfazer e refazer pelo estado do editor. */
@Component({
  selector: 'app-propriedades-pagina',
  imports: [ReactiveFormsModule, AvisoComponent, DynamicFormComponent, ImagensDoTemplateComponent],
  templateUrl: './propriedades-pagina.component.html',
  styleUrl: './propriedades-pagina.component.scss',
})
export class PropriedadesPaginaComponent {
  protected readonly editor = inject(EditorDesenho);
  private readonly pagina = computed(() => this.editor.documento().pagina);
  protected readonly fundo = computed(() => this.pagina().fundo);
  protected readonly marca = computed(() => this.pagina().marcaDagua);

  /** "Imagem" sem imagem só existe na tela; uma mudança no documento a descarta. */
  private readonly tipo = linkedSignal<TipoDeFundo>(() => tipoDeFundo(this.pagina()));
  protected readonly escolhendoFundo = linkedSignal(
    () => this.tipo() === 'imagem' && !this.fundo()?.imagemId,
  );
  protected readonly escolhendoMarca = signal(false);

  readonly formularioDoFundo = computed(() => {
    const form = new FundoForm(this.tipo(), this.fundo() ?? undefined);
    if (this.editor.somenteLeitura()) form.disable();
    return form;
  });
  readonly formularioDaMarca = computed(() => {
    const marca = this.marca();
    if (!marca) return null;
    const form = new MarcaForm(marca);
    if (this.editor.somenteLeitura()) form.disable();
    return form;
  });

  protected readonly corEscura = computed(() => {
    const fundo = this.fundo();
    return fundo?.tipo === 'cor' && luminancia(fundo.cor ?? '#ffffff') < 0.85;
  });

  aplicarFundo(): void {
    if (this.editor.somenteLeitura()) return;
    const form = this.formularioDoFundo();
    const tipo = form.tipoEscolhido;
    const atual = this.fundo();
    const fundo = form.fundo(atual?.tipo === 'imagem' ? atual.imagemId : undefined);
    if (fundo !== undefined) this.editor.definirFundo(fundo);
    else if (tipo !== this.tipo()) this.tipo.set(tipo);
    else form.markAllAsTouched();
  }

  aplicarMarca(): void {
    const form = this.formularioDaMarca();
    if (!form || this.editor.somenteLeitura()) return;
    const marca = form.valor();
    if (marca) this.editor.definirMarcaDagua(marca);
    else form.markAllAsTouched();
  }

  /** O seletor de cor do navegador; o `change` que sobe aplica. */
  protected escolherCor(evento: Event): void {
    this.formularioDoFundo().controls['cor']?.setValue((evento.target as HTMLInputElement).value);
  }

  protected usarNoFundo(imagem: ImagemDoDesenho): void {
    const opacidade = this.fundo()?.opacidade ?? OPACIDADE_DO_FUNDO;
    this.editor.definirFundo({ tipo: 'imagem', imagemId: imagem.imagemId, opacidade });
    this.escolhendoFundo.set(false);
  }

  protected usarNaMarca(imagem: ImagemDoDesenho): void {
    this.editor.definirMarcaDagua({
      ...(this.marca() ?? MARCA_PADRAO),
      imagemId: imagem.imagemId,
    });
    this.escolhendoMarca.set(false);
  }
}
