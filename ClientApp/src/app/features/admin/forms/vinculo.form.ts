import { FormControl, FormGroup } from '@angular/forms';

export class VinculoForm extends FormGroup<{
  clienteId: FormControl<string>;
  unidadeId: FormControl<string>;
}> {
  constructor() {
    super({
      clienteId: new FormControl('', { nonNullable: true }),
      unidadeId: new FormControl('', { nonNullable: true }),
    });
    // A unidade pertence ao cliente: trocar o cliente limpa a escolha.
    this.controls.clienteId.valueChanges.subscribe(() => this.controls.unidadeId.setValue(''));
  }

  /** `null` quando nenhum cliente foi escolhido. */
  get payload(): { clienteId: string; unidadeId: string | null } | null {
    const { clienteId, unidadeId } = this.getRawValue();
    return clienteId ? { clienteId, unidadeId: unidadeId || null } : null;
  }
}
