import { Component, inject, output, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { map, switchMap } from 'rxjs';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { CargaInicialForm } from '../../forms/carga-inicial.form';
import { CargaInicialResposta, Template } from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';

/** Importa os layouts embutidos do motor para o cliente ativo (idempotente). */
@Component({
  selector: 'app-carga-inicial',
  imports: [ReactiveFormsModule, RouterLink, AvisoComponent, DynamicFormComponent],
  templateUrl: './carga-inicial.component.html',
  styles: `
    :host {
      display: block;
      margin-bottom: 1rem;
    }
    form {
      display: flex;
      flex-wrap: wrap;
      align-items: flex-end;
      gap: 0.75rem;
    }
    app-dynamic-form {
      min-width: 220px;
    }
    ul {
      margin: 0.5rem 0 0;
    }
  `,
})
export class CargaInicialComponent {
  readonly concluida = output<void>();

  private readonly templates = inject(TemplatesService);
  private readonly dialogos = inject(DialogoService);

  protected readonly form = new CargaInicialForm();
  protected readonly envio = new Envio();
  protected readonly resultado = signal<CargaInicialResposta | null>(null);
  protected readonly criados = signal<Template[]>([]);
  protected readonly campos: CampoConfig[] = [
    {
      nome: 'conjunto',
      rotulo: 'Carga inicial',
      tipo: 'select',
      opcoes: [
        { valor: '', rotulo: 'Conjunto do cliente' },
        { valor: 'semed-manaus', rotulo: 'SEMED Manaus' },
        { valor: 'seduc-pa', rotulo: 'SEDUC-PA' },
        { valor: 'saquarema', rotulo: 'Saquarema' },
        { valor: 'boavista', rotulo: 'Boa Vista' },
        { valor: 'sjm', rotulo: 'São João de Meriti' },
      ],
    },
  ];

  protected async carregar(): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Carga inicial',
      'Cria como ativos os templates que vêm com o motor. Os códigos de QR já cadastrados são ignorados.',
      'Carregar',
    );
    if (!ok) return;
    this.envio.executar(
      this.form,
      (context) =>
        // A resposta só traz contagens: os criados saem da diferença entre as listas.
        this.templates.listarTodos().pipe(
          switchMap((antes) =>
            this.templates.cargaInicial(this.form.payload, context).pipe(
              switchMap((resposta) =>
                this.templates.listarTodos().pipe(
                  map((depois) => ({
                    resposta,
                    novos: depois.filter((t) => !antes.some((a) => a.id === t.id)),
                  })),
                ),
              ),
            ),
          ),
        ),
      ({ resposta, novos }) => {
        this.resultado.set(resposta);
        this.criados.set(novos);
        this.concluida.emit();
      },
    );
  }
}
