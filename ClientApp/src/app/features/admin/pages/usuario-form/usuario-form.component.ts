import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AVISO_RESTRITO_A_UNIDADE, Perfil, aceitaVinculos } from '@core/models/perfil.model';
import { AuthService } from '@core/services/auth.service';
import { switchMap } from 'rxjs';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { PageHeaderComponent } from '@shared/components/page-header';
import { Envio } from '@shared/forms/envio';
import { CampoConfig, Opcao } from '@shared/models/campo.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { UsuarioVinculosComponent } from '../../components/usuario-vinculos';
import { UsuarioForm } from '../../forms/usuario.form';
import { VinculoForm } from '../../forms/vinculo.form';
import { PerfilCatalogo, Usuario, UsuarioCriado } from '../../models/admin.model';
import { EmpresasService, UsuariosService } from '../../services/admin.services';
import { OpcoesVinculoService } from '../../services/opcoes-vinculo.service';

@Component({
  selector: 'app-usuario-form-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    FormSecaoComponent,
    DynamicFormComponent,
    UsuarioVinculosComponent,
    FormAcoesComponent,
  ],
  templateUrl: './usuario-form.component.html',
})
export class UsuarioFormComponent implements OnInit {
  readonly id = input<string>();

  private readonly usuarios = inject(UsuariosService);
  private readonly empresas = inject(EmpresasService);
  private readonly opcoes = inject(OpcoesVinculoService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);

  protected readonly form = new UsuarioForm();
  protected readonly vinculo = new VinculoForm();
  protected readonly envio = new Envio();
  protected readonly usuario = signal<Usuario | null>(null);
  private readonly perfis = signal<PerfilCatalogo[]>([]);
  private readonly listaEmpresas = signal<Opcao<string>[]>([]);
  private readonly clientes = signal<Opcao<string>[]>([]);
  private readonly unidades = toSignal(
    this.vinculo.controls.clienteId.valueChanges.pipe(switchMap((id) => this.opcoes.unidadesDo(id))),
    { initialValue: [] as Opcao<string>[] },
  );
  private readonly perfilEscolhido = toSignal(this.form.controls.perfil.valueChanges, { initialValue: '' as Perfil | '' });

  protected readonly restrito = this.auth.restritoAUnidade;
  protected readonly aviso = AVISO_RESTRITO_A_UNIDADE;
  protected readonly plataforma = computed(() => this.auth.perfil() === 'AdminGeral');
  protected readonly proprio = computed(() => this.id() === this.auth.me()?.usuario.id);
  protected readonly titulo = computed(() => (this.id() ? (this.usuario()?.nome ?? 'Usuário') : 'Novo usuário'));
  protected readonly comVinculos = computed(() => {
    const perfil = this.perfilEscolhido();
    return perfil !== '' && aceitaVinculos(perfil);
  });
  /** Vínculos seguem o perfil salvo, não o que está sendo escolhido. */
  protected readonly vinculosSalvos = computed(() => {
    const u = this.usuario();
    return !!u && aceitaVinculos(u.perfil);
  });

  protected readonly campos = computed<CampoConfig[]>(() => [
    { nome: 'nome', rotulo: 'Nome' },
    { nome: 'email', rotulo: 'E-mail (login)', tipo: 'email' },
    {
      nome: 'perfil',
      rotulo: 'Perfil',
      tipo: 'select',
      opcoes: [{ valor: '', rotulo: 'Selecione…' }, ...this.perfis().map((p) => ({ valor: p.codigo, rotulo: p.nome }))],
    },
    ...(this.plataforma() && !this.id() && this.perfilEscolhido() !== 'AdminGeral'
      ? [
          {
            nome: 'empresaId',
            rotulo: 'Empresa',
            tipo: 'select',
            opcoes: [{ valor: '', rotulo: 'Selecione…' }, ...this.listaEmpresas()],
          } as CampoConfig,
        ]
      : []),
    ...(this.id() ? [{ nome: 'ativo', rotulo: 'Usuário ativo', tipo: 'checkbox' } as CampoConfig] : []),
  ]);

  protected readonly camposVinculo = computed<CampoConfig[]>(() => [
    {
      nome: 'clienteId',
      rotulo: 'Cliente',
      tipo: 'select',
      opcoes: [{ valor: '', rotulo: 'Sem acesso por enquanto' }, ...this.clientes()],
    },
    {
      nome: 'unidadeId',
      rotulo: 'Unidade',
      tipo: 'select',
      opcoes: [{ valor: '', rotulo: 'Rede toda' }, ...this.unidades()],
      ajuda: 'Só é possível restringir a uma unidade no cliente ativo.',
    },
  ]);

  ngOnInit(): void {
    if (this.restrito()) this.form.disable();
    this.usuarios.perfis().subscribe((p) => this.perfis.set(p));
    const id = this.id();
    if (id) {
      this.usuarios.obter(id).subscribe((u) => {
        this.form.carregar(u, this.proprio());
        if (this.restrito()) this.form.disable();
        this.usuario.set(u);
      });
      return;
    }
    if (this.plataforma()) {
      this.empresas
        .listarTodos({ ativo: true })
        .subscribe((l) => this.listaEmpresas.set(l.map((e) => ({ valor: e.id, rotulo: e.nome }))));
      this.form.controls.empresaId.valueChanges
        .pipe(switchMap((empresaId) => this.opcoes.clientesDa(empresaId)))
        .subscribe((c) => {
          this.clientes.set(c);
          this.vinculo.reset();
        });
      return;
    }
    this.opcoes.clientesDa(this.auth.me()?.empresa?.id ?? null).subscribe((c) => {
      this.clientes.set(c);
      const ativo = this.auth.me()?.clienteAtivo?.id;
      if (ativo) this.vinculo.controls.clienteId.setValue(ativo);
    });
  }

  protected salvar(): void {
    const id = this.id();
    if (!id && this.plataforma() && this.form.controls.perfil.value !== 'AdminGeral' && !this.form.controls.empresaId.value) {
      this.form.controls.empresaId.setErrors({ required: true });
      this.form.markAllAsTouched();
      return;
    }
    this.envio.executar(
      this.form,
      (context) =>
        id ? this.usuarios.atualizar(id, this.form.payload, context) : this.usuarios.criar(this.payloadNovo(), context),
      (usuario) => {
        this.toast.sucesso('Usuário salvo.');
        if (id) {
          this.usuario.set(usuario);
          if (this.proprio()) this.auth.carregarMe().subscribe();
          return;
        }
        const criado = usuario as UsuarioCriado;
        void this.dialogos
          .senhaTemporaria(criado.email, criado.senhaTemporaria)
          .then(() => this.router.navigate(['/admin/usuarios', criado.id]));
      },
    );
  }

  private payloadNovo() {
    const vinculo = this.comVinculos() ? this.vinculo.payload : null;
    return { ...this.form.payload, ...(vinculo ? { vinculos: [vinculo] } : {}) };
  }
}
