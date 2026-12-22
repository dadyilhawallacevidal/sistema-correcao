import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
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
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { EmpresaForm } from '../../forms/empresa.form';
import { EmpresaCriada } from '../../models/admin.model';
import { EmpresasService } from '../../services/admin.services';

@Component({
  selector: 'app-empresa-form-page',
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
  templateUrl: './empresa-form.component.html',
})
export class EmpresaFormComponent implements OnInit {
  /** Parâmetro de rota; ausente na criação. */
  readonly id = input<string>();

  private readonly empresas = inject(EmpresasService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);

  protected readonly form = new EmpresaForm();
  protected readonly envio = new Envio();
  protected readonly nome = signal('');
  protected readonly logoUrl = signal<string | null>(null);
  protected readonly titulo = computed(() => (this.id() ? this.nome() || 'Empresa' : 'Nova empresa'));

  protected readonly campos = computed<CampoConfig[]>(() => [
    { nome: 'nome', rotulo: 'Nome' },
    { nome: 'slug', rotulo: 'Identificador (slug)', ajuda: 'Não pode ser alterado depois.' },
    { nome: 'dominio', rotulo: 'Domínio de acesso', ajuda: 'Define a identidade da tela de login.' },
    { nome: 'emailRemetente', rotulo: 'E-mail remetente', tipo: 'email' },
    // Só o AdminGeral muda a situação da empresa.
    ...(this.id() && this.auth.perfil() === 'AdminGeral'
      ? [{ nome: 'ativo', rotulo: 'Empresa ativa', tipo: 'checkbox' } as CampoConfig]
      : []),
  ]);

  protected readonly camposAdministrador: CampoConfig[] = [
    { nome: 'administrador.nome', rotulo: 'Nome do administrador' },
    { nome: 'administrador.email', rotulo: 'E-mail do administrador', tipo: 'email' },
  ];

  ngOnInit(): void {
    const id = this.id();
    if (!id) return;
    this.form.controls.administrador.disable();
    this.empresas.obter(id).subscribe((e) => {
      this.form.carregar(e);
      this.nome.set(e.nome);
      this.logoUrl.set(e.logoUrl);
    });
  }

  protected salvar(): void {
    const id = this.id();
    this.envio.executar(
      this.form,
      (context) =>
        id ? this.empresas.atualizar(id, this.form.payload, context) : this.empresas.criar(this.form.payload, context),
      (empresa) => {
        this.toast.sucesso('Empresa salva.');
        this.nome.set(empresa.nome);
        if (id) {
          this.atualizarSessao(id);
          return;
        }
        const { administrador } = empresa as EmpresaCriada;
        void this.dialogos
          .senhaTemporaria(administrador.email, administrador.senhaTemporaria)
          .then(() => this.router.navigate(['/admin/empresas', empresa.id]));
      },
    );
  }

  protected enviarLogo(arquivo: File): void {
    const id = this.id()!;
    this.empresas.enviarLogo(id, arquivo).subscribe({
      next: (r) => {
        this.logoUrl.set(r.logoUrl);
        this.atualizarSessao(id);
      },
      error: () => undefined, // o interceptor já avisou
    });
  }

  protected removerLogo(): void {
    const id = this.id()!;
    this.empresas.removerLogo(id).subscribe({
      next: () => {
        this.logoUrl.set(null);
        this.atualizarSessao(id);
      },
      error: () => undefined, // o interceptor já avisou
    });
  }

  /** Mudou a marca em uso: o shell e o tema refletem na hora. */
  private atualizarSessao(id: string): void {
    if (this.auth.me()?.empresa?.id === id) this.auth.carregarMe().subscribe();
  }
}
