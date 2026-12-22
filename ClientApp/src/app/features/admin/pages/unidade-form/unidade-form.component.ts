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
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { ToastService } from '@shared/services/toast.service';
import { UnidadeForm } from '../../forms/unidade.form';
import { UnidadesService } from '../../services/admin.services';

@Component({
  selector: 'app-unidade-form-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    FormSecaoComponent,
    DynamicFormComponent,
    FormAcoesComponent,
  ],
  templateUrl: './unidade-form.component.html',
})
export class UnidadeFormComponent implements OnInit {
  readonly id = input<string>();

  private readonly unidades = inject(UnidadesService);
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly form = new UnidadeForm();
  protected readonly envio = new Envio();
  protected readonly nome = signal('');
  private readonly distritos = signal<string[]>([]);

  protected readonly podeEditar = computed(
    () => temPerfilMinimo(this.auth.perfil(), 'AdminCliente') && !this.auth.me()?.unidadeAtiva,
  );
  protected readonly titulo = computed(() => (this.id() ? this.nome() || 'Unidade' : 'Nova unidade'));
  protected readonly campos = computed<CampoConfig[]>(() => [
    { nome: 'nome', rotulo: 'Nome' },
    { nome: 'codigoInep', rotulo: 'Código INEP', ajuda: '8 dígitos (opcional).' },
    { nome: 'distrito', rotulo: 'Distrito', sugestoes: this.distritos() },
    { nome: 'ativo', rotulo: 'Unidade ativa', tipo: 'checkbox' },
  ]);

  ngOnInit(): void {
    if (!this.podeEditar()) this.form.disable();
    this.unidades.distritos().subscribe((d) => this.distritos.set(d));
    const id = this.id();
    if (!id) return;
    this.unidades.obter(id).subscribe((u) => {
      this.form.carregar(u);
      this.nome.set(u.nome);
    });
  }

  protected salvar(): void {
    const id = this.id();
    this.envio.executar(
      this.form,
      (context) =>
        id ? this.unidades.atualizar(id, this.form.payload, context) : this.unidades.criar(this.form.payload, context),
      () => {
        this.toast.sucesso('Unidade salva.');
        void this.router.navigate(['/admin/unidades']);
      },
    );
  }
}
