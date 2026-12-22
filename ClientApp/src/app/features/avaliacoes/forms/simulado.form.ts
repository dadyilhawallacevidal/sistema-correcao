import {
  AbstractControl,
  FormControl,
  FormGroup,
  ValidationErrors,
  Validators,
} from '@angular/forms';
import { validadoresNome } from '@shared/forms/validadores';
import { SimuladoDetalhe, SimuladoPayload } from '../models/avaliacoes.model';

type SimuladoControls = {
  nome: FormControl<string>;
  anoLetivo: FormControl<number | null>;
  periodoInicio: FormControl<string>;
  periodoFim: FormControl<string>;
  turmaIds: FormControl<string[]>;
};

/** `servidor` é a chave que `mensagemErro` exibe com o próprio texto. */
function fimDepoisDoInicio(controle: AbstractControl): ValidationErrors | null {
  const inicio = controle.parent?.get('periodoInicio')?.value as string | undefined;
  const fim = controle.value as string;
  return inicio && fim && fim < inicio
    ? { servidor: 'O fim deve ser igual ou posterior ao início.' }
    : null;
}

const aoMenosUma = (controle: AbstractControl): ValidationErrors | null =>
  (controle.value as string[] | null)?.length
    ? null
    : { servidor: 'Selecione ao menos uma turma.' };

export class SimuladoForm extends FormGroup<SimuladoControls> {
  constructor(anoLetivo = new Date().getFullYear() + 1) {
    super({
      nome: new FormControl('', { nonNullable: true, validators: validadoresNome }),
      anoLetivo: new FormControl(anoLetivo, [
        Validators.required,
        Validators.min(2000),
        Validators.max(2100),
      ]),
      periodoInicio: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      periodoFim: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, fimDepoisDoInicio],
      }),
      turmaIds: new FormControl<string[]>([], { nonNullable: true, validators: [aoMenosUma] }),
    });
    this.controls.periodoInicio.valueChanges.subscribe(() =>
      this.controls.periodoFim.updateValueAndValidity(),
    );
    // Turmas pertencem a um ano letivo: trocar o ano descarta a seleção.
    this.controls.anoLetivo.valueChanges.subscribe(() => this.controls.turmaIds.setValue([]));
  }

  carregar(simulado: SimuladoDetalhe): void {
    this.controls.anoLetivo.setValue(simulado.anoLetivo);
    this.patchValue({
      nome: simulado.nome,
      periodoInicio: simulado.periodoInicio,
      periodoFim: simulado.periodoFim,
      turmaIds: simulado.turmas.map((t) => t.id),
    });
    this.markAsPristine();
  }

  /** Controles do passo "dados básicos". */
  get dados(): AbstractControl[] {
    const c = this.controls;
    return [c.nome, c.anoLetivo, c.periodoInicio, c.periodoFim];
  }

  get payload(): SimuladoPayload {
    const v = this.getRawValue();
    return {
      nome: v.nome.trim(),
      anoLetivo: v.anoLetivo!,
      periodoInicio: v.periodoInicio,
      periodoFim: v.periodoFim,
      turmaIds: v.turmaIds,
    };
  }
}
