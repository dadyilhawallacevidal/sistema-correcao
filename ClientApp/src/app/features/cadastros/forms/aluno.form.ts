import {
  AbstractControl,
  FormControl,
  FormGroup,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { vazioNulo } from '@shared/utils/texto';
import { Aluno, AlunoPayload, MATRICULA_REGEX, SituacaoAluno } from '../models/cadastros.model';

const DATA_MINIMA = '1900-01-01';

/** Data de hoje no fuso do navegador, em `AAAA-MM-DD`. */
export function hoje(): string {
  const d = new Date();
  const doisDigitos = (n: number) => String(n).padStart(2, '0');
  return `${d.getFullYear()}-${doisDigitos(d.getMonth() + 1)}-${doisDigitos(d.getDate())}`;
}

/** Contrato 1.1: entre 1900 e hoje. */
export function dataNascimentoValida(controle: AbstractControl): ValidationErrors | null {
  const valor = (controle.value as string | null) ?? '';
  if (!valor) return null;
  if (valor < DATA_MINIMA) return { min: { min: '01/01/1900' } };
  return valor > hoje() ? { max: { max: 'a data de hoje' } } : null;
}

/** Efeito de cada situação no piloto (contrato 1.1; RN-08). */
export const EFEITO_SITUACAO: Record<SituacaoAluno, string> = {
  Ativo: 'Recebe cartão e entra na lista de presença.',
  Transferido: 'Fica fora dos cartões e da lista de presença.',
  Abandono: 'Fica fora dos cartões e da lista de presença.',
  Deficiente:
    'Recebe cartão e entra na lista de presença. O que impede a nota são as marcações do quadro do aplicador.',
};

type AlunoControls = {
  matricula: FormControl<string>;
  nome: FormControl<string>;
  dataNascimento: FormControl<string>;
  turmaId: FormControl<string | null>;
  situacao: FormControl<SituacaoAluno>;
  /** Não aparece na tela: muda por desativar/reativar. */
  ativo: FormControl<boolean>;
};

export class AlunoForm extends FormGroup<AlunoControls> {
  constructor() {
    super({
      matricula: new FormControl('', {
        nonNullable: true,
        validators: [
          Validators.required,
          Validators.maxLength(20),
          Validators.pattern(MATRICULA_REGEX),
        ],
      }),
      nome: new FormControl('', {
        nonNullable: true,
        validators: [
          Validators.required,
          Validators.pattern(/\S/),
          Validators.minLength(3),
          Validators.maxLength(150),
        ],
      }),
      dataNascimento: new FormControl('', {
        nonNullable: true,
        validators: [dataNascimentoValida],
      }),
      turmaId: new FormControl<string | null>(null, [Validators.required]),
      situacao: new FormControl<SituacaoAluno>('Ativo', { nonNullable: true }),
      ativo: new FormControl(true, { nonNullable: true }),
    });
  }

  carregar(aluno: Aluno): void {
    const { matricula, nome, turmaId, situacao, ativo } = aluno;
    this.patchValue({
      matricula,
      nome,
      dataNascimento: aluno.dataNascimento ?? '',
      turmaId,
      situacao,
      ativo,
    });
  }

  get payload(): AlunoPayload {
    const v = this.getRawValue();
    return {
      matricula: v.matricula.trim(),
      nome: v.nome.trim(),
      dataNascimento: vazioNulo(v.dataNascimento),
      turmaId: v.turmaId!,
      situacao: v.situacao,
      ativo: v.ativo,
    };
  }
}
