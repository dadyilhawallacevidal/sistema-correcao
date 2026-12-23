import { Component, OnInit, computed, inject, input, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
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
import { perfilDaVersao } from '../../utils/perfil';
import { TIPOS } from '../../utils/rotulos';

const ORIGENS = [
  { valor: 'Arquivo', rotulo: 'Enviar arquivo' },
  { valor: 'Desenho', rotulo: 'Desenhar no sistema' },
];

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
  /** Por que parte do cadastro está bloqueada; vazio quando tudo pode mudar. */
  protected readonly bloqueio = computed(() => {
    const t = this.template();
    if (t?.emUso) return 'Template publicado ou em uso: só o nome pode mudar.';
    return t?.layoutPublicado
      ? 'Template publicado: só o nome e a origem do master podem mudar.'
      : '';
  });
  protected readonly voltar = computed(() =>
    this.id() ? ['/templates', this.id()] : ['/templates'],
  );
  private readonly versao = toSignal(this.form.controls.versaoTxt.valueChanges, {
    initialValue: null,
  });
  private readonly origem = toSignal(this.form.controls.origemMaster.valueChanges, {
    initialValue: 'Arquivo',
  });
  protected readonly campos = computed<CampoConfig[]>(() => {
    const perfil = perfilDaVersao(this.versao());
    // O cartão desenhado nasce sem código de deficiência; o enviado como arquivo segue a versão.
    const codigoVazio = this.origem() === 'Desenho' ? '0' : `padrão da versão (${perfil?.letras})`;
    return [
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
      {
        nome: 'origemMaster',
        rotulo: 'Origem do master',
        tipo: 'select',
        opcoes: ORIGENS,
        ajuda: 'O cartão enviado como imagem ou desenhado aqui no sistema.',
      },
      {
        nome: 'qtdFlags',
        rotulo: 'Campos do aplicador (flags)',
        tipo: 'number',
        ajuda: perfil
          ? `0 a 8. Vazio = padrão da versão (${perfil.flags.length}).`
          : 'Esta versão do .txt não usa.',
      },
      {
        nome: 'qtdCodigoDeficiencia',
        rotulo: 'Letras do código de deficiência',
        tipo: 'number',
        ajuda: perfil
          ? `0 a 12, em linhas de ${perfil.porLinha}. Vazio = ${codigoVazio}.`
          : 'Esta versão do .txt não usa.',
      },
    ];
  });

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
    // Lido antes do envio: o cadastro novo desenhado segue direto para o editor.
    const desenhar = !id && this.form.controls.origemMaster.value === 'Desenho';
    this.envio.executar(
      this.form,
      (context) =>
        id
          ? this.templates.atualizar(id, this.form.payload, context)
          : this.templates.criar(this.form.payload, context),
      (salvo) => {
        this.toast.sucesso('Template salvo.');
        void this.router.navigate(['/templates', id ?? salvo.id, ...(desenhar ? ['desenho'] : [])]);
      },
    );
  }
}
