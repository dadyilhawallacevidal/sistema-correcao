import { HttpContext } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { DownloadService } from '@shared/services/download.service';
import { RecursoService, parametrosHttp } from '@shared/services/recurso.service';
import { Pagina, ParametrosListagem } from '@shared/models/pagina.model';
import { ProgressoEnvio, enviarComProgresso } from '@shared/utils/envio-arquivo';
import {
  Aluno,
  AlunoPayload,
  ConfirmarImportacaoRequest,
  Importacao,
  ImportacaoAceita,
  ImportacaoEnviada,
  ImportacaoLinha,
  MapeamentoRequest,
  Turma,
  TurmaPayload,
} from '../models/cadastros.model';

@Injectable({ providedIn: 'root' })
export class TurmasService extends RecursoService<Turma, TurmaPayload> {
  constructor() {
    super('turmas');
  }
}

@Injectable({ providedIn: 'root' })
export class AlunosService extends RecursoService<Aluno, AlunoPayload> {
  constructor() {
    super('alunos');
  }
}

/** Contrato 3.1, itens 11 a 17. `desativar` cancela a importação (`DELETE`). */
@Injectable({ providedIn: 'root' })
export class ImportacoesAlunosService extends RecursoService<Importacao, FormData> {
  private readonly downloads = inject(DownloadService);

  constructor() {
    super('importacoes-alunos');
  }

  enviar(
    arquivo: File,
    anoLetivo: number,
    context?: HttpContext,
  ): Observable<ProgressoEnvio<ImportacaoEnviada>> {
    const corpo = new FormData();
    corpo.append('arquivo', arquivo);
    corpo.append('anoLetivo', String(anoLetivo));
    return enviarComProgresso<ImportacaoEnviada>(this.http, 'POST', this.url, corpo, context);
  }

  mapear(
    id: string,
    pedido: MapeamentoRequest,
    context?: HttpContext,
  ): Observable<ImportacaoAceita> {
    return this.http.put<ImportacaoAceita>(`${this.url}/${id}/mapeamento`, pedido, { context });
  }

  linhas(id: string, parametros: ParametrosListagem = {}): Observable<Pagina<ImportacaoLinha>> {
    return this.http.get<Pagina<ImportacaoLinha>>(`${this.url}/${id}/linhas`, {
      params: parametrosHttp(parametros),
    });
  }

  baixarRelatorio(id: string): Observable<string> {
    return this.downloads.baixar(`${this.url}/${id}/relatorio.csv`, {}, 'importacao-relatorio.csv');
  }

  confirmar(id: string, pedido: ConfirmarImportacaoRequest): Observable<ImportacaoAceita> {
    return this.http.post<ImportacaoAceita>(`${this.url}/${id}/confirmar`, pedido);
  }
}
