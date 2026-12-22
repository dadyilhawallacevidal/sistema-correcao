import { FormControl, FormGroup, Validators } from '@angular/forms';
import { Turma, TurmaPayload, Turno } from '../models/cadastros.model';

/** `required` sozinho aceita texto só com espaços. */
const texto = (maximo: number) => [
  Validators.required,
  Validators.pattern(/\S/),
  Validators.maxLength(maximo),
];

type TurmaControls = {
  unidadeId: FormControl<string | null>;
  anoLetivo: FormControl<number | null>;
  serie: FormControl<string>;
  nome: FormControl<string>;
  turno: FormControl<Turno>;
  /** Não aparece na tela: a situação muda por desativar/reativar. */
  ativo: FormControl<boolean>;
};

export class TurmaForm extends FormGroup<TurmaControls> {
  constructor() {
    super({
      unidadeId: new FormControl<string | null>(null, [Validators.required]),
      anoLetivo: new FormControl<number | null>(null, [
        Validators.required,
        Validators.min(2000),
        Validators.max(2100),
      ]),
      serie: new FormControl('', { nonNullable: true, validators: texto(40) }),
      nome: new FormControl('', { nonNullable: true, validators: texto(30) }),
      turno: new FormControl<Turno>('Matutino', { nonNullable: true }),
      ativo: new FormControl(true, { nonNullable: true }),
    });
  }

  carregar(turma: Turma): void {
    const { unidadeId, anoLetivo, serie, nome, turno, ativo } = turma;
    this.patchValue({ unidadeId, anoLetivo, serie, nome, turno, ativo });
    // Contrato 1.1: a unidade da turma é imutável.
    this.controls.unidadeId.disable();
  }

  fixarUnidade(unidadeId: string): void {
    this.controls.unidadeId.setValue(unidadeId);
    this.controls.unidadeId.disable();
  }

  get payload(): TurmaPayload {
    const v = this.getRawValue();
    return {
      unidadeId: v.unidadeId!,
      anoLetivo: v.anoLetivo!,
      serie: v.serie.trim(),
      nome: v.nome.trim(),
      turno: v.turno,
      ativo: v.ativo,
    };
  }
}
