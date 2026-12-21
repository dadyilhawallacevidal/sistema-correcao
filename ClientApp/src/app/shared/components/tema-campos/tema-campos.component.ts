import { Component, input } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { mensagemErro } from '@shared/forms/erros';
import { TEMA_PADRAO, Tema } from '@shared/models/tema.model';
import { COR_REGEX, contraste } from '@shared/utils/cor';
import { variaveisDoTema } from '@shared/utils/tema';

type Cor = keyof Tema;

/**
 * Edita o grupo `tema` (`corPrimaria`, `corSecundaria`). Vazio significa
 * herdar de `base` (empresa) ou do padrão da plataforma.
 */
@Component({
  selector: 'app-tema-campos',
  imports: [ReactiveFormsModule],
  templateUrl: './tema-campos.component.html',
  styleUrl: './tema-campos.component.scss',
})
export class TemaCamposComponent {
  readonly formulario = input.required<FormGroup>();
  readonly base = input<Tema>(TEMA_PADRAO);
  readonly rotuloHeranca = input('Usar o padrão da plataforma');

  protected readonly cores: { nome: Cor; rotulo: string }[] = [
    { nome: 'corPrimaria', rotulo: 'Primária (menu)' },
    { nome: 'corSecundaria', rotulo: 'Secundária (destaque)' },
  ];

  constructor() {
    acompanharFormulario(() => this.formulario());
  }

  protected controle(cor: Cor): FormControl<string> {
    return this.formulario().get(cor) as FormControl<string>;
  }

  protected efetiva(cor: Cor): string {
    const valor = this.controle(cor).value;
    return COR_REGEX.test(valor) ? valor : this.base()[cor];
  }

  protected herdar(cor: Cor, marcado: boolean): void {
    this.controle(cor).setValue(marcado ? '' : this.base()[cor]);
    this.controle(cor).markAsDirty();
  }

  protected escolher(cor: Cor, evento: Event): void {
    this.controle(cor).setValue((evento.target as HTMLInputElement).value.toUpperCase());
    this.controle(cor).markAsTouched();
  }

  protected erro(cor: Cor): string {
    return mensagemErro(this.controle(cor));
  }

  protected get razao(): string {
    return contraste(this.efetiva('corPrimaria'), '#ffffff').toFixed(1).replace('.', ',');
  }

  protected get contrasteOk(): boolean {
    return contraste(this.efetiva('corPrimaria'), '#ffffff') >= 4.5;
  }

  protected get previa(): Record<string, string> {
    return variaveisDoTema({
      corPrimaria: this.efetiva('corPrimaria'),
      corSecundaria: this.efetiva('corSecundaria'),
    });
  }
}
