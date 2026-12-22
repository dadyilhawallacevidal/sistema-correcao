import { FormControl, FormGroup, Validators } from '@angular/forms';
import {
  TemplateDetalhe,
  TemplatePayload,
  TipoTemplate,
  VersaoTxt,
} from '../models/templates.model';
import { inteiroEntre } from './validadores';

type TemplateControls = {
  tipo: FormControl<TipoTemplate>;
  codigoQr: FormControl<number | null>;
  nome: FormControl<string>;
  qtdQuestoes: FormControl<number | null>;
  qtdAlternativas: FormControl<number | null>;
  versaoTxt: FormControl<VersaoTxt | null>;
};

export class TemplateForm extends FormGroup<TemplateControls> {
  constructor() {
    super({
      tipo: new FormControl<TipoTemplate>('Prova', { nonNullable: true }),
      codigoQr: new FormControl<number | null>(null, inteiroEntre(1, 99999)),
      nome: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.minLength(3), Validators.maxLength(100)],
      }),
      qtdQuestoes: new FormControl<number | null>(null, inteiroEntre(1, 200)),
      qtdAlternativas: new FormControl<number | null>(4, inteiroEntre(2, 10)),
      versaoTxt: new FormControl<VersaoTxt | null>(null),
    });
  }

  /** Após a primeira publicação ou com o template em uso, só o nome é editável. */
  carregar(t: TemplateDetalhe): void {
    this.patchValue({
      tipo: t.tipo,
      codigoQr: t.codigoQr,
      nome: t.nome,
      qtdQuestoes: t.qtdQuestoes,
      qtdAlternativas: t.qtdAlternativas,
      versaoTxt: t.versaoTxt,
    });
    if (t.emUso || t.layoutPublicado) {
      for (const [nome, controle] of Object.entries(this.controls)) {
        if (nome !== 'nome') controle.disable();
      }
    }
  }

  get payload(): TemplatePayload {
    const v = this.getRawValue();
    return {
      tipo: v.tipo,
      codigoQr: v.codigoQr!,
      nome: v.nome.trim(),
      qtdQuestoes: v.qtdQuestoes!,
      qtdAlternativas: v.qtdAlternativas!,
      versaoTxt: v.versaoTxt,
    };
  }
}
