import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { parametrosHttp } from './recurso.service';

/** `filename*` (UTF-8) tem precedência sobre `filename`; caminhos são descartados. */
export function nomeDoArquivo(disposicao: string | null): string | null {
  if (!disposicao) return null;
  const estendido = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(disposicao)?.[1];
  let nome: string | undefined;
  if (estendido) {
    try {
      nome = decodeURIComponent(estendido.trim());
    } catch {
      nome = undefined;
    }
  }
  nome ??=
    /filename\s*=\s*"([^"]*)"/i.exec(disposicao)?.[1] ??
    /filename\s*=\s*([^;]+)/i.exec(disposicao)?.[1];
  return nome?.trim().replace(/[/\\]/g, '_') || null;
}

/** Arquivos autenticados (PDF, ZIP, CSV, imagens): sempre como `blob`, nunca por link direto. */
@Injectable({ providedIn: 'root' })
export class DownloadService {
  private readonly http = inject(HttpClient);

  /** Baixa e salva com o nome do `Content-Disposition`; emite o nome usado. */
  baixar(
    url: string,
    parametros: ParametrosListagem = {},
    nomePadrao = 'arquivo',
  ): Observable<string> {
    return this.http
      .get(url, { params: parametrosHttp(parametros), responseType: 'blob', observe: 'response' })
      .pipe(
        map((resposta) => {
          const nome = nomeDoArquivo(resposta.headers.get('Content-Disposition')) ?? nomePadrao;
          this.salvar(resposta.body!, nome);
          return nome;
        }),
      );
  }

  /** Só busca o conteúdo (ex.: imagem para o visualizador). */
  obter(url: string, parametros: ParametrosListagem = {}): Observable<Blob> {
    return this.http.get(url, { params: parametrosHttp(parametros), responseType: 'blob' });
  }

  salvar(conteudo: Blob, nome: string): void {
    const endereco = URL.createObjectURL(conteudo);
    const link = document.createElement('a');
    link.href = endereco;
    link.download = nome;
    document.body.appendChild(link);
    link.click();
    link.remove();
    // O navegador ainda lê o endereço logo após o clique.
    setTimeout(() => URL.revokeObjectURL(endereco), 1000);
  }
}
