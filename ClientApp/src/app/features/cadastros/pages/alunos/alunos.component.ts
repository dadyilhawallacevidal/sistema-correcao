import { Observable } from 'rxjs';
import { Component, OnInit, computed, inject, input, viewChild } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { temPerfilMinimo } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { ConsultaComponent } from '@shared/components/consulta';
import { PageHeaderComponent } from '@shared/components/page-header';
import { SeletorComponent } from '@shared/components/seletor';
import { AcaoLinha, Coluna, FILTRO_SITUACAO, FiltroSelect } from '@shared/models/consulta.model';
import { ParametrosListagem } from '@shared/models/pagina.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { FontesSeletor } from '@shared/services/fontes-seletor.service';
import { ToastService } from '@shared/services/toast.service';
import { classeEstado, opcoesEstado, rotuloEstado } from '@shared/utils/estados';
import { FiltroAlunosForm } from '../../forms/filtro-cadastros.form';
import { Aluno } from '../../models/cadastros.model';
import { AlunosService } from '../../services/cadastros.services';

@Component({
  selector: 'app-alunos-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    SeletorComponent,
    ConsultaComponent,
  ],
  templateUrl: './alunos.component.html',
  styles: `
    .filtros {
      margin-bottom: 1rem;
    }
  `,
})
export class AlunosComponent implements OnInit {
  /** `?turmaId=`, vindo da lista de turmas. */
  readonly turmaId = input<string>();

  private readonly alunos = inject(AlunosService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  private readonly consulta = viewChild<ConsultaComponent<Aluno>>(ConsultaComponent);
  private readonly fontes = inject(FontesSeletor);

  protected readonly filtro = new FiltroAlunosForm();
  protected readonly unidades = this.fontes.unidades();
  protected readonly turmas = this.fontes.turmas(() => ({
    unidadeId: this.filtro.controls.unidadeId.value ?? undefined,
  }));
  protected readonly restrito = this.auth.restritoAUnidade;
  protected readonly podeEditar = computed(() => temPerfilMinimo(this.auth.perfil(), 'Operador'));
  protected readonly buscar = (p: ParametrosListagem) =>
    this.alunos.listar({ ...p, ...this.filtro.parametros });

  protected readonly filtros: FiltroSelect[] = [
    { nome: 'situacao', rotulo: 'Situação', opcoes: opcoesEstado('aluno', 'Todas') },
    { ...FILTRO_SITUACAO, rotulo: 'Cadastro' },
  ];

  protected readonly colunas: Coluna<Aluno>[] = [
    { titulo: 'Matrícula', texto: (a) => a.matricula, ordenar: 'matricula' },
    { titulo: 'Nome', texto: (a) => a.nome, ordenar: 'nome' },
    { titulo: 'Unidade', texto: (a) => a.unidadeNome ?? '—' },
    { titulo: 'Turma', texto: (a) => a.turmaNome ?? '—' },
    {
      titulo: 'Situação',
      texto: (a) => rotuloEstado('aluno', a.situacao),
      pill: (a) => classeEstado('aluno', a.situacao),
    },
    {
      titulo: 'Cadastro',
      texto: (a) => (a.ativo ? 'Ativo' : 'Inativo'),
      pill: (a) => (a.ativo ? 'pill-success' : 'pill-neutral'),
    },
  ];

  protected readonly acoes: AcaoLinha<Aluno>[] = [
    {
      rotulo: 'Ver',
      executar: (a) => void this.router.navigate(['/cadastros/alunos', a.id]),
    },
    {
      rotulo: 'Editar',
      executar: (a) => void this.router.navigate(['/cadastros/alunos', a.id, 'editar']),
      visivel: () => this.podeEditar(),
    },
    {
      rotulo: (a) => (a.ativo ? 'Desativar' : 'Reativar'),
      executar: (a) => void this.alternar(a),
      visivel: () => this.podeEditar(),
    },
  ];

  constructor() {
    this.filtro.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.consulta()?.irPara(1));
  }

  ngOnInit(): void {
    if (this.restrito()) this.filtro.controls.unidadeId.disable({ emitEvent: false });
    const turmaId = this.turmaId();
    if (turmaId) this.filtro.controls.turmaId.setValue(turmaId, { emitEvent: false });
  }

  private async alternar(aluno: Aluno): Promise<void> {
    if (aluno.ativo) {
      const ok = await this.dialogos.confirmar(
        'Desativar aluno',
        `${aluno.nome} sai das listas ativas. Cartões e resultados permanecem.`,
        'Desativar',
        true,
      );
      if (!ok) return;
    }
    const { matricula, nome, dataNascimento, turmaId, situacao } = aluno;
    const operacao: Observable<unknown> = aluno.ativo
      ? this.alunos.desativar(aluno.id)
      : this.alunos.atualizar(aluno.id, {
          matricula,
          nome,
          dataNascimento,
          turmaId,
          situacao,
          ativo: true,
        });
    operacao.subscribe({
      next: () => {
        this.toast.sucesso(aluno.ativo ? 'Aluno desativado.' : 'Aluno reativado.');
        this.consulta()?.recarregar();
      },
      error: () => undefined,
    });
  }
}
