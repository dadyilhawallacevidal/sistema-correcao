/*
 * Leva o resultado de "Editar no sistema" até o editor: o `GET` do desenho não repete
 * `recuperados` nem os avisos da importação.
 */
import { Injectable } from '@angular/core';
import { AvisoDeImportacao, DesenhoResponse, Recuperados } from '../models/desenho.model';

export interface ResumoDaImportacao {
  recuperados: Recuperados | null;
  avisos: AvisoDeImportacao[];
}

export const resumoDaImportacao = (r: DesenhoResponse): ResumoDaImportacao => ({
  recuperados: r.recuperados ?? null,
  avisos: r.avisos ?? [],
});

@Injectable({ providedIn: 'root' })
export class ImportacaoRecente {
  private guardado: { templateId: string; resumo: ResumoDaImportacao } | null = null;

  guardar(templateId: string, resposta: DesenhoResponse): void {
    this.guardado = { templateId, resumo: resumoDaImportacao(resposta) };
  }

  /** Só uma vez: recarregar o editor não repete o resumo. */
  retirar(templateId: string): ResumoDaImportacao | null {
    const resumo = this.guardado?.templateId === templateId ? this.guardado.resumo : null;
    this.guardado = null;
    return resumo;
  }
}
