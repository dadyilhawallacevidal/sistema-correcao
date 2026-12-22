import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { ReactiveFormsModule } from '@angular/forms';
import { switchMap } from 'rxjs';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { CampoConfig, Opcao } from '@shared/models/campo.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { ToastService } from '@shared/services/toast.service';
import { VinculoForm } from '../../forms/vinculo.form';
import { Vinculo } from '../../models/admin.model';
import { UsuariosService } from '../../services/admin.services';
import { OpcoesVinculoService } from '../../services/opcoes-vinculo.service';

@Component({
  selector: 'app-usuario-vinculos',
  imports: [ReactiveFormsModule, DynamicFormComponent],
  templateUrl: './usuario-vinculos.component.html',
})
export class UsuarioVinculosComponent implements OnInit {
  readonly usuarioId = input.required<string>();
  readonly empresaId = input.required<string | null>();
  readonly somenteLeitura = input(false);

  private readonly usuarios = inject(UsuariosService);
  private readonly opcoes = inject(OpcoesVinculoService);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);

  protected readonly form = new VinculoForm();
  protected readonly vinculos = signal<Vinculo[]>([]);
  protected readonly clientes = signal<Opcao<string>[]>([]);
  private readonly clienteEscolhido = toSignal(this.form.controls.clienteId.valueChanges, { initialValue: '' });
  private readonly unidades = toSignal(
    this.form.controls.clienteId.valueChanges.pipe(switchMap((id) => this.opcoes.unidadesDo(id))),
    { initialValue: [] as Opcao<string>[] },
  );

  /** `GET /unidades` não lista outro cliente: a unidade já gravada precisa seguir como opção. */
  private readonly opcoesUnidade = computed<Opcao<string>[]>(() => {
    const unidades = this.unidades();
    const atual = this.vinculos().find((v) => v.clienteId === this.clienteEscolhido());
    if (!atual?.unidadeId || unidades.some((u) => u.valor === atual.unidadeId)) return unidades;
    const rotulo = `Mantida a unidade atual: ${atual.unidadeNome ?? 'uma unidade'}`;
    return [...unidades, { valor: atual.unidadeId, rotulo }];
  });

  protected readonly campos = computed<CampoConfig[]>(() => [
    {
      nome: 'clienteId',
      rotulo: 'Cliente',
      tipo: 'select',
      opcoes: [{ valor: '', rotulo: 'Selecione…' }, ...this.clientes()],
    },
    {
      nome: 'unidadeId',
      rotulo: 'Unidade',
      tipo: 'select',
      opcoes: [{ valor: '', rotulo: 'Rede toda' }, ...this.opcoesUnidade()],
      ajuda: 'Só é possível restringir a uma unidade no cliente ativo.',
    },
  ]);

  constructor() {
    // Regravar o vínculo não pode trocar o alcance sem o usuário pedir.
    this.form.controls.clienteId.valueChanges.pipe(takeUntilDestroyed()).subscribe(() => this.manterUnidadeAtual());
  }

  ngOnInit(): void {
    this.carregar();
    this.opcoes.clientesDa(this.empresaId()).subscribe((c) => this.clientes.set(c));
  }

  protected adicionar(): void {
    const vinculo = this.form.payload;
    if (!vinculo) {
      this.toast.erro('Escolha um cliente.');
      return;
    }
    this.usuarios.vincular(this.usuarioId(), vinculo.clienteId, vinculo.unidadeId).subscribe({
      next: () => {
        this.toast.sucesso('Acesso ao cliente salvo.');
        this.form.reset();
        this.carregar();
      },
      error: () => undefined, // o interceptor já avisou
    });
  }

  protected async remover(vinculo: Vinculo): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Remover acesso',
      `O usuário deixa de acessar ${vinculo.clienteNome}.`,
      'Remover',
      true,
    );
    if (!ok) return;
    this.usuarios.desvincular(this.usuarioId(), vinculo.clienteId).subscribe(() => this.carregar());
  }

  private carregar(): void {
    this.usuarios.vinculos(this.usuarioId()).subscribe((v) => {
      this.vinculos.set(v);
      if (this.form.controls.unidadeId.pristine) this.manterUnidadeAtual();
    });
  }

  private manterUnidadeAtual(): void {
    const { clienteId, unidadeId } = this.form.controls;
    unidadeId.setValue(this.vinculos().find((v) => v.clienteId === clienteId.value)?.unidadeId ?? '');
    unidadeId.markAsPristine();
  }
}
