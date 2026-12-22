import { Component, input, output, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { ImportacaoGabaritoForm } from '../forms/gabarito-ferramentas.form';
import { ItemImportado, ResultadoImportacao, interpretarGabarito } from '../utils/gabarito';

@Component({
  selector: 'app-importar-gabarito',
  imports: [ReactiveFormsModule],
  template: `
    <form [formGroup]="form" (ngSubmit)="interpretar()" novalidate>
      <div class="campo">
        <label for="gabarito-texto">Colar gabarito ou CSV</label>
        <textarea id="gabarito-texto" rows="4" formControlName="texto"></textarea>
        <span class="ajuda">
          Texto: <code>1-A 2-B 3-C</code>. CSV:
          <code>numero;gabarito;disciplina;assunto;peso;anulada</code> (cabeçalho opcional).
        </span>
      </div>
      <div class="row acoes">
        <button type="submit" class="btn btn-sm btn-secondary" [disabled]="form.invalid">
          Aplicar à tabela
        </button>
        <label class="btn btn-sm btn-ghost" for="gabarito-arquivo">Carregar arquivo CSV</label>
        <input
          id="gabarito-arquivo"
          class="sr"
          type="file"
          accept=".csv,.txt"
          (change)="carregarArquivo($event)"
        />
      </div>
    </form>
    @if (resultado(); as r) {
      <div
        class="alert"
        [class.alert-success]="!r.erros.length"
        [class.alert-warning]="r.erros.length"
        role="status"
      >
        {{ r.itens.length }} questão(ões) aplicada(s).
        @if (r.erros.length) {
          <ul>
            @for (erro of r.erros.slice(0, 10); track $index) {
              <li>{{ erro }}</li>
            }
          </ul>
          @if (r.erros.length > 10) {
            <span>E mais {{ r.erros.length - 10 }} problema(s).</span>
          }
        }
      </div>
    }
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 0.5rem;
    }
    .acoes {
      margin-top: 0.5rem;
    }
  `,
})
export class ImportarGabaritoComponent {
  readonly qtdQuestoes = input.required<number>();
  readonly qtdAlternativas = input.required<number>();
  readonly aplicar = output<ItemImportado[]>();

  protected readonly form = new ImportacaoGabaritoForm();
  protected readonly resultado = signal<ResultadoImportacao | null>(null);

  constructor() {
    acompanharFormulario(() => this.form);
  }

  protected interpretar(): void {
    const resultado = interpretarGabarito(
      this.form.controls.texto.value,
      this.qtdQuestoes(),
      this.qtdAlternativas(),
    );
    this.resultado.set(resultado);
    this.aplicar.emit(resultado.itens);
  }

  protected async carregarArquivo(evento: Event): Promise<void> {
    const campo = evento.target as HTMLInputElement;
    const arquivo = campo.files?.[0];
    if (!arquivo) return;
    this.form.controls.texto.setValue(await arquivo.text());
    campo.value = '';
    this.interpretar();
  }
}
