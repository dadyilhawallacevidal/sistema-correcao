import { Observable } from 'rxjs';
import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { PageHeaderComponent } from '@shared/components/page-header';
import { SeletorComponent } from '@shared/components/seletor';
import { acompanharFormulario } from '@shared/forms/acompanhar';
import { Envio } from '@shared/forms/envio';
import { mensagemErro } from '@shared/forms/erros';
import { CampoConfig } from '@shared/models/campo.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { ToastService } from '@shared/services/toast.service';
import { TurmaForm } from '../../forms/turma.form';
import { TURNOS, Turma } from '../../models/cadastros.model';
import { TurmasService } from '../../services/cadastros.services';

@Component({
  selector: 'app-turma-form-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    FormSecaoComponent,
    SeletorComponent,
    DynamicFormComponent,
    FormAcoesComponent,
  ],
  templateUrl: './turma-form.component.html',
  styles: `
    app-seletor {
      margin-bottom: 1rem;
    }
  `,
})
export class TurmaFormComponent implements OnInit {
  readonly id = input<string>();

  private readonly turmas = inject(TurmasService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);
  private readonly dialogos = inject(DialogoService);

  protected readonly form = new TurmaForm();
  protected readonly envio = new Envio();
  protected readonly turma = signal<Turma | null>(null);
  protected readonly unidades = inject(FontesSeletor).unidades();
  protected readonly podeEditar = computed(() => temPerfilMinimo(this.auth.perfil(), 'Operador'));
  protected readonly titulo = computed(() => {
    const t = this.turma();
    return this.id() ? (t ? `${t.serie} ${t.nome}` : 'Turma') : 'Nova turma';
  });
  protected readonly campos: CampoConfig[] = [
    { nome: 'anoLetivo', rotulo: 'Ano letivo', tipo: 'number' },
    { nome: 'serie', rotulo: 'Série ou etapa', ajuda: 'Ex.: 5º ano.' },
    { nome: 'nome', rotulo: 'Nome da turma', ajuda: 'Ex.: B.' },
    {
      nome: 'turno',
      rotulo: 'Turno',
      tipo: 'select',
      opcoes: TURNOS.map((t) => ({ valor: t, rotulo: t })),
    },
  ];

  constructor() {
    acompanharFormulario(() => this.form);
  }

  ngOnInit(): void {
    const id = this.id();
    if (id) {
      this.turmas.obter(id).subscribe((turma) => this.exibir(turma));
    } else {
      const unidade = this.auth.me()?.unidadeAtiva;
      if (unidade) this.form.fixarUnidade(unidade.id);
    }
    if (!this.podeEditar()) this.form.disable();
  }

  protected erroUnidade(): string {
    return mensagemErro(this.form.controls.unidadeId);
  }

  protected salvar(): void {
    const id = this.id();
    this.envio.executar(
      this.form,
      (context) =>
        id
          ? this.turmas.atualizar(id, this.form.payload, context)
          : this.turmas.criar(this.form.payload, context),
      () => {
        this.toast.sucesso('Turma salva.');
        this.voltar();
      },
    );
  }

  protected async alternar(): Promise<void> {
    const turma = this.turma()!;
    if (turma.ativo) {
      const ok = await this.dialogos.confirmar(
        'Desativar turma',
        `${turma.serie} ${turma.nome} sai das listas ativas.`,
        'Desativar',
        true,
      );
      if (!ok) return;
    }
    const { unidadeId, anoLetivo, serie, nome, turno } = turma;
    const operacao: Observable<unknown> = turma.ativo
      ? this.turmas.desativar(turma.id)
      : this.turmas.atualizar(turma.id, {
          unidadeId,
          anoLetivo,
          serie,
          nome,
          turno,
          ativo: true,
        });
    operacao.subscribe({
      next: () => {
        this.toast.sucesso(turma.ativo ? 'Turma desativada.' : 'Turma reativada.');
        this.voltar();
      },
      error: () => undefined,
    });
  }

  private exibir(turma: Turma): void {
    this.turma.set(turma);
    this.form.carregar(turma);
    if (!this.podeEditar()) this.form.disable();
  }

  private voltar(): void {
    void this.router.navigate(['/cadastros/turmas']);
  }
}
