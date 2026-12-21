import { FormControl, FormGroup, Validators } from '@angular/forms';
import { validadoresNome } from '@shared/forms/validadores';
import { vazioNulo } from '@shared/utils/texto';
import { Unidade, UnidadePayload } from '../models/admin.model';

type UnidadeControls = {
  nome: FormControl<string>;
  codigoInep: FormControl<string>;
  distrito: FormControl<string>;
  ativo: FormControl<boolean>;
};

export class UnidadeForm extends FormGroup<UnidadeControls> {
  constructor() {
    super({
      nome: new FormControl('', { nonNullable: true, validators: validadoresNome }),
      codigoInep: new FormControl('', { nonNullable: true, validators: [Validators.pattern(/^\d{8}$/)] }),
      distrito: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(100)] }),
      ativo: new FormControl(true, { nonNullable: true }),
    });
  }

  carregar(unidade: Unidade): void {
    this.patchValue({
      nome: unidade.nome,
      codigoInep: unidade.codigoInep ?? '',
      distrito: unidade.distrito ?? '',
      ativo: unidade.ativo,
    });
  }

  get payload(): UnidadePayload {
    const v = this.getRawValue();
    return {
      nome: v.nome.trim(),
      codigoInep: vazioNulo(v.codigoInep),
      distrito: vazioNulo(v.distrito),
      ativo: v.ativo,
    };
  }
}
