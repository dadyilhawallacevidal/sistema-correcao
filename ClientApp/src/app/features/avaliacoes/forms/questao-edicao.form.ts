import { FormControl, FormGroup, Validators } from '@angular/forms';
import { vazioNulo } from '@shared/utils/texto';
import { Letra, ProvaQuestao, QuestaoPatch } from '../models/avaliacoes.model';
import { validadoresAssunto, validadoresDisciplina, validadoresPeso } from './prova.form';

type QuestaoEdicaoControls = {
  gabarito: FormControl<Letra | null>;
  disciplina: FormControl<string>;
  assunto: FormControl<string>;
  peso: FormControl<number | null>;
  anulada: FormControl<boolean>;
  motivo: FormControl<string>;
};

/** Edição de uma questão depois de iniciada a aplicação (`PATCH`, motivo obrigatório). */
export class QuestaoEdicaoForm extends FormGroup<QuestaoEdicaoControls> {
  private original: ProvaQuestao | null = null;

  constructor() {
    super({
      gabarito: new FormControl<Letra | null>(null, [Validators.required]),
      disciplina: new FormControl('', { nonNullable: true, validators: validadoresDisciplina }),
      assunto: new FormControl('', { nonNullable: true, validators: validadoresAssunto }),
      peso: new FormControl<number | null>(null),
      anulada: new FormControl(false, { nonNullable: true }),
      motivo: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.minLength(3), Validators.maxLength(500)],
      }),
    });
  }

  /** `comPeso`: a prova usa pesos, então ele é obrigatório; sem pesos, não se edita. */
  carregar(questao: ProvaQuestao, comPeso: boolean): void {
    this.original = questao;
    const peso = this.controls.peso;
    peso.setValidators(comPeso ? [Validators.required, ...validadoresPeso] : []);
    this.reset({
      gabarito: questao.gabarito,
      disciplina: questao.disciplina,
      assunto: questao.assunto ?? '',
      peso: questao.peso,
      anulada: questao.anulada,
      motivo: '',
    });
    peso.updateValueAndValidity();
  }

  /** Só os campos alterados; `null` se nada mudou. */
  get patch(): QuestaoPatch | null {
    const original = this.original!;
    const v = this.getRawValue();
    const patch: QuestaoPatch = {};
    if (v.gabarito && v.gabarito !== original.gabarito) patch.gabarito = v.gabarito;
    if (v.disciplina.trim() !== original.disciplina) patch.disciplina = v.disciplina.trim();
    if (vazioNulo(v.assunto) !== original.assunto) patch.assunto = vazioNulo(v.assunto);
    if (v.peso !== original.peso) patch.peso = v.peso;
    if (v.anulada !== original.anulada) patch.anulada = v.anulada;
    return Object.keys(patch).length ? { ...patch, motivo: v.motivo.trim() } : null;
  }
}
