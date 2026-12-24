import { Component, computed, inject } from '@angular/core';
import { AbstractControl, ReactiveFormsModule } from '@angular/forms';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { EditorDesenho } from '../../estado/editor-desenho';
import { CartaoForm, QuadroDeFlagsForm, formularioDoElemento } from '../../forms/propriedades.form';
import { NOME_DO_TIPO, nomeDoElemento } from '../../utils/elementos';
import { PropriedadesPaginaComponent } from '../propriedades-pagina';

/**
 * Propriedades do componente selecionado; sem seleção, as do cartão. Cada alteração vale um
 * passo do histórico e é aplicada ao sair do campo (ou Enter).
 */
@Component({
  selector: 'app-painel-propriedades',
  imports: [
    ReactiveFormsModule,
    AvisoComponent,
    DynamicFormComponent,
    PropriedadesPaginaComponent,
  ],
  templateUrl: './painel-propriedades.component.html',
  styleUrl: './painel-propriedades.component.scss',
})
export class PainelPropriedadesComponent {
  protected readonly editor = inject(EditorDesenho);
  protected readonly elemento = this.editor.selecionado;
  protected readonly titulo = computed(() => {
    const e = this.elemento();
    return e ? nomeDoElemento(e) : 'Cartão';
  });
  protected readonly tipo = computed(() => {
    const e = this.elemento();
    return e ? NOME_DO_TIPO[e.tipo] : '';
  });

  /** Recriado a cada seleção ou alteração do documento, sempre com os valores atuais. */
  readonly formulario = computed(() => {
    const e = this.elemento();
    const form = e
      ? formularioDoElemento(e, this.editor.perfil())
      : new CartaoForm(this.editor.documento().bolha);
    if (this.editor.somenteLeitura()) form.disable();
    return form;
  });
  protected readonly quadro = computed(() => {
    const f = this.formulario();
    return f instanceof QuadroDeFlagsForm ? f : null;
  });

  aplicar(): void {
    const form = this.formulario();
    if (this.editor.somenteLeitura()) return;
    form.normalizar();
    if (form.invalid) {
      form.markAllAsTouched();
      return;
    }
    const e = this.elemento();
    if (e) this.editor.atualizar(e.id, form.alteracoes());
    else this.editor.atualizarBolha(form.alteracoes());
  }

  /** Os controles de cor do formulário, cada um com o seu seletor do navegador. */
  protected readonly cores = computed(() => {
    const form = this.formulario();
    return form.campos
      .filter((c) => c.nome.startsWith('cor'))
      .map((c) => ({
        nome: c.nome,
        rotulo: c.rotulo.replace(' (#rrggbb)', ''),
        controle: form.controls[c.nome],
      }));
  });

  /** O `change` sobe até o `section`, que aplica. */
  protected escolherCor(controle: AbstractControl, evento: Event): void {
    controle.setValue((evento.target as HTMLInputElement).value);
  }

  protected incluirItem(): void {
    const id = this.elemento()?.id;
    const usados = this.editor
      .documento()
      .elementos.flatMap((e) =>
        e.tipo === 'QuadroDeFlags' && e.id !== id ? e.itens.map((i) => i.nome) : [],
      );
    this.quadro()?.incluir(usados);
    this.aplicar();
  }

  protected removerItem(indice: number): void {
    this.quadro()?.remover(indice);
    this.aplicar();
  }
}
