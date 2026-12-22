import { FormControl, FormGroup } from '@angular/forms';
import { FiltroSelect } from '../models/consulta.model';
import { ParametrosListagem } from '../models/pagina.model';

export class ConsultaFiltroForm extends FormGroup<Record<string, FormControl<string>>> {
  constructor(filtros: FiltroSelect[] = []) {
    super({ busca: new FormControl('', { nonNullable: true }) });
    for (const filtro of filtros) {
      this.addControl(filtro.nome, new FormControl(filtro.valorInicial ?? '', { nonNullable: true }));
    }
  }

  /** Parâmetros não vazios, já sem espaços. */
  get parametros(): ParametrosListagem {
    return Object.fromEntries(
      Object.entries(this.getRawValue())
        .map(([chave, valor]) => [chave, valor.trim()] as const)
        .filter(([, valor]) => valor !== ''),
    );
  }
}
