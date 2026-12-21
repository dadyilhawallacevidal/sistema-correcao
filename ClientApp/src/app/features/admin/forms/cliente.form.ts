import { FormControl, FormGroup, Validators } from '@angular/forms';
import { corPrimariaValida, corValida, dominioValido, validadoresNome, validadoresSlug } from '@shared/forms/validadores';
import { gerarSlug, vazioNulo } from '@shared/utils/texto';
import { Cliente, ClientePayload } from '../models/admin.model';

type ClienteControls = {
  empresaId: FormControl<string>;
  nome: FormControl<string>;
  slug: FormControl<string>;
  dominio: FormControl<string>;
  ativo: FormControl<boolean>;
  tema: FormGroup<{ corPrimaria: FormControl<string>; corSecundaria: FormControl<string> }>;
};

export class ClienteForm extends FormGroup<ClienteControls> {
  constructor() {
    super({
      empresaId: new FormControl('', { nonNullable: true, validators: [Validators.required] }),
      nome: new FormControl('', { nonNullable: true, validators: validadoresNome }),
      slug: new FormControl('', { nonNullable: true, validators: validadoresSlug }),
      dominio: new FormControl('', { nonNullable: true, validators: [dominioValido] }),
      ativo: new FormControl(true, { nonNullable: true }),
      tema: new FormGroup({
        corPrimaria: new FormControl('', { nonNullable: true, validators: [corPrimariaValida] }),
        corSecundaria: new FormControl('', { nonNullable: true, validators: [corValida] }),
      }),
    });
    this.controls.nome.valueChanges.subscribe((nome) => {
      const slug = this.controls.slug;
      if (slug.enabled && slug.pristine) slug.setValue(gerarSlug(nome));
    });
  }

  carregar(cliente: Cliente): void {
    this.controls.empresaId.disable();
    this.controls.slug.disable();
    this.patchValue({
      empresaId: cliente.empresaId,
      nome: cliente.nome,
      slug: cliente.slug,
      dominio: cliente.dominio ?? '',
      ativo: cliente.ativo,
      tema: {
        corPrimaria: cliente.tema?.corPrimaria ?? '',
        corSecundaria: cliente.tema?.corSecundaria ?? '',
      },
    });
  }

  /** `PUT` é representação completa: leva também os campos imutáveis. */
  get payload(): ClientePayload {
    const v = this.getRawValue();
    return {
      empresaId: v.empresaId,
      nome: v.nome.trim(),
      slug: v.slug,
      dominio: vazioNulo(v.dominio)?.toLowerCase() ?? null,
      ativo: v.ativo,
      tema: {
        corPrimaria: v.tema.corPrimaria.toUpperCase() || null,
        corSecundaria: v.tema.corSecundaria.toUpperCase() || null,
      },
    };
  }
}
