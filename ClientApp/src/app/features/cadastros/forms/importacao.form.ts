import { FormControl, FormGroup, Validators } from '@angular/forms';
import {
  CAMPOS_IMPORTACAO,
  CAMPOS_IMPORTACAO_OBRIGATORIOS,
  CampoImportacao,
  ConfirmarImportacaoRequest,
  ImportacaoEnviada,
  Mapeamento,
  MapeamentoRequest,
} from '../models/cadastros.model';

export class ImportacaoArquivoForm extends FormGroup<{ anoLetivo: FormControl<number | null> }> {
  constructor() {
    super({
      anoLetivo: new FormControl<number | null>(null, [
        Validators.required,
        Validators.min(2000),
        Validators.max(2100),
      ]),
    });
  }
}

type ColunasControls = Record<CampoImportacao, FormControl<string>>;

/** Mesmo formato do corpo, para o `errors` do servidor cair no campo certo. */
export class MapeamentoForm extends FormGroup<{
  mapeamento: FormGroup<ColunasControls>;
  atualizarExistentes: FormControl<boolean>;
}> {
  constructor() {
    const colunas = Object.fromEntries(
      CAMPOS_IMPORTACAO.map((campo) => [
        campo,
        new FormControl('', {
          nonNullable: true,
          validators: CAMPOS_IMPORTACAO_OBRIGATORIOS.includes(campo) ? [Validators.required] : [],
        }),
      ]),
    ) as ColunasControls;
    super({
      mapeamento: new FormGroup(colunas),
      atualizarExistentes: new FormControl(false, { nonNullable: true }),
    });
  }

  /** Nova planilha: parte da sugestão do servidor. */
  sugerir(importacao: Pick<ImportacaoEnviada, 'mapeamentoSugerido'>): void {
    this.reset();
    this.controls.mapeamento.patchValue(importacao.mapeamentoSugerido);
  }

  get payload(): MapeamentoRequest {
    const v = this.getRawValue();
    const mapeamento = Object.fromEntries(
      Object.entries(v.mapeamento).filter(([, coluna]) => coluna),
    ) as Mapeamento;
    return { mapeamento, atualizarExistentes: v.atualizarExistentes };
  }
}

export class ConfirmacaoImportacaoForm extends FormGroup<{ ignorarAvisos: FormControl<boolean> }> {
  constructor() {
    super({ ignorarAvisos: new FormControl(false, { nonNullable: true }) });
  }

  get payload(): ConfirmarImportacaoRequest {
    return this.getRawValue();
  }
}
