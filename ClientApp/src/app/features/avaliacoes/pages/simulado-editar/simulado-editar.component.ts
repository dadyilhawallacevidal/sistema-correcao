import { Component, OnInit, inject, input, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AvisoComponent } from '@shared/components/aviso';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { PageHeaderComponent } from '@shared/components/page-header';
import { Envio } from '@shared/forms/envio';
import { ToastService } from '@shared/services/toast.service';
import { DadosSimuladoComponent } from '../../components/dados-simulado.component';
import { TurmasParticipantesComponent } from '../../components/turmas-participantes.component';
import { SimuladoForm } from '../../forms/simulado.form';
import { SituacaoSimulado } from '../../models/avaliacoes.model';
import { SimuladosService } from '../../services/simulados.service';

/** `PUT /simulados/{id}`: turmas só mudam em rascunho; encerrado não se edita. */
@Component({
  selector: 'app-simulado-editar-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    FormAcoesComponent,
    DadosSimuladoComponent,
    TurmasParticipantesComponent,
  ],
  templateUrl: './simulado-editar.component.html',
})
export class SimuladoEditarComponent implements OnInit {
  readonly id = input.required<string>();

  private readonly simulados = inject(SimuladosService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly form = new SimuladoForm();
  protected readonly envio = new Envio();
  protected readonly situacao = signal<SituacaoSimulado | null>(null);
  protected readonly excluido = signal(false);

  ngOnInit(): void {
    this.simulados.detalhe(this.id()).subscribe((s) => {
      this.form.carregar(s);
      // Turmas travadas continuam no payload (`getRawValue`).
      if (s.situacao !== 'Rascunho') {
        this.form.controls.turmaIds.disable();
        this.form.controls.anoLetivo.disable({ emitEvent: false });
      }
      if (s.situacao === 'Encerrado' || !s.ativo) this.form.disable({ emitEvent: false });
      this.excluido.set(!s.ativo);
      this.situacao.set(s.situacao);
    });
  }

  protected salvar(): void {
    this.envio.executar(
      this.form,
      (context) => this.simulados.atualizar(this.id(), this.form.payload, context),
      () => {
        this.toast.sucesso('Simulado salvo.');
        void this.router.navigate(['/avaliacoes/simulados', this.id(), 'situacao']);
      },
    );
  }
}
