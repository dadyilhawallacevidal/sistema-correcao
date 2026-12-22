import { FormControl, FormGroup } from '@angular/forms';
import { CargaInicialRequest, ConjuntoCargaInicial } from '../models/templates.model';

type CargaInicialControls = { conjunto: FormControl<ConjuntoCargaInicial | ''> };

export class CargaInicialForm extends FormGroup<CargaInicialControls> {
  constructor() {
    super({ conjunto: new FormControl<ConjuntoCargaInicial | ''>('', { nonNullable: true }) });
  }

  /** Sem conjunto, o servidor usa o `slug` do cliente. */
  get payload(): CargaInicialRequest {
    const { conjunto } = this.getRawValue();
    return conjunto ? { conjunto } : {};
  }
}
