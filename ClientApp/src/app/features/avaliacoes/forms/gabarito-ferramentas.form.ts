import {
  AbstractControl,
  FormControl,
  FormGroup,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { validadoresDisciplina } from './prova.form';

type ImportacaoControls = { texto: FormControl<string> };

export class ImportacaoGabaritoForm extends FormGroup<ImportacaoControls> {
  constructor() {
    super({ texto: new FormControl('', { nonNullable: true, validators: [Validators.required] }) });
  }
}

type FaixaControls = {
  de: FormControl<number | null>;
  ate: FormControl<number | null>;
  disciplina: FormControl<string>;
};

const faixaCrescente = (grupo: AbstractControl): ValidationErrors | null => {
  const { de, ate } = grupo.value as { de: number | null; ate: number | null };
  return de && ate && ate < de ? { faixa: true } : null;
};

/** "Questões 1 a 22: Língua Portuguesa", para não digitar linha a linha. */
export class FaixaDisciplinaForm extends FormGroup<FaixaControls> {
  constructor() {
    super(
      {
        de: new FormControl<number | null>(null, [Validators.required, Validators.min(1)]),
        ate: new FormControl<number | null>(null, [Validators.required, Validators.min(1)]),
        disciplina: new FormControl('', { nonNullable: true, validators: validadoresDisciplina }),
      },
      { validators: faixaCrescente },
    );
  }
}
