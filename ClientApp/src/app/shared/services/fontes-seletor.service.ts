import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '@env/environment';
import { Pagina, ParametrosListagem } from '@shared/models/pagina.model';
import {
  AlunoRef,
  SimuladoRef,
  TemplateRef,
  TurmaRef,
  UnidadeRef,
} from '@shared/models/referencias.model';
import { rotuloEstado } from '@shared/utils/estados';
import { parametrosHttp } from './recurso.service';

/** De onde um `app-seletor` tira as opções. */
export interface FonteSeletor<T extends { id: string }> {
  buscar(parametros: ParametrosListagem): Observable<Pagina<T>>;
  /** Para mostrar o rótulo de um valor já preenchido. */
  obter(id: string): Observable<T>;
  rotulo(item: T): string;
  detalhe?(item: T): string;
}

/** Filtros fixos da fonte, relidos a cada busca (ex.: a unidade escolhida no formulário). */
export type FiltroFonte = () => ParametrosListagem;

@Injectable({ providedIn: 'root' })
export class FontesSeletor {
  private readonly http = inject(HttpClient);

  unidades(filtro: FiltroFonte = () => ({ ativo: true })): FonteSeletor<UnidadeRef> {
    return this.fonte<UnidadeRef>(
      'unidades',
      filtro,
      (u) => u.nome,
      (u) => (u.codigoInep ? `INEP ${u.codigoInep}` : ''),
    );
  }

  turmas(filtro: FiltroFonte = () => ({ ativo: true })): FonteSeletor<TurmaRef> {
    return this.fonte<TurmaRef>(
      'turmas',
      filtro,
      (t) => `${t.serie} ${t.nome}`,
      (t) => `${t.unidadeNome} · ${t.anoLetivo} · ${t.turno}`,
    );
  }

  alunos(filtro: FiltroFonte = () => ({ ativo: true })): FonteSeletor<AlunoRef> {
    return this.fonte<AlunoRef>(
      'alunos',
      filtro,
      (a) => a.nome,
      (a) => [a.matricula, a.turmaNome].filter(Boolean).join(' · '),
    );
  }

  simulados(filtro: FiltroFonte = () => ({})): FonteSeletor<SimuladoRef> {
    return this.fonte<SimuladoRef>(
      'simulados',
      filtro,
      (s) => s.nome,
      (s) => `Código ${s.codigo} · ${s.anoLetivo} · ${rotuloEstado('simulado', s.situacao)}`,
    );
  }

  templates(filtro: FiltroFonte = () => ({})): FonteSeletor<TemplateRef> {
    return this.fonte<TemplateRef>(
      'templates',
      filtro,
      (t) => `${t.codigoQr} · ${t.nome}`,
      (t) => `${t.qtdQuestoes} questões · ${t.qtdAlternativas} alternativas`,
    );
  }

  private fonte<T extends { id: string }>(
    recurso: string,
    filtro: FiltroFonte,
    rotulo: (item: T) => string,
    detalhe: (item: T) => string,
  ): FonteSeletor<T> {
    const url = `${environment.apiUrl}/${recurso}`;
    return {
      buscar: (p) =>
        this.http.get<Pagina<T>>(url, { params: parametrosHttp({ ...filtro(), ...p }) }),
      obter: (id) => this.http.get<T>(`${url}/${id}`),
      rotulo,
      detalhe,
    };
  }
}
