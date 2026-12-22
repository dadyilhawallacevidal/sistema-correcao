import { FormControl, FormGroup } from '@angular/forms';

/** Filtros de simulado e turma, espelhados na query da URL. */
export class FiltroLeituraForm extends FormGroup<{
  simuladoId: FormControl<string | null>;
  turmaId: FormControl<string | null>;
}> {
  constructor() {
    super({
      simuladoId: new FormControl<string | null>(null),
      turmaId: new FormControl<string | null>(null),
    });
  }

  carregar(simuladoId?: string, turmaId?: string): void {
    this.patchValue(
      { simuladoId: simuladoId ?? null, turmaId: turmaId ?? null },
      { emitEvent: false },
    );
  }

  /** `null` tira o parâmetro da URL. */
  get parametros(): { simuladoId: string | null; turmaId: string | null } {
    return this.getRawValue();
  }
}
