import { FormControl, FormGroup, Validators } from '@angular/forms';
import { IdentificarRequest } from '../models/leitura.model';

export class IdentificarForm extends FormGroup<{
  simuladoId: FormControl<string | null>;
  alunoId: FormControl<string | null>;
}> {
  constructor() {
    super({
      simuladoId: new FormControl<string | null>(null, Validators.required),
      alunoId: new FormControl<string | null>(null, Validators.required),
    });
  }

  payload(versao: number): IdentificarRequest {
    const { simuladoId, alunoId } = this.getRawValue();
    return { simuladoId: simuladoId!, alunoId: alunoId!, versao };
  }
}
