import { HttpContext } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Observable } from 'rxjs';
import { AvisoComponent } from '@shared/components/aviso';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { PageHeaderComponent } from '@shared/components/page-header';
import { PassosComponent } from '@shared/components/passos';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { FORMULARIO } from '@shared/forms/envio';
import { aplicarErrosServidor } from '@shared/forms/erros';
import { lerProblema } from '@shared/models/problema.model';
import { TemplateRef, TurmaRef } from '@shared/models/referencias.model';
import { ToastService } from '@shared/services/toast.service';
import { DadosSimuladoComponent } from '../../components/dados-simulado.component';
import { GabaritoEditorComponent } from '../../components/gabarito-editor.component';
import { ProvaTemplateComponent } from '../../components/prova-template.component';
import { RevisaoSimuladoComponent } from '../../components/revisao-simulado.component';
import { TurmasParticipantesComponent } from '../../components/turmas-participantes.component';
import { ProvaForm } from '../../forms/prova.form';
import { SimuladoForm } from '../../forms/simulado.form';
import { SimuladoPayload } from '../../models/avaliacoes.model';
import { SimuladosService } from '../../services/simulados.service';
import { ResumoGabarito } from '../../utils/gabarito';

export const PASSOS = ['Dados básicos', 'Turmas', 'Prova', 'Gabarito', 'Revisão'];

/** Novo simulado em passos: `POST /simulados` seguido de `PUT /simulados/{id}/prova`. */
@Component({
  selector: 'app-simulado-novo-page',
  imports: [
    RouterLink,
    PageHeaderComponent,
    PassosComponent,
    AvisoComponent,
    FormAcoesComponent,
    DadosSimuladoComponent,
    TurmasParticipantesComponent,
    ProvaTemplateComponent,
    GabaritoEditorComponent,
    RevisaoSimuladoComponent,
  ],
  templateUrl: './simulado-novo.component.html',
})
export class SimuladoNovoComponent {
  private readonly simulados = inject(SimuladosService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly passos = PASSOS;
  readonly simulado = new SimuladoForm();
  readonly prova = new ProvaForm();
  readonly passo = signal(0);
  protected readonly turmas = signal<TurmaRef[]>([]);
  protected readonly template = signal<TemplateRef | null>(null);
  protected readonly revisao = signal<{
    dados: SimuladoPayload;
    turmas: TurmaRef[];
    qtdAlternativas: number;
    resumo: ResumoGabarito;
  } | null>(null);
  protected readonly salvando = signal(false);
  protected readonly erro = signal('');
  /** Preenchido quando o simulado foi criado mas a prova ainda não: repetir não duplica. */
  protected readonly criadoId = signal<string | null>(null);
  protected readonly ultimo = computed(() => this.passo() === PASSOS.length - 1);

  constructor() {
    acompanharFormulario(() => this.simulado);
    acompanharFormulario(() => this.prova);
  }

  avancar(): void {
    const controles = [
      this.simulado.dados,
      [this.simulado.controls.turmaIds],
      [this.prova.controls.templateId],
      [this.prova.controls.questoes],
    ][this.passo()];
    controles.forEach((c) => c.markAllAsTouched());
    if (!controles.every((c) => c.valid)) return;
    this.passo.update((p) => p + 1);
    if (this.ultimo()) this.revisao.set(this.fotografar());
  }

  /* Foto tirada ao entrar na revisão: os getters dos formulários criam objetos a cada leitura. */
  private fotografar() {
    const dados = this.simulado.payload;
    return {
      dados,
      turmas: this.turmas().filter((t) => dados.turmaIds.includes(t.id)),
      qtdAlternativas: this.prova.controls.qtdAlternativas.value,
      resumo: this.prova.resumo,
    };
  }

  protected voltar(): void {
    this.passo.update((p) => p - 1);
  }

  criar(): void {
    if (this.simulado.invalid || this.prova.invalid) return;
    this.salvando.set(true);
    this.erro.set('');
    const context = new HttpContext().set(FORMULARIO, true);
    const id = this.criadoId();
    const gravar: Observable<{ id: string }> = id
      ? this.simulados.atualizar(id, this.simulado.payload, context)
      : this.simulados.criar(this.simulado.payload, context);
    gravar.subscribe({
      next: (r) => {
        this.criadoId.set(r.id);
        this.gravarProva(r.id, context);
      },
      error: (erro) => {
        this.salvando.set(false);
        const sobras = aplicarErrosServidor(this.simulado, lerProblema(erro));
        this.erro.set(sobras.join(' ') || 'Não foi possível criar o simulado.');
        this.passo.set(this.simulado.dados.every((c) => c.valid) ? 1 : 0);
      },
    });
  }

  private gravarProva(id: string, context: HttpContext): void {
    this.simulados.salvarProva(id, this.prova.payload, context).subscribe({
      next: () => {
        this.toast.sucesso('Simulado criado.');
        void this.router.navigate(['/avaliacoes/simulados', id, 'gabarito']);
      },
      error: (erro) => {
        this.salvando.set(false);
        const sobras = aplicarErrosServidor(this.prova, lerProblema(erro));
        this.erro.set(
          `O simulado foi criado, mas a prova não foi salva. ${sobras.join(' ')}`.trim(),
        );
        this.passo.set(3);
      },
    });
  }
}
