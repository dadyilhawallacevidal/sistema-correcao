import { HttpContext } from '@angular/common/http';
import { Component, computed, effect, inject, input, signal, untracked, viewChild } from '@angular/core';
import { RouterLink } from '@angular/router';
import { firstValueFrom, forkJoin } from 'rxjs';
import { SEM_TOAST } from '@core/interceptors/contexto';
import { AcompanharJobComponent } from '@shared/components/acompanhar-job';
import { AvisoComponent } from '@shared/components/aviso';
import { PageHeaderComponent } from '@shared/components/page-header';
import { Job, jobTerminado } from '@shared/models/job.model';
import { Problema, lerProblema } from '@shared/models/problema.model';
import { DialogoService } from '@shared/services/dialogo.service';
import { JobService } from '@shared/services/job.service';
import { ToastService } from '@shared/services/toast.service';
import { AvisoDeLayout, DesenhoResponse } from '../../../models/desenho.model';
import {
  ExtrairLayoutAceito,
  LayoutDetalhe,
  TemplateDetalhe,
} from '../../../models/templates.model';
import {
  ImportacaoRecente,
  ResumoDaImportacao,
  resumoDaImportacao,
} from '../../../services/importacao-recente';
import { TemplatesService } from '../../../services/templates.service';
import { usarPodeEditar } from '../../../utils/permissao';
import { AvisosEditorComponent } from '../../components/avisos-editor';
import { BarraEditorComponent } from '../../components/barra-editor';
import { ListaProblemasComponent } from '../../components/lista-problemas';
import { PaginaDesenhoComponent } from '../../components/pagina-desenho';
import { PainelPropriedadesComponent } from '../../components/painel-propriedades';
import { PaletaComponentesComponent, SolturaDaPaleta } from '../../components/paleta-componentes';
import { PartirDeTemplateComponent } from '../../components/partir-de-template';
import { PreviaDesenhoComponent } from '../../components/previa-desenho';
import { documentoDeDesenhoNovo } from '../../estado/desenho-novo';
import { EditorDesenho } from '../../estado/editor-desenho';
import { ImagensDoEditor } from '../../estado/imagens-do-editor';
import { DesenhoService } from '../../services/desenho.service';
import { nomeDoElemento } from '../../utils/elementos';

interface Previa {
  titulo: string;
  imagem: Blob | null;
  avisos: AvisoDeLayout[];
}

const SETAS: Record<string, [number, number]> = {
  ArrowLeft: [-1, 0],
  ArrowRight: [1, 0],
  ArrowUp: [0, -1],
  ArrowDown: [0, 1],
};

@Component({
  selector: 'app-editor-desenho-page',
  imports: [
    RouterLink,
    AcompanharJobComponent,
    AvisoComponent,
    PageHeaderComponent,
    AvisosEditorComponent,
    BarraEditorComponent,
    ListaProblemasComponent,
    PaginaDesenhoComponent,
    PainelPropriedadesComponent,
    PaletaComponentesComponent,
    PartirDeTemplateComponent,
    PreviaDesenhoComponent,
  ],
  providers: [EditorDesenho, ImagensDoEditor],
  templateUrl: './editor-desenho.component.html',
  styleUrl: './editor-desenho.component.scss',
  host: {
    '(document:keydown)': 'atalho($event)',
    '(window:beforeunload)': 'antesDeFechar($event)',
  },
})
export class EditorDesenhoComponent {
  readonly id = input.required<string>();

  private readonly templates = inject(TemplatesService);
  private readonly desenhos = inject(DesenhoService);
  private readonly importacoes = inject(ImportacaoRecente);
  private readonly jobs = inject(JobService);
  private readonly dialogos = inject(DialogoService);
  private readonly toast = inject(ToastService);
  protected readonly editor = inject(EditorDesenho);
  private readonly imagens = inject(ImagensDoEditor);
  private readonly pagina = viewChild(PaginaDesenhoComponent);
  private readonly podeEscrever = usarPodeEditar();
  /** Geração pedida nesta tela; `null` quando o job foi retomado depois de recarregar. */
  private aceito: ExtrairLayoutAceito | null = null;

  protected readonly template = signal<TemplateDetalhe | null>(null);
  protected readonly dados = signal<DesenhoResponse | null>(null);
  protected readonly salvando = signal(false);
  protected readonly erroAoCarregar = signal('');
  protected readonly conflito = signal(false);
  protected readonly erros = signal<string[]>([]);
  protected readonly jobId = signal<string | null>(null);
  protected readonly gerando = signal(false);
  protected readonly versaoGerada = signal<LayoutDetalhe | null>(null);
  protected readonly previa = signal<Previa | null>(null);
  protected readonly partindo = signal(false);
  protected readonly importacao = signal<ResumoDaImportacao | null>(null);
  protected readonly podeReprocessar = this.podeEscrever;

  protected readonly descricao = computed(() => {
    const t = this.template();
    return t
      ? `${t.codigoQr} · ${t.nome} · ${t.qtdQuestoes} questões · ${t.qtdAlternativas} alternativas`
      : '';
  });
  /** Por que o desenho não pode ser alterado; vazio quando pode. */
  protected readonly motivoDeLeitura = computed(() => {
    const t = this.template();
    if (!t) return '';
    if (t.tipo !== 'Prova') return 'Só templates de prova são desenhados no sistema.';
    if (t.origemMaster !== 'Desenho') {
      return 'Este template recebe o master por arquivo: mude a origem do master em Editar para desenhar aqui.';
    }
    return this.podeEscrever()
      ? ''
      : 'Somente leitura: só o administrador do cliente, sem escopo de unidade, altera o desenho.';
  });
  /**
   * Os do rascunho salvo mais as referências que desfazer e refazer trouxeram de volta a uma
   * imagem já apagada: o servidor só as veria depois de salvar.
   */
  protected readonly problemas = computed(() => {
    const salvos = this.dados()?.problemas ?? [];
    const { elementos, pagina } = this.editor.documento();
    const { fundo, marcaDagua } = pagina;
    const referencias = [
      ...elementos.flatMap((e) => (e.tipo === 'Imagem' ? [{ id: e.imagemId, de: e.id }] : [])),
      ...(fundo?.tipo === 'imagem' ? [{ id: fundo.imagemId!, de: null }] : []),
      ...(marcaDagua ? [{ id: marcaDagua.imagemId, de: null }] : []),
    ];
    const locais = referencias
      .filter((r) => this.imagens.ausente(r.id))
      .map((r) => ({
        codigo: 'imagem-ausente',
        mensagem: 'A imagem não existe mais neste template.',
        elementoId: r.de as string | null,
      }))
      .filter((l) => !salvos.some((p) => p.codigo === l.codigo && p.elementoId === l.elementoId));
    return [...salvos, ...locais];
  });
  protected readonly destacados = computed(
    () => new Set(this.problemas().flatMap((p) => p.elementoId ?? [])),
  );

  constructor() {
    effect(() => {
      this.id();
      untracked(() => this.carregar());
    });
  }

  protected carregar(): void {
    const id = this.id();
    this.template.set(null);
    this.dados.set(null);
    this.erroAoCarregar.set('');
    this.limparAvisos();
    this.previa.set(null);
    this.partindo.set(false);
    this.importacao.set(this.importacoes.retirar(id));
    this.jobId.set(null);
    this.aceito = null;
    this.gerando.set(false);
    this.versaoGerada.set(null);
    forkJoin({
      template: this.templates.detalhar(id),
      desenho: this.desenhos.obter(id),
    }).subscribe({
      next: ({ template, desenho }) => {
        this.template.set(template);
        this.dados.set(desenho);
        this.editor.cartao.set(template);
        this.editor.perfil.set(desenho.perfil);
        this.editor.somenteLeitura.set(!!this.motivoDeLeitura());
        // Desenho que ainda não existe já começa com a identificação e a estrutura de alinhamento.
        const novo = desenho.revisao === 0 && !desenho.documento.elementos.length;
        this.editor.carregar(
          novo && !this.motivoDeLeitura() ? documentoDeDesenhoNovo() : desenho.documento,
        );
        this.imagens.carregar(id);
        if (template.origemMaster === 'Desenho') this.retomar();
      },
      error: (erro) => this.erroAoCarregar.set(lerProblema(erro).title),
    });
  }

  private limparAvisos(): void {
    this.conflito.set(false);
    this.erros.set([]);
  }

  /** Página recarregada durante a geração: volta a acompanhar o job. */
  private retomar(): void {
    this.jobs
      .listar({ tipo: 'RenderizarDesenho', referenciaId: this.id(), tamanho: 1 })
      .subscribe(({ itens: [job] }) => {
        if (job && !jobTerminado(job)) {
          this.jobId.set(job.id);
          this.gerando.set(true);
        }
      });
  }

  protected soltar(s: SolturaDaPaleta): void {
    this.pagina()?.soltarDaPaleta(s.item, s.clientX, s.clientY);
  }

  async salvar(): Promise<boolean> {
    const dados = this.dados();
    if (!dados || this.salvando() || this.editor.somenteLeitura()) return false;
    const documento = this.editor.documento();
    this.salvando.set(true);
    this.limparAvisos();
    try {
      const salvo = await firstValueFrom(
        this.desenhos.salvar(this.id(), { revisao: dados.revisao, documento }, semToast()),
      );
      this.dados.set(salvo);
      this.editor.marcarSalvo(documento);
      // "Em uso" vem do desenho salvo.
      this.imagens.recarregar();
      this.toast.sucesso('Rascunho salvo.');
      return true;
    } catch (erro) {
      this.mostrar(lerProblema(erro));
      return false;
    } finally {
      this.salvando.set(false);
    }
  }

  protected async renderizar(): Promise<void> {
    const dados = this.dados();
    if (!dados || this.gerando() || this.editor.somenteLeitura()) return;
    const pendente = this.editor.alterado() || dados.revisao === 0;
    const motivo = await this.dialogos.pedirTexto(
      'Renderizar e extrair',
      (pendente ? 'O rascunho será salvo antes. ' : '') +
        'É criada uma versão de layout em rascunho; o master em uso não muda até a publicação.',
      { rotulo: 'Motivo', minimo: 3, maximo: 300 },
      'Renderizar',
    );
    if (motivo === null || (pendente && !(await this.salvar()))) return;
    this.limparAvisos();
    this.versaoGerada.set(null);
    this.gerando.set(true);
    try {
      const aceito = await firstValueFrom(
        this.desenhos.renderizar(
          this.id(),
          { revisao: this.dados()!.revisao, motivo },
          semToast(),
        ),
      );
      this.aceito = aceito;
      this.jobId.set(aceito.jobId);
    } catch (erro) {
      this.gerando.set(false);
      this.mostrar(lerProblema(erro));
    }
  }

  /** Cada consulta do job: cobre também o reprocessamento depois de uma falha. */
  protected acompanhado(job: Job): void {
    this.gerando.set(!jobTerminado(job));
  }

  protected concluido(job: Job): void {
    this.gerando.set(false);
    const id = this.id();
    const mostrar = (versao: number) =>
      this.templates.layout(id, versao).subscribe((l) => this.versaoGerada.set(l));
    if (this.aceito?.jobId === job.id) {
      mostrar(this.aceito.versao);
      return;
    }
    // Job retomado: a resposta do pedido se perdeu. A lista vem em versão decrescente.
    this.templates.layouts(id).subscribe((versoes) => {
      const nova = versoes.find((v) => v.origem === 'Desenho');
      if (nova) mostrar(nova.versao);
    });
  }

  protected async verPrevia(): Promise<void> {
    if (this.porSalvar() && !this.editor.somenteLeitura()) {
      const ok = await this.dialogos.confirmar(
        'Prévia do servidor',
        'A prévia mostra o rascunho salvo. Salvar as alterações antes?',
        'Salvar e ver',
      );
      if (!ok || !(await this.salvar())) return;
    }
    this.previa.set({ titulo: 'Prévia do rascunho salvo', imagem: null, avisos: [] });
    this.desenhos.previa(this.id()).subscribe({
      next: (imagem) => this.previa.update((p) => p && { ...p, imagem }),
      error: () => this.previa.set(null),
    });
  }

  protected verVersao(versao: LayoutDetalhe): void {
    this.previa.set({
      titulo: `Versão ${versao.versao}: pré-visualização`,
      imagem: null,
      avisos: versao.avisos,
    });
    this.templates.previa(this.id(), versao.versao).subscribe({
      next: (imagem) => this.previa.update((p) => p && { ...p, imagem }),
      error: () => this.previa.set(null),
    });
  }

  protected importado(resposta: DesenhoResponse): void {
    this.partindo.set(false);
    this.limparAvisos();
    this.dados.set(resposta);
    this.editor.perfil.set(resposta.perfil);
    this.editor.substituir(resposta.documento);
    this.importacao.set(resumoDaImportacao(resposta));
    this.imagens.recarregar();
    this.toast.sucesso('Desenho copiado. Confira os problemas antes de renderizar.');
  }

  protected async recarregar(): Promise<void> {
    const ok = await this.dialogos.confirmar(
      'Recarregar o desenho',
      'As alterações feitas aqui serão perdidas e a versão salva será aberta.',
      'Recarregar',
      true,
    );
    if (ok) this.carregar();
  }

  /** Há alteração, ou o desenho ainda não foi gravado. */
  private porSalvar(): boolean {
    return this.editor.alterado() || this.dados()?.revisao === 0;
  }

  /** Chamado pelo `canDeactivate` da rota. */
  podeSair(): boolean | Promise<boolean> {
    return (
      !this.editor.alterado() ||
      this.dialogos.confirmar(
        'Sair sem salvar',
        'Há alterações não salvas no desenho. Sair mesmo assim?',
        'Sair',
        true,
      )
    );
  }

  protected antesDeFechar(evento: Event): void {
    if (this.editor.alterado()) evento.preventDefault();
  }

  protected atalho(evento: KeyboardEvent): void {
    if (this.dialogos.atual()) return;
    const tecla = evento.key.length === 1 ? evento.key.toLowerCase() : evento.key;
    const comando = evento.ctrlKey || evento.metaKey;
    const campo = (evento.target as HTMLElement | null)?.closest?.('input, textarea, select');
    if (comando && tecla === 's') {
      evento.preventDefault();
      // O valor ainda no campo entra no documento antes de salvar.
      (campo as HTMLElement | null)?.blur();
      if (this.porSalvar()) void this.salvar();
      return;
    }
    if (campo) return;
    const id = this.editor.selecionadoId();
    if (comando) {
      if (tecla === 'z' && !evento.shiftKey) this.editor.desfazer();
      else if (tecla === 'y' || tecla === 'z') this.editor.refazer();
      else if (tecla === 'd' && id) this.editor.duplicar(id);
      else return;
    } else if ((tecla === 'Delete' || tecla === 'Backspace') && id) {
      this.editor.excluir(id);
    } else if (SETAS[tecla] && id && !this.editor.somenteLeitura()) {
      const passo = this.editor.passoDoTeclado() * (evento.shiftKey ? 10 : 1);
      // Tecla segurada: o deslocamento todo vale um passo do histórico.
      const [x, y] = SETAS[tecla];
      this.editor.mover(id, x * passo, y * passo, evento.repeat);
    } else if (tecla === 'Escape') {
      this.editor.selecionar(null);
      return;
    } else {
      return;
    }
    evento.preventDefault();
  }

  private mostrar(problema: Problema): void {
    if (problema.codigo === 'conflito') {
      this.conflito.set(true);
      return;
    }
    const elementos = this.editor.documento().elementos;
    const detalhes = Object.entries(problema.errors ?? {}).flatMap(([caminho, mensagens]) => {
      const indice = /elementos\[(\d+)\]/.exec(caminho)?.[1];
      const id = /^elementos\.(.+)$/.exec(caminho)?.[1];
      const alvo = indice ? elementos[Number(indice)] : elementos.find((e) => e.id === id);
      const prefixo = alvo ? `${nomeDoElemento(alvo)}: ` : '';
      return mensagens.map((m) => prefixo + m);
    });
    this.erros.set([problema.title, ...detalhes]);
  }
}

/** A página mostra os erros do salvar e do renderizar; sem toast duplicado. */
const semToast = () => new HttpContext().set(SEM_TOAST, true);
