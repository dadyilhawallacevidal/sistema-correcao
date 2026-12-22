import { FormControl, FormGroup } from '@angular/forms';
import { ParametrosListagem } from '@shared/models/pagina.model';

/* Filtros por seletor (autocomplete), que o `app-consulta` não oferece. */

export class FiltroTurmasForm extends FormGroup<{ unidadeId: FormControl<string | null> }> {
  constructor() {
    super({ unidadeId: new FormControl<string | null>(null) });
  }

  get parametros(): ParametrosListagem {
    return { unidadeId: this.controls.unidadeId.value ?? undefined };
  }
}

export class FiltroAlunosForm extends FormGroup<{
  unidadeId: FormControl<string | null>;
  turmaId: FormControl<string | null>;
}> {
  constructor() {
    super({
      unidadeId: new FormControl<string | null>(null),
      turmaId: new FormControl<string | null>(null),
    });
    // A turma escolhida pode não ser da nova unidade.
    this.controls.unidadeId.valueChanges.subscribe(() =>
      this.controls.turmaId.setValue(null, { emitEvent: false }),
    );
  }

  get parametros(): ParametrosListagem {
    const v = this.getRawValue();
    return { unidadeId: v.unidadeId ?? undefined, turmaId: v.turmaId ?? undefined };
  }
}
