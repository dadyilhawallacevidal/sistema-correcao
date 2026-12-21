import { DOCUMENT, Injectable, inject } from '@angular/core';
import { Tema } from '@shared/models/tema.model';
import { variaveisDoTema } from '@shared/utils/tema';

@Injectable({ providedIn: 'root' })
export class TemaService {
  private readonly documento = inject(DOCUMENT);

  aplicar(tema: Tema | null | undefined): void {
    const estilo = this.documento.documentElement.style;
    for (const [nome, valor] of Object.entries(variaveisDoTema(tema))) {
      estilo.setProperty(nome, valor);
    }
  }
}
