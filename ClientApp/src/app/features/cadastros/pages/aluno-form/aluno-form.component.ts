import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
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
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { ToastService } from '@shared/services/toast.service';
import { opcoesEstado } from '@shared/utils/estados';
import { AlunoForm, EFEITO_SITUACAO } from '../../forms/aluno.form';
import { AlunosService } from '../../services/cadastros.services';

@Component({
  selector: 'app-aluno-form-page',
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
  templateUrl: './aluno-form.component.html',
  styles: `
    app-seletor {
      margin-top: 1rem;
    }
  `,
})
export class AlunoFormComponent implements OnInit {
  readonly id = input<string>();

  private readonly alunos = inject(AlunosService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly form = new AlunoForm();
  protected readonly envio = new Envio();
  protected readonly nome = signal('');
  protected readonly turmas = inject(FontesSeletor).turmas();
  protected readonly titulo = computed(() => (this.id() ? this.nome() || 'Aluno' : 'Novo aluno'));
  private readonly situacao = toSignal(this.form.controls.situacao.valueChanges, {
    initialValue: this.form.controls.situacao.value,
  });
  protected readonly campos = computed<CampoConfig[]>(() => [
    {
      nome: 'matricula',
      rotulo: 'Matrícula',
      ajuda: this.id()
        ? 'A alteração da matrícula é registrada na auditoria.'
        : 'Letras, números, ponto, barra e hífen.',
    },
    { nome: 'nome', rotulo: 'Nome completo' },
    { nome: 'dataNascimento', rotulo: 'Data de nascimento', tipo: 'date', ajuda: 'Opcional.' },
    {
      nome: 'situacao',
      rotulo: 'Situação',
      tipo: 'select',
      opcoes: opcoesEstado('aluno').slice(1),
      ajuda: EFEITO_SITUACAO[this.situacao()],
    },
  ]);

  constructor() {
    acompanharFormulario(() => this.form);
  }

  ngOnInit(): void {
    const id = this.id();
    if (!id) return;
    this.alunos.obter(id).subscribe((aluno) => {
      this.form.carregar(aluno);
      this.nome.set(aluno.nome);
    });
  }

  protected erroTurma(): string {
    return mensagemErro(this.form.controls.turmaId);
  }

  protected salvar(): void {
    const id = this.id();
    this.envio.executar(
      this.form,
      (context) =>
        id
          ? this.alunos.atualizar(id, this.form.payload, context)
          : this.alunos.criar(this.form.payload, context),
      () => {
        this.toast.sucesso('Aluno salvo.');
        void this.router.navigate(['/cadastros/alunos']);
      },
    );
  }
}
