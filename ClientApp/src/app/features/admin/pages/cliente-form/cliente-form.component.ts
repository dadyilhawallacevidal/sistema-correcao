import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AuthService } from '@core/services/auth.service';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { LogoUploadComponent } from '@shared/components/logo-upload';
import { PageHeaderComponent } from '@shared/components/page-header';
import { TemaCamposComponent } from '@shared/components/tema-campos';
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { TEMA_PADRAO } from '@shared/models/tema.model';
import { ToastService } from '@shared/services/toast.service';
import { ClienteForm } from '../../forms/cliente.form';
import { Empresa } from '../../models/admin.model';
import { ClientesService, EmpresasService } from '../../services/admin.services';

@Component({
  selector: 'app-cliente-form-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    FormSecaoComponent,
    DynamicFormComponent,
    TemaCamposComponent,
    LogoUploadComponent,
    FormAcoesComponent,
  ],
  templateUrl: './cliente-form.component.html',
})
export class ClienteFormComponent implements OnInit {
  readonly id = input<string>();

  private readonly clientes = inject(ClientesService);
  private readonly empresas = inject(EmpresasService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly form = new ClienteForm();
  protected readonly envio = new Envio();
  protected readonly nome = signal('');
  protected readonly logoUrl = signal<string | null>(null);
  private readonly lista = signal<Empresa[]>([]);
  private readonly empresaId = toSignal(this.form.controls.empresaId.valueChanges, { initialValue: '' });

  protected readonly titulo = computed(() => (this.id() ? this.nome() || 'Cliente' : 'Novo cliente'));
  /** Cores que o cliente herda quando não define as próprias. */
  protected readonly temaBase = computed(
    () => this.lista().find((e) => e.id === this.empresaId())?.tema ?? TEMA_PADRAO,
  );
  protected readonly campos = computed<CampoConfig[]>(() => [
    {
      nome: 'empresaId',
      rotulo: 'Empresa',
      tipo: 'select',
      opcoes: [{ valor: '', rotulo: 'Selecione…' }, ...this.lista().map((e) => ({ valor: e.id, rotulo: e.nome }))],
    },
    { nome: 'nome', rotulo: 'Nome exibido' },
    { nome: 'slug', rotulo: 'Identificador (slug)', ajuda: 'Não pode ser alterado depois.' },
    { nome: 'dominio', rotulo: 'Domínio de acesso', ajuda: 'Define a identidade da tela de login.' },
    { nome: 'ativo', rotulo: 'Cliente ativo', tipo: 'checkbox' },
  ]);

  ngOnInit(): void {
    // Para o AdminEmpresa a API devolve só a própria, já pré-selecionada.
    this.empresas.listarTodos().subscribe((lista) => {
      this.lista.set(lista);
      const controle = this.form.controls.empresaId;
      if (!this.id() && lista.length === 1) controle.setValue(lista[0].id);
    });
    const id = this.id();
    if (!id) return;
    this.clientes.obter(id).subscribe((c) => {
      this.form.carregar(c);
      this.nome.set(c.nome);
      this.logoUrl.set(c.logoUrl);
    });
  }

  protected salvar(): void {
    const id = this.id();
    this.envio.executar(
      this.form,
      (context) =>
        id ? this.clientes.atualizar(id, this.form.payload, context) : this.clientes.criar(this.form.payload, context),
      (cliente) => {
        this.toast.sucesso('Cliente salvo.');
        this.nome.set(cliente.nome);
        this.auth.carregarMe().subscribe();
        if (!id) void this.router.navigate(['/admin/clientes', cliente.id]);
      },
    );
  }

  protected enviarLogo(arquivo: File): void {
    this.clientes.enviarLogo(this.id()!, arquivo).subscribe({
      next: (r) => {
        this.logoUrl.set(r.logoUrl);
        this.auth.carregarMe().subscribe();
      },
      error: () => undefined, // o interceptor já avisou
    });
  }

  protected removerLogo(): void {
    this.clientes.removerLogo(this.id()!).subscribe({
      next: () => {
        this.logoUrl.set(null);
        this.auth.carregarMe().subscribe();
      },
      error: () => undefined, // o interceptor já avisou
    });
  }
}
