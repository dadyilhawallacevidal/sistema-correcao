import { FormControl, FormGroup, Validators } from '@angular/forms';
import { Perfil } from '@core/models/perfil.model';
import { validadoresEmail, validadoresNome } from '@shared/forms/validadores';
import { Usuario, UsuarioPayload } from '../models/admin.model';

type UsuarioControls = {
  nome: FormControl<string>;
  email: FormControl<string>;
  perfil: FormControl<Perfil | ''>;
  empresaId: FormControl<string>;
  ativo: FormControl<boolean>;
};

export class UsuarioForm extends FormGroup<UsuarioControls> {
  private novo = true;

  constructor() {
    super({
      nome: new FormControl('', { nonNullable: true, validators: validadoresNome }),
      email: new FormControl('', { nonNullable: true, validators: validadoresEmail }),
      perfil: new FormControl<Perfil | ''>('', { nonNullable: true, validators: [Validators.required] }),
      empresaId: new FormControl('', { nonNullable: true }),
      ativo: new FormControl(true, { nonNullable: true }),
    });
  }

  /** Ninguém altera o próprio perfil nem o próprio `ativo` (contrato 4, regra 3). */
  carregar(usuario: Usuario, proprio: boolean): void {
    this.novo = false;
    this.controls.empresaId.disable();
    if (proprio) {
      this.controls.perfil.disable();
      this.controls.ativo.disable();
    }
    this.patchValue({
      nome: usuario.nome,
      email: usuario.email,
      perfil: usuario.perfil,
      empresaId: usuario.empresaId ?? '',
      ativo: usuario.ativo,
    });
  }

  get payload(): UsuarioPayload {
    const v = this.getRawValue();
    const corpo: UsuarioPayload = {
      nome: v.nome.trim(),
      email: v.email.trim().toLowerCase(),
      perfil: v.perfil as Perfil,
    };
    if (!this.novo) return { ...corpo, ativo: v.ativo };
    // `empresaId` só é informado pelo AdminGeral; os demais usam a própria.
    return v.empresaId && v.perfil !== 'AdminGeral' ? { ...corpo, empresaId: v.empresaId } : corpo;
  }
}
