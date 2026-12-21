import { FormControl, FormGroup, Validators } from '@angular/forms';
import { LoginRequest } from '@core/models/auth.model';
import { validadoresEmail } from '@shared/forms/validadores';

type LoginControls = {
  [K in keyof Omit<LoginRequest, 'dominio'>]: FormControl<LoginRequest[K]>;
};

export class LoginForm extends FormGroup<LoginControls> {
  constructor() {
    super({
      email: new FormControl('', { nonNullable: true, validators: validadoresEmail }),
      senha: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      manterConectado: new FormControl(false, { nonNullable: true }),
    });
  }

  payload(dominio: string): LoginRequest {
    const valor = this.getRawValue();
    return { ...valor, email: valor.email.trim().toLowerCase(), dominio };
  }
}
