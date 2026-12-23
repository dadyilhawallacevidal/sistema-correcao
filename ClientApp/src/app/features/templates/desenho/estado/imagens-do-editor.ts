/*
 * Imagens do template durante a edição: a lista do servidor e um `blob:` por imagem mostrada.
 * As URLs vivem até sair do editor, para desfazer e refazer continuarem desenhando. A página o
 * provê; o envio e a exclusão não entram no histórico do documento.
 */
import { HttpContext } from '@angular/common/http';
import { DestroyRef, Injectable, inject, signal } from '@angular/core';
import { Observable, tap } from 'rxjs';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { lerProblema } from '@shared/models/problema.model';
import { ImagemDoDesenho } from '../../models/desenho.model';
import { DesenhoService } from '../services/desenho.service';

@Injectable()
export class ImagensDoEditor {
  private readonly desenhos = inject(DesenhoService);
  private templateId = '';
  private leitura = 0;
  private readonly pedidas = new Set<string>();
  private readonly lido = signal<ImagemDoDesenho[] | null>(null);
  private readonly enderecos = signal<Record<string, string>>({});
  private readonly falha = signal('');

  /** `null` enquanto não foi lida. */
  readonly lista = this.lido.asReadonly();
  readonly urls = this.enderecos.asReadonly();
  readonly erro = this.falha.asReadonly();

  constructor() {
    inject(DestroyRef).onDestroy(() => this.liberar());
  }

  /**
   * Lê a lista e as imagens dela. Até a resposta a lista é `null`: uma importação traz imagens
   * novas, que a lista antiga daria por ausentes. Outro template solta as URLs.
   */
  carregar(templateId: string): void {
    if (templateId !== this.templateId) {
      this.liberar();
      this.templateId = templateId;
    }
    this.lido.set(null);
    this.ler();
  }

  /** Releitura em segundo plano (depois de salvar): a lista atual vale até a resposta. */
  recarregar(): void {
    this.ler();
  }

  private ler(): void {
    const templateId = this.templateId;
    // Só a última leitura vale: uma resposta antiga não traria o que veio depois dela.
    const leitura = ++this.leitura;
    this.falha.set('');
    this.desenhos.imagens(templateId).subscribe({
      next: (imagens) => {
        if (leitura !== this.leitura) return;
        this.lido.set(imagens);
        imagens.forEach((i) => this.buscar(i.imagemId));
      },
      error: (e) => {
        if (leitura === this.leitura) this.falha.set(lerProblema(e).title);
      },
    });
  }

  /** Verdadeiro quando a lista já foi lida e a imagem não está nela. */
  ausente(imagemId: string): boolean {
    const lista = this.lido();
    return !!lista && !lista.some((i) => i.imagemId === imagemId);
  }

  imagem(imagemId: string): ImagemDoDesenho | undefined {
    return this.lido()?.find((i) => i.imagemId === imagemId);
  }

  enviar(arquivo: File): Observable<ImagemDoDesenho> {
    return this.desenhos.enviarImagem(this.templateId, arquivo, semToast()).pipe(
      tap((imagem) => {
        // Sem a lista lida, uma só com a enviada daria as outras por ausentes.
        if (this.lido()) this.lido.update((lista) => [...lista!, imagem]);
        else this.ler();
        this.buscar(imagem.imagemId);
      }),
    );
  }

  apagar(imagemId: string): Observable<void> {
    return this.desenhos
      .apagarImagem(this.templateId, imagemId, semToast())
      .pipe(tap(() => this.lido.update((l) => l && l.filter((i) => i.imagemId !== imagemId))));
  }

  private buscar(imagemId: string): void {
    if (this.pedidas.has(imagemId)) return;
    this.pedidas.add(imagemId);
    const template = this.templateId;
    this.desenhos.imagem(template, imagemId).subscribe({
      next: (conteudo) => {
        if (template !== this.templateId) return;
        this.enderecos.update((u) => ({ ...u, [imagemId]: URL.createObjectURL(conteudo) }));
      },
      error: () => this.pedidas.delete(imagemId),
    });
  }

  private liberar(): void {
    Object.values(this.enderecos()).forEach((url) => URL.revokeObjectURL(url));
    this.enderecos.set({});
    this.pedidas.clear();
    this.templateId = '';
  }
}

/** O erro aparece junto do envio; sem toast duplicado. */
const semToast = () => new HttpContext().set(SEM_TOAST, true);
