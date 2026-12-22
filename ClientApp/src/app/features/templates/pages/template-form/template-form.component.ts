import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { AvisoComponent } from '@shared/components/aviso';
import { DynamicFormComponent } from '@shared/components/dynamic-form';
import { FormAcoesComponent } from '@shared/components/form-acoes';
import { FormSecaoComponent } from '@shared/components/form-secao';
import { PageHeaderComponent } from '@shared/components/page-header';
import { Envio } from '@shared/forms/envio';
import { CampoConfig } from '@shared/models/campo.model';
import { ToastService } from '@shared/services/toast.service';
import { TemplateForm } from '../../forms/template.form';
import { TemplateDetalhe, VERSOES_TXT } from '../../models/templates.model';
import { TemplatesService } from '../../services/templates.service';
import { TIPOS } from '../../utils/rotulos';

@Component({
  selector: 'app-template-form-page',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    PageHeaderComponent,
    AvisoComponent,
    FormSecaoComponent,
    DynamicFormComponent,
    FormAcoesComponent,
  ],
  templateUrl: './template-form.component.html',
})
export class TemplateFormComponent implements OnInit {
  readonly id = input<string>();

  private readonly templates = inject(TemplatesService);
  private readonly router = inject(Router);
  private readonly toast = inject(ToastService);

  protected readonly form = new TemplateForm();
  protected readonly envio = new Envio();
  protected readonly template = signal<TemplateDetalhe | null>(null);

  protected readonly titulo = computed(() =>
    this.id() ? (this.template()?.nome ?? 'Template') : 'Novo template',
  );
  protected readonly travado = computed(() => {
    const t = this.template();
    return !!t && (t.emUso || !!t.layoutPublicado);
  });
  protected readonly voltar = computed(() =>
    this.id() ? ['/templates', this.id()] : ['/templates'],
  );
  protected readonly campos: CampoConfig[] = [
    { nome: 'nome', rotulo: 'Nome', inteira: true },
    { nome: 'tipo', rotulo: 'Tipo', tipo: 'select', opcoes: TIPOS },
    {
      nome: 'codigoQr',
      rotulo: 'Código do QR',
      tipo: 'number',
      ajuda: '1 a 99999, único no cliente.',
    },
    { nome: 'qtdQuestoes', rotulo: 'Questões', tipo: 'number', ajuda: '1 a 200.' },
    {
      nome: 'qtdAlternativas',
      rotulo: 'Alternativas por questão',
      tipo: 'number',
      ajuda: '2 a 10 (máximo de bolhas).',
    },
    {
      nome: 'versaoTxt',
      rotulo: 'Versão do .txt',
      tipo: 'select',
      opcoes: [
        { valor: null, rotulo: 'Padrão (1.2)' },
        ...VERSOES_TXT.map((v) => ({ valor: v, rotulo: v })),
      ],
      ajuda: 'Define os campos do quadro do aplicador.',
    },
  ];

  ngOnInit(): void {
    const id = this.id();
    if (!id) return;
    this.templates.detalhar(id).subscribe((t) => {
      this.form.carregar(t);
      this.template.set(t);
    });
  }

  protected salvar(): void {
    const id = this.id();
    this.envio.executar(
      this.form,
      (context) =>
        id
          ? this.templates.atualizar(id, this.form.payload, context)
          : this.templates.criar(this.form.payload, context),
      (salvo) => {
        this.toast.sucesso('Template salvo.');
        void this.router.navigate(['/templates', id ?? salvo.id]);
      },
    );
  }
}
