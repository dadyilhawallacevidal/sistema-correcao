import { FormControl, FormRecord } from '@angular/forms';
import { GerarDocumentosRequest, TipoDocumento } from '../models/avaliacoes.model';

/** Uma caixa por turma; nenhuma marcada = todas (contrato, item 46). */
export class GerarDocumentosForm extends FormRecord<FormControl<boolean>> {
  definirTurmas(ids: string[]): void {
    for (const id of Object.keys(this.controls)) {
      if (!ids.includes(id)) this.removeControl(id);
    }
    for (const id of ids) {
      if (!this.contains(id)) this.addControl(id, new FormControl(false, { nonNullable: true }));
    }
  }

  payload(tipo: TipoDocumento): GerarDocumentosRequest {
    const turmaIds = Object.entries(this.getRawValue())
      .filter(([, marcada]) => marcada)
      .map(([id]) => id);
    return { tipo, turmaIds };
  }
}
