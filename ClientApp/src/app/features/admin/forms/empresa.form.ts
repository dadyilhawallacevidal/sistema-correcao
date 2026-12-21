import { FormControl, FormGroup, ValidatorFn, Validators } from '@angular/forms';
import {
  corPrimariaValida,
  corValida,
  dominioValido,
  validadoresEmail,
  validadoresNome,
  validadoresSlug,
} from '@shared/forms/validadores';
import { TEMA_PADRAO } from '@shared/models/tema.model';
import { gerarSlug, vazioNulo } from '@shared/utils/texto';
import { Empresa, EmpresaPayload } from '../models/admin.model';

const texto = (validators: ValidatorFn[] = []) => new FormControl('', { nonNullable: true, validators });

type EmpresaControls = {
  nome: FormControl<string>;
  slug: FormControl<string>;
  dominio: FormControl<string>;
  emailRemetente: FormControl<string>;
  ativo: FormControl<boolean>;
  tema: FormGroup<{ corPrimaria: FormControl<string>; corSecundaria: FormControl<string> }>;
  administrador: FormGroup<{ nome: FormControl<string>; email: FormControl<string> }>;
};

export class EmpresaForm extends FormGroup<EmpresaControls> {
  private nova = true;

  constructor() {
    super({
      nome: texto(validadoresNome),
      slug: texto(validadoresSlug),
      dominio: texto([dominioValido]),
      emailRemetente: texto([Validators.email, Validators.maxLength(254)]),
      ativo: new FormControl(true, { nonNullable: true }),
      tema: new FormGroup({ corPrimaria: texto([corPrimariaValida]), corSecundaria: texto([corValida]) }),
      administrador: new FormGroup({ nome: texto(validadoresNome), email: texto(validadoresEmail) }),
    });
    // Sugere o slug a partir do nome até o usuário editar o campo.
    this.controls.nome.valueChanges.subscribe((nome) => {
      const slug = this.controls.slug;
      if (slug.enabled && slug.pristine) slug.setValue(gerarSlug(nome));
    });
  }

  /** Edição: slug imutável e sem bloco de administrador. */
  carregar(empresa: Empresa): void {
    this.nova = false;
    this.controls.slug.disable();
    this.controls.administrador.disable();
    this.patchValue({
      nome: empresa.nome,
      slug: empresa.slug,
      dominio: empresa.dominio ?? '',
      emailRemetente: empresa.emailRemetente ?? '',
      ativo: empresa.ativo,
      tema: {
        corPrimaria: empresa.tema?.corPrimaria ?? '',
        corSecundaria: empresa.tema?.corSecundaria ?? '',
      },
    });
  }

  get payload(): EmpresaPayload {
    const v = this.getRawValue();
    const { corPrimaria, corSecundaria } = v.tema;
    const corpo: EmpresaPayload = {
      nome: v.nome.trim(),
      dominio: vazioNulo(v.dominio)?.toLowerCase() ?? null,
      emailRemetente: vazioNulo(v.emailRemetente),
      tema:
        corPrimaria || corSecundaria
          ? {
              corPrimaria: (corPrimaria || TEMA_PADRAO.corPrimaria).toUpperCase(),
              corSecundaria: (corSecundaria || TEMA_PADRAO.corSecundaria).toUpperCase(),
            }
          : null,
    };
    if (!this.nova) return { ...corpo, ativo: v.ativo };
    return {
      ...corpo,
      slug: v.slug,
      administrador: { nome: v.administrador.nome.trim(), email: v.administrador.email.trim().toLowerCase() },
    };
  }
}
