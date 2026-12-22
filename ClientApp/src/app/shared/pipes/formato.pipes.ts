import { Pipe, PipeTransform } from '@angular/core';
import {
  formatarBytes,
  formatarData,
  formatarDataHora,
  formatarNota,
  formatarPercentual,
} from '@shared/utils/formatar';

@Pipe({ name: 'nota' })
export class NotaPipe implements PipeTransform {
  transform(valor: number | null | undefined): string {
    return formatarNota(valor);
  }
}

/** Recebe a fração (0 a 1). */
@Pipe({ name: 'percentual' })
export class PercentualPipe implements PipeTransform {
  transform(fracao: number | null | undefined, casas = 0): string {
    return formatarPercentual(fracao, casas);
  }
}

@Pipe({ name: 'dataBr' })
export class DataBrPipe implements PipeTransform {
  transform(data: string | null | undefined): string {
    return formatarData(data);
  }
}

@Pipe({ name: 'dataHora' })
export class DataHoraPipe implements PipeTransform {
  transform(instante: string | null | undefined): string {
    return formatarDataHora(instante);
  }
}

@Pipe({ name: 'bytes' })
export class BytesPipe implements PipeTransform {
  transform(bytes: number | null | undefined): string {
    return formatarBytes(bytes);
  }
}
