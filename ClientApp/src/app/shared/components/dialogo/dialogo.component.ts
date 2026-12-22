import { Component, ElementRef, computed, effect, inject, signal, untracked, viewChild } from '@angular/core';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';

@Component({
  selector: 'app-dialogo',
  template: `
    @if (dialogos.atual(); as d) {
      <div class="fundo" (keydown.escape)="d.cancelar && d.responder(false)">
        <div class="card caixa" role="dialog" aria-modal="true" aria-labelledby="dialogo-titulo">
          <div class="card-head"><h3 id="dialogo-titulo">{{ d.titulo }}</h3></div>
          <div class="card-body">
            <p>{{ d.mensagem }}</p>
            @if (d.campo; as campo) {
              <div class="campo">
                <label for="dialogo-texto">{{ campo.rotulo }}</label>
                <textarea
                  #entrada
                  id="dialogo-texto"
                  rows="3"
                  [maxLength]="campo.maximo"
                  [value]="texto()"
                  (input)="texto.set(entrada.value)"
                ></textarea>
                <span class="ajuda">De {{ campo.minimo }} a {{ campo.maximo }} caracteres.</span>
              </div>
            }
            @if (d.segredo) {
              <div class="row segredo">
                <code data-teste="segredo">{{ d.segredo }}</code>
                <button type="button" class="btn btn-secondary btn-sm" (click)="copiar(d.segredo)">Copiar</button>
              </div>
            }
          </div>
          <div class="card-foot">
            <span></span>
            <div class="row">
              @if (d.cancelar) {
                <button #secundario type="button" class="btn btn-secondary" (click)="d.responder(false)">{{ d.cancelar }}</button>
              }
              <button #principal type="button" class="btn" [class.btn-danger]="d.perigo" [class.btn-primary]="!d.perigo" [disabled]="!textoValido()" (click)="d.responder(true, texto().trim())">
                {{ d.confirmar }}
              </button>
            </div>
          </div>
        </div>
      </div>
    }
  `,
  styles: `
    .fundo {
      position: fixed;
      inset: 0;
      z-index: 50;
      display: grid;
      place-items: center;
      padding: 1rem;
      background: rgba(20, 30, 55, 0.45);
    }
    .caixa {
      width: min(480px, 100%);
      box-shadow: var(--shadow-lg);
    }
    .segredo code {
      font-size: var(--fs-lg);
      background: var(--brand-tint);
      padding: 0.5rem 0.75rem;
      border-radius: var(--radius-sm);
      user-select: all;
    }
  `,
})
export class DialogoComponent {
  protected readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly principal = viewChild<ElementRef<HTMLButtonElement>>('principal');

  private readonly secundario = viewChild<ElementRef<HTMLButtonElement>>('secundario');
  private readonly entrada = viewChild<ElementRef<HTMLTextAreaElement>>('entrada');

  protected readonly texto = signal('');
  protected readonly textoValido = computed(() => {
    const campo = this.dialogos.atual()?.campo;
    const tamanho = this.texto().trim().length;
    return !campo || (tamanho >= campo.minimo && tamanho <= campo.maximo);
  });

  constructor() {
    // Em ação destrutiva o foco começa em "Cancelar": Enter não apaga nada.
    effect(() => {
      const dialogo = this.dialogos.atual();
      const alvo = dialogo?.campo ? this.entrada() : dialogo?.perigo ? this.secundario() : this.principal();
      alvo?.nativeElement.focus();
    });
    effect(() => {
      this.dialogos.atual();
      untracked(() => this.texto.set(''));
    });
  }

  protected copiar(texto: string): void {
    navigator.clipboard?.writeText(texto).then(
      () => this.toast.sucesso('Senha copiada.'),
      () => this.toast.erro('Não foi possível copiar. Selecione o texto.'),
    );
  }
}
