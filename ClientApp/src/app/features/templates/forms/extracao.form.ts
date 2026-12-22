import { FormControl, FormGroup, Validators } from '@angular/forms';
import { ExtrairLayoutRequest, Regiao } from '../models/templates.model';
import { inteiroEntre } from './validadores';

type ExtracaoControls = {
  motivo: FormControl<string>;
  qrX: FormControl<number | null>;
  qrY: FormControl<number | null>;
  qrLargura: FormControl<number | null>;
  qrAltura: FormControl<number | null>;
  minimoAlternativas: FormControl<number | null>;
  minimoLinhasPorColuna: FormControl<number | null>;
};

export class ExtracaoForm extends FormGroup<ExtracaoControls> {
  constructor() {
    super({
      motivo: new FormControl('', {
        nonNullable: true,
        validators: [Validators.required, Validators.minLength(3), Validators.maxLength(300)],
      }),
      qrX: new FormControl<number | null>(100, inteiroEntre(0, 10000)),
      qrY: new FormControl<number | null>(100, inteiroEntre(0, 20000)),
      qrLargura: new FormControl<number | null>(540, inteiroEntre(1, 10000)),
      qrAltura: new FormControl<number | null>(540, inteiroEntre(1, 20000)),
      minimoAlternativas: new FormControl<number | null>(0, inteiroEntre(0, 10)),
      minimoLinhasPorColuna: new FormControl<number | null>(4, inteiroEntre(1, 200)),
    });
  }

  /** Re-extração a partir de uma versão: repete a região do QR dela. */
  preencher(qr: Regiao, motivo: string): void {
    this.patchValue({
      motivo,
      qrX: qr.x,
      qrY: qr.y,
      qrLargura: qr.largura,
      qrAltura: qr.altura,
    });
  }

  get payload(): ExtrairLayoutRequest {
    const v = this.getRawValue();
    return {
      motivo: v.motivo.trim(),
      parametros: {
        qr: { x: v.qrX!, y: v.qrY!, largura: v.qrLargura!, altura: v.qrAltura! },
        minimoAlternativas: v.minimoAlternativas!,
        minimoLinhasPorColuna: v.minimoLinhasPorColuna!,
      },
    };
  }
}
