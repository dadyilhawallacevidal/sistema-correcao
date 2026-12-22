import { AbstractControl, FormControl, FormGroup, ValidationErrors, Validators } from '@angular/forms';
import { EstadoCartao, ReprocessarLoteRequest } from '../models/leitura.model';

export class NovoLoteForm extends FormGroup<{
  simuladoId: FormControl<string | null>;
  descricao: FormControl<string>;
}> {
  constructor() {
    super({
      simuladoId: new FormControl<string | null>(null),
      descricao: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(150)] }),
    });
  }

  /** Corpo `multipart` do item 50; campos opcionais vazios ficam de fora. */
  corpo(arquivos: File[]): FormData {
    const { simuladoId, descricao } = this.getRawValue();
    const corpo = new FormData();
    for (const arquivo of arquivos) corpo.append('arquivos', arquivo);
    if (simuladoId) corpo.append('simuladoId', simuladoId);
    if (descricao.trim()) corpo.append('descricao', descricao.trim());
    return corpo;
  }
}

const ESTADOS_REPROCESSAVEIS = {
  erro: 'Erro',
  naoIdentificado: 'NaoIdentificado',
  requerRevisao: 'RequerRevisao',
  duplicado: 'Duplicado',
  lido: 'Lido',
} as const satisfies Record<string, EstadoCartao>;

type Marcador = keyof typeof ESTADOS_REPROCESSAVEIS;

type ReprocessarControles = Record<Marcador, FormControl<boolean>> & { motivo: FormControl<string> };

function algumEstado(grupo: AbstractControl): ValidationErrors | null {
  return Object.keys(ESTADOS_REPROCESSAVEIS).some((c) => grupo.get(c)?.value)
    ? null
    : { semEstado: true };
}

export class ReprocessarLoteForm extends FormGroup<ReprocessarControles> {
  constructor() {
    const marcador = (valor: boolean) => new FormControl(valor, { nonNullable: true });
    super(
      {
        erro: marcador(true),
        naoIdentificado: marcador(true),
        requerRevisao: marcador(false),
        duplicado: marcador(false),
        lido: marcador(false),
        motivo: new FormControl('', {
          nonNullable: true,
          validators: [Validators.required, Validators.minLength(3), Validators.maxLength(500)],
        }),
      },
      { validators: algumEstado },
    );
  }

  get payload(): ReprocessarLoteRequest {
    const valores = this.getRawValue();
    return {
      apenas: (Object.keys(ESTADOS_REPROCESSAVEIS) as Marcador[])
        .filter((c) => valores[c])
        .map((c) => ESTADOS_REPROCESSAVEIS[c]),
      motivo: valores.motivo.trim(),
    };
  }
}
