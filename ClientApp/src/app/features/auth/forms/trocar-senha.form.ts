import { AbstractControl, FormControl, FormGroup, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { TrocarSenhaRequest } from '@core/models/auth.model';
import { politicaSenha } from '@shared/forms/validadores';

interface TrocarSenhaControls {
  senhaAtual: FormControl<string>;
  novaSenha: FormControl<string>;
  confirmacao: FormControl<string>;
}

export class TrocarSenhaForm extends FormGroup<TrocarSenhaControls> {
  constructor() {
    super({
      senhaAtual: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      novaSenha: new FormControl('', { nonNullable: true }),
      confirmacao: new FormControl('', { nonNullable: true }),
    });
    // Validadores que comparam campos ficam no próprio controle, para a
    // mensagem aparecer junto dele.
    this.controls.novaSenha.addValidators([Validators.required, politicaSenha, this.difereDaAtual]);
    this.controls.confirmacao.addValidators([Validators.required, this.igualANova]);
    this.controls.senhaAtual.valueChanges.subscribe(() => this.controls.novaSenha.updateValueAndValidity());
    this.controls.novaSenha.valueChanges.subscribe(() => this.controls.confirmacao.updateValueAndValidity());
  }

  get payload(): TrocarSenhaRequest {
    const { senhaAtual, novaSenha } = this.getRawValue();
    return { senhaAtual, novaSenha };
  }

  private readonly difereDaAtual: ValidatorFn = (c: AbstractControl): ValidationErrors | null =>
    c.value && c.value === this.controls?.senhaAtual.value ? { igualAtual: true } : null;

  private readonly igualANova: ValidatorFn = (c: AbstractControl): ValidationErrors | null =>
    c.value && c.value !== this.controls?.novaSenha.value ? { diferente: true } : null;
}
