import { FormControl, FormGroup } from '@angular/forms';

export interface SelecaoResultados {
  simuladoId?: string;
  unidadeId?: string;
  turmaId?: string;
}

type Controles = { [K in keyof Required<SelecaoResultados>]: FormControl<string | null> };

/** Recorte da tela de resultados; os valores são os query params da rota. */
export class ResultadosFiltroForm extends FormGroup<Controles> {
  constructor() {
    super({
      simuladoId: new FormControl<string | null>(null),
      unidadeId: new FormControl<string | null>(null),
      turmaId: new FormControl<string | null>(null),
    });
  }

  /** Espelha a rota sem disparar `valueChanges`. */
  carregar(selecao: SelecaoResultados): void {
    this.setValue(
      {
        simuladoId: selecao.simuladoId ?? null,
        unidadeId: selecao.unidadeId ?? null,
        turmaId: selecao.turmaId ?? null,
      },
      { emitEvent: false },
    );
  }

  /** Só o que está preenchido. */
  get selecao(): SelecaoResultados {
    return Object.fromEntries(Object.entries(this.getRawValue()).filter(([, v]) => !!v));
  }
}
