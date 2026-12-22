import {
  AbstractControl,
  FormControl,
  FormGroup,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { CalibracaoValores } from '../models/templates.model';

/** Padrões do contrato (1.2), usados quando o campo fica vazio. */
export const PADROES_CALIBRACAO = {
  limiarMarcada: 0.65,
  limiarDuvidoso: 0.45,
  razaoRasura: 0.85,
  nivelTintaSolida: 128,
  detectarMarcaForaDaBolha: true,
};

type CalibracaoControls = {
  limiarMarcada: FormControl<number | null>;
  limiarDuvidoso: FormControl<number | null>;
  razaoRasura: FormControl<number | null>;
  nivelTintaSolida: FormControl<number | null>;
  detectarMarcaForaDaBolha: FormControl<boolean | null>;
};

function duvidosoMenorQueMarcada(grupo: AbstractControl): ValidationErrors | null {
  const duvidoso = grupo.get('limiarDuvidoso')?.value ?? PADROES_CALIBRACAO.limiarDuvidoso;
  const marcada = grupo.get('limiarMarcada')?.value ?? PADROES_CALIBRACAO.limiarMarcada;
  return duvidoso < marcada ? null : { ordem: true };
}

const faixa = (minimo: number, maximo: number) =>
  new FormControl<number | null>(null, [Validators.min(minimo), Validators.max(maximo)]);

/** Campo vazio (`null`) herda o padrão. */
export class CalibracaoForm extends FormGroup<CalibracaoControls> {
  constructor() {
    super(
      {
        limiarMarcada: faixa(0.3, 0.95),
        limiarDuvidoso: faixa(0.1, 0.9),
        razaoRasura: faixa(0.5, 1),
        nivelTintaSolida: new FormControl<number | null>(null, [
          Validators.min(0),
          Validators.max(255),
          Validators.pattern(/^\d+$/),
        ]),
        detectarMarcaForaDaBolha: new FormControl<boolean | null>(null),
      },
      { validators: duvidosoMenorQueMarcada },
    );
  }

  get mensagemOrdem(): string {
    return this.hasError('ordem')
      ? 'O limiar duvidoso precisa ser menor que o limiar de marcada (vazio vale o padrão).'
      : '';
  }

  carregar(valores: CalibracaoValores): void {
    this.reset(valores);
  }

  herdarTudo(): void {
    this.reset();
    this.markAsDirty();
  }

  get payload(): CalibracaoValores {
    return this.getRawValue();
  }
}
