/*
 * Estado do editor: documento imutável em signals, seleção, operações, encaixe, zoom e
 * desfazer/refazer. A página o provê; os componentes o injetam.
 */
import { Injectable, computed, signal } from '@angular/core';
import {
  Bolha,
  DocumentoDesenho,
  Elemento,
  FundoDaPagina,
  MarcaDagua,
  Pagina,
  PerfilDoDesenho,
} from '../../models/desenho.model';
import {
  ItemDaPaleta,
  LIMITES,
  elementoNovo,
  idLivre,
  posicaoPadrao,
  totalDeCaracteres,
} from '../utils/elementos';
import {
  ALTURA_PAGINA,
  Caixa,
  LARGURA_PAGINA,
  arredondar,
  caixaDoElemento,
  encaixar,
  linhasDoCodigo,
  mmParaPontos,
  totalDeQuestoes,
} from '../utils/geometria';

export const ZOOM_MINIMO = 25;
export const ZOOM_MAXIMO = 200;
export const PASSOS_DE_ENCAIXE_MM = [0.5, 1, 2, 5];
/** Estados guardados para desfazer (o contrato pede ao menos 50). */
export const HISTORICO = 100;

export type Alca = 'n' | 's' | 'e' | 'w' | 'ne' | 'nw' | 'se' | 'sw';

export interface ContextoDoCartao {
  qtdQuestoes: number;
  qtdAlternativas: number;
}

export const documentoVazio = (): DocumentoDesenho => ({
  versaoEsquema: 2,
  pagina: { largura: LARGURA_PAGINA, altura: ALTURA_PAGINA },
  bolha: { raio: 23, espessura: 3 },
  elementos: [],
});

const PERFIL_VAZIO: PerfilDoDesenho = { flags: [], letrasCodigo: '', porLinha: 5 };

const limitar = (v: number, minimo: number, maximo: number) =>
  Math.min(maximo, Math.max(minimo, v));

/** Inteiro para longe do zero: uma correção de borda nunca fica aquém da borda. */
const paraLonge = (v: number) => Math.sign(v) * Math.ceil(Math.abs(v));

/**
 * Passo arrastado, inteiro e entre o mínimo e o que cabe nos `vaos` até a borda da página;
 * o que já passa da borda não é puxado de volta, só não cresce.
 */
function passoArrastado(
  atual: number,
  novo: number,
  vaos: number,
  espaco: number,
  minimo: number,
): number {
  const maximo = Math.max(atual, Math.floor(espaco / vaos));
  return Math.max(minimo, Math.min(maximo, arredondar(novo)));
}

/** Aplica o redimensionamento a um elemento, dentro da página; o resultado só tem inteiros. */
function redimensionado(
  e: Elemento,
  alca: Alca,
  dx: number,
  dy: number,
  raio: number,
  perfil: PerfilDoDesenho,
  ajustar: (v: number) => number,
): Elemento {
  switch (e.tipo) {
    case 'Linha': {
      const horizontal = e.orientacao === 'horizontal';
      const delta = horizontal ? dx : dy;
      const origem = horizontal ? e.x : e.y;
      const fim = origem + e.comprimento;
      const inicio = horizontal ? alca.includes('w') : alca.includes('n');
      const pagina = horizontal ? LARGURA_PAGINA : ALTURA_PAGINA;
      const novaOrigem = inicio ? limitar(ajustar(origem + delta), 0, fim - 8) : origem;
      const comprimento = inicio
        ? fim - novaOrigem
        : Math.max(8, Math.min(pagina, ajustar(fim + delta)) - origem);
      return { ...e, comprimento, ...(horizontal ? { x: novaOrigem } : { y: novaOrigem }) };
    }
    case 'GradeDeQuestoes': {
      const minimo = Math.ceil(2.3 * raio);
      const colunas = Math.ceil(totalDeQuestoes(e) / e.questoesPorColuna);
      const linhas = Math.min(e.questoesPorColuna, totalDeQuestoes(e));
      const largura = (colunas - 1) * e.passoColuna + (e.alternativas - 1) * e.passoAlternativa;
      const maximo = Math.max(1, (LARGURA_PAGINA - raio - e.x) / largura);
      const fator = largura > 0 ? Math.min(maximo, Math.max(0, largura + dx) / largura) : 1;
      // No limite, arredonda para baixo: a soma dos passos não pode passar da borda.
      const inteiro = fator === maximo ? Math.floor : arredondar;
      return {
        ...e,
        passoAlternativa: Math.max(minimo, inteiro(e.passoAlternativa * fator)),
        passoColuna: Math.max(minimo, inteiro(e.passoColuna * fator)),
        passoQuestao:
          linhas > 1
            ? passoArrastado(
                e.passoQuestao,
                e.passoQuestao + dy / (linhas - 1),
                linhas - 1,
                ALTURA_PAGINA - raio - e.y,
                minimo,
              )
            : e.passoQuestao,
      };
    }
    case 'QuadroDeFlags': {
      const minimo = Math.ceil(2.3 * raio);
      const vaos = e.itens.length - 1;
      const altura = ALTURA_PAGINA - raio - e.y;
      return {
        ...e,
        passoY:
          vaos > 0
            ? passoArrastado(e.passoY, e.passoY + dy / vaos, vaos, altura, minimo)
            : e.passoY,
        larguraRotulo: passoArrastado(
          e.larguraRotulo,
          e.larguraRotulo + dx,
          1,
          LARGURA_PAGINA - 1.7 * raio - e.x,
          minimo,
        ),
      };
    }
    case 'CodigoDeficiencia': {
      const minimo = Math.ceil(2.3 * raio);
      // A alça acompanha o ponteiro: o arraste se divide pelos vãos que o código tem.
      const vaosX = Math.min(perfil.porLinha, perfil.letrasCodigo.length) - 1;
      const vaosY = linhasDoCodigo(e, perfil) - 1;
      const largura = LARGURA_PAGINA - raio - e.x;
      const altura = ALTURA_PAGINA - raio - e.y;
      return {
        ...e,
        passoX:
          vaosX > 0
            ? passoArrastado(e.passoX, e.passoX + dx / vaosX, vaosX, largura, minimo)
            : e.passoX,
        passoY:
          vaosY > 0
            ? passoArrastado(e.passoY, e.passoY + dy / vaosY, vaosY, altura, minimo)
            : e.passoY,
      };
    }
    case 'Imagem': {
      const caixa = redimensionadaLivre(e, alca, dx, dy, ajustar);
      return e.manterProporcao ? { ...e, ...proporcional(e, caixa, alca) } : { ...e, ...caixa };
    }
    default: {
      const [minimo, maximo] = e.tipo === 'Qr' ? LIMITES.qr : [LIMITES.minimoDaCaixa, ALTURA_PAGINA];
      return { ...e, ...redimensionadaLivre(e, alca, dx, dy, ajustar, minimo, maximo) };
    }
  }
}

/** As oito alças de uma caixa, dentro da página. */
function redimensionadaLivre(
  e: Caixa,
  alca: Alca,
  dx: number,
  dy: number,
  ajustar: (v: number) => number,
  minimo: number = LIMITES.minimoDaCaixa,
  maximo: number = ALTURA_PAGINA,
): Caixa {
  let { x, y, largura, altura } = e;
  const direita = x + largura;
  const base = y + altura;
  /** Maior medida que cabe entre a borda fixa do elemento e a da página. */
  const ate = (espaco: number) => Math.max(minimo, Math.min(maximo, espaco));
  if (alca.includes('e')) {
    largura = limitar(ajustar(direita + dx) - x, minimo, ate(LARGURA_PAGINA - x));
  }
  if (alca.includes('s')) {
    altura = limitar(ajustar(base + dy) - y, minimo, ate(ALTURA_PAGINA - y));
  }
  if (alca.includes('w')) {
    largura = limitar(direita - ajustar(x + dx), minimo, ate(direita));
    x = direita - largura;
  }
  if (alca.includes('n')) {
    altura = limitar(base - ajustar(y + dy), minimo, ate(base));
    y = base - altura;
  }
  return { x, y, largura, altura };
}

/**
 * Mantém a razão da caixa de antes: o lado que o gesto mais mudou manda, a borda oposta à alça
 * fica parada e o resultado não passa da página.
 */
function proporcional(antes: Caixa, livre: Caixa, alca: Alca): Caixa {
  const razao = antes.largura / antes.altura;
  const porLargura =
    alca === 'e' || alca === 'w'
      ? true
      : alca === 'n' || alca === 's'
        ? false
        : Math.abs(livre.largura / antes.largura - 1) >=
          Math.abs(livre.altura / antes.altura - 1);
  let largura = porLargura ? livre.largura : livre.altura * razao;
  const direita = antes.x + antes.largura;
  const base = antes.y + antes.altura;
  const espacoX = alca.includes('w') ? direita : LARGURA_PAGINA - antes.x;
  const espacoY = alca.includes('n') ? base : ALTURA_PAGINA - antes.y;
  largura = Math.floor(Math.min(largura, espacoX, espacoY * razao));
  const altura = Math.max(1, Math.round(largura / razao));
  return {
    x: alca.includes('w') ? direita - largura : antes.x,
    y: alca.includes('n') ? base - altura : antes.y,
    largura,
    altura,
  };
}

@Injectable()
export class EditorDesenho {
  private readonly atual = signal<DocumentoDesenho>(documentoVazio());
  private readonly salvo = signal<DocumentoDesenho>(this.atual());
  private readonly passado = signal<DocumentoDesenho[]>([]);
  private readonly futuro = signal<DocumentoDesenho[]>([]);
  /** Documento de antes do gesto em andamento (arraste de uma alça). */
  private antesDoGesto: DocumentoDesenho | null = null;
  /** Documento deixado pelo último movimento, para juntar as repetições de uma tecla. */
  private ultimoMovimento: DocumentoDesenho | null = null;

  readonly documento = this.atual.asReadonly();
  readonly perfil = signal<PerfilDoDesenho>(PERFIL_VAZIO);
  readonly cartao = signal<ContextoDoCartao>({ qtdQuestoes: 0, qtdAlternativas: 4 });
  readonly somenteLeitura = signal(false);
  readonly encaixe = signal(true);
  readonly passoMm = signal(1);
  readonly zoom = signal(60);

  private readonly selecao = signal<string | null>(null);
  readonly selecionado = computed(
    () => this.atual().elementos.find((e) => e.id === this.selecao()) ?? null,
  );
  readonly selecionadoId = computed(() => this.selecionado()?.id ?? null);
  /** No limite, inserir e duplicar não fazem nada: a tela precisa dizer por quê. */
  readonly noLimiteDeComponentes = computed(
    () => this.atual().elementos.length >= LIMITES.maximoDeElementos,
  );
  /** Acima do limite o servidor recusa o rascunho. */
  readonly textoExcedido = computed(
    () => totalDeCaracteres(this.atual().elementos) > LIMITES.maximoDeCaracteres,
  );
  readonly alterado = computed(() => this.atual() !== this.salvo());
  readonly podeDesfazer = computed(() => !this.somenteLeitura() && this.passado().length > 0);
  readonly podeRefazer = computed(() => !this.somenteLeitura() && this.futuro().length > 0);

  /** Abre um documento: sem histórico e sem alteração pendente. */
  carregar(documento: DocumentoDesenho): void {
    this.atual.set(documento);
    this.salvo.set(documento);
    this.passado.set([]);
    this.futuro.set([]);
    this.selecao.set(null);
    this.antesDoGesto = null;
  }

  /** O servidor gravou este documento. */
  marcarSalvo(documento: DocumentoDesenho): void {
    this.salvo.set(documento);
  }

  /** Documento novo já gravado no servidor (importação); dá para desfazer. */
  substituir(documento: DocumentoDesenho): void {
    this.registrar(this.atual());
    this.atual.set(documento);
    this.salvo.set(documento);
    this.selecao.set(null);
  }

  selecionar(id: string | null): void {
    this.selecao.set(id);
  }

  definirZoom(zoom: number): void {
    this.zoom.set(limitar(Math.round(zoom), ZOOM_MINIMO, ZOOM_MAXIMO));
  }

  /** Aplica o encaixe (quando ligado) a uma coordenada em pontos. */
  ajustar(pontos: number): number {
    return this.encaixe() ? encaixar(pontos, this.passoMm()) : arredondar(pontos);
  }

  /** Passo das setas do teclado: o do encaixe ou 1 ponto. */
  passoDoTeclado(): number {
    return this.encaixe() ? mmParaPontos(this.passoMm()) : 1;
  }

  /** `ponto` é a soltura na página; sem ele, o componente entra na posição padrão. */
  inserir(escolhido: ItemDaPaleta, ponto?: { x: number; y: number }): string | null {
    const documento = this.atual();
    if (this.somenteLeitura() || this.noLimiteDeComponentes()) return null;
    const origem = ponto ?? posicaoPadrao(escolhido.chave);
    let x = this.ajustar(origem.x);
    let y = this.ajustar(origem.y);
    // Clique repetido não empilha um componente exatamente sobre o outro.
    while (!ponto && documento.elementos.some((e) => e.x === x && e.y === y)) {
      x = this.ajustar(x + 60);
      y = this.ajustar(y + 60);
    }
    const novo = elementoNovo(
      escolhido,
      { ...this.cartao(), perfil: this.perfil(), existentes: documento.elementos },
      x,
      y,
    );
    const elemento = this.dentroDaPagina(novo);
    this.aplicar({ ...documento, elementos: [...documento.elementos, elemento] });
    this.selecao.set(elemento.id);
    return elemento.id;
  }

  /**
   * Move pelo deslocamento em pontos; a posição final obedece ao encaixe e à página. Com
   * `repeticao`, o movimento entra no passo do histórico do movimento anterior.
   */
  mover(id: string, dx: number, dy: number, repeticao = false): void {
    if (!dx && !dy) return;
    const antes = this.atual();
    this.trocar(
      id,
      (e) =>
        this.dentroDaPagina({
          ...e,
          x: dx ? this.ajustar(e.x + dx) : e.x,
          y: dy ? this.ajustar(e.y + dy) : e.y,
        }),
      repeticao && antes === this.ultimoMovimento,
    );
    if (this.atual() !== antes) this.ultimoMovimento = this.atual();
  }

  redimensionar(id: string, alca: Alca, dx: number, dy: number): void {
    const raio = this.atual().bolha.raio;
    this.trocar(id, (e) =>
      redimensionado(e, alca, dx, dy, raio, this.perfil(), (v) => this.ajustar(v)),
    );
  }

  /**
   * Redimensionamento em andamento: cada chamada parte do documento de antes do gesto, e o
   * gesto inteiro vale um passo do histórico (`concluirGesto`).
   */
  redimensionarNoGesto(id: string, alca: Alca, dx: number, dy: number): void {
    if (this.somenteLeitura()) return;
    const base = (this.antesDoGesto ??= this.atual());
    const raio = base.bolha.raio;
    this.atual.set({
      ...base,
      elementos: base.elementos.map((e) =>
        e.id === id
          ? redimensionado(e, alca, dx, dy, raio, this.perfil(), (v) => this.ajustar(v))
          : e,
      ),
    });
  }

  concluirGesto(): void {
    const antes = this.antesDoGesto;
    this.antesDoGesto = null;
    if (!antes) return;
    if (JSON.stringify(antes) === JSON.stringify(this.atual())) this.atual.set(antes);
    else this.registrar(antes);
  }

  /** Altera propriedades de um elemento (painel). */
  atualizar(id: string, parcial: Partial<Elemento>): void {
    this.trocar(id, (e) => {
      const novo = { ...e, ...parcial } as Elemento;
      // `quantidade` sem valor é omitida do documento.
      if (novo.tipo === 'GradeDeQuestoes' && novo.quantidade === undefined) delete novo.quantidade;
      return novo;
    });
  }

  atualizarBolha(parcial: Partial<Bolha>): void {
    const documento = this.atual();
    this.aplicar({ ...documento, bolha: { ...documento.bolha, ...parcial } });
  }

  /** `null` remove o fundo. */
  definirFundo(fundo: FundoDaPagina | null): void {
    this.mudarPagina('fundo', fundo && fundo.tipo !== 'nenhum' ? fundo : null);
  }

  /** `null` remove a marca d'água. */
  definirMarcaDagua(marca: MarcaDagua | null): void {
    this.mudarPagina('marcaDagua', marca);
  }

  private mudarPagina<C extends 'fundo' | 'marcaDagua'>(campo: C, valor: Pagina[C] | null): void {
    const documento = this.atual();
    if (JSON.stringify(documento.pagina[campo] ?? null) === JSON.stringify(valor)) return;
    const pagina = { ...documento.pagina };
    if (valor) pagina[campo] = valor;
    else delete pagina[campo];
    this.aplicar({ ...documento, pagina });
  }

  duplicar(id: string): void {
    const documento = this.atual();
    const origem = documento.elementos.find((e) => e.id === id);
    if (this.somenteLeitura() || !origem || this.noLimiteDeComponentes()) return;
    const folga = mmParaPontos(5);
    const copia = this.dentroDaPagina({
      ...structuredClone(origem),
      id: idLivre(origem.id, documento.elementos),
      x: origem.x + folga,
      y: origem.y + folga,
    });
    this.aplicar({ ...documento, elementos: [...documento.elementos, copia] });
    this.selecao.set(copia.id);
  }

  excluir(id: string): void {
    const documento = this.atual();
    const elementos = documento.elementos.filter((e) => e.id !== id);
    if (elementos.length === documento.elementos.length) return;
    this.aplicar({ ...documento, elementos });
  }

  desfazer(): void {
    const anterior = this.passado().at(-1);
    if (!anterior || this.somenteLeitura()) return;
    this.passado.update((p) => p.slice(0, -1));
    this.futuro.update((f) => [...f, this.atual()]);
    this.atual.set(anterior);
  }

  refazer(): void {
    const proximo = this.futuro().at(-1);
    if (!proximo || this.somenteLeitura()) return;
    this.futuro.update((f) => f.slice(0, -1));
    this.passado.update((p) => [...p, this.atual()]);
    this.atual.set(proximo);
  }

  private trocar(id: string, mudar: (e: Elemento) => Elemento, noMesmoPasso = false): void {
    const documento = this.atual();
    const antes = documento.elementos.find((e) => e.id === id);
    if (!antes) return;
    const depois = mudar(antes);
    if (JSON.stringify(antes) === JSON.stringify(depois)) return;
    this.aplicar(
      { ...documento, elementos: documento.elementos.map((e) => (e.id === id ? depois : e)) },
      noMesmoPasso,
    );
  }

  private aplicar(novo: DocumentoDesenho, noMesmoPasso = false): void {
    if (this.somenteLeitura()) return;
    if (!noMesmoPasso) this.registrar(this.atual());
    this.atual.set(novo);
  }

  private registrar(anterior: DocumentoDesenho): void {
    this.passado.update((p) => [...p, anterior].slice(-HISTORICO));
    this.futuro.set([]);
  }

  /** Empurra o elemento para dentro da página, se o contorno dele couber nela. */
  private dentroDaPagina<T extends Elemento>(e: T): T {
    const caixa = caixaDoElemento(e, this.atual().bolha, this.perfil());
    const corrigir = (inicio: number, tamanho: number, pagina: number) =>
      tamanho > pagina ? 0 : inicio < 0 ? -inicio : Math.min(0, pagina - (inicio + tamanho));
    const dx = corrigir(caixa.x, caixa.largura, LARGURA_PAGINA);
    const dy = corrigir(caixa.y, caixa.altura, ALTURA_PAGINA);
    return dx || dy ? { ...e, x: e.x + paraLonge(dx), y: e.y + paraLonge(dy) } : e;
  }
}
