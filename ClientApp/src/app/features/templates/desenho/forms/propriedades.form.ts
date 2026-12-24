/*
 * Formulários do painel de propriedades. Medidas aparecem em mm e voltam em pontos inteiros;
 * o que não foi mexido mantém o valor original (sem arredondar de novo).
 */
import {
  AbstractControl,
  FormArray,
  FormControl,
  FormGroup,
  ValidatorFn,
  Validators,
} from '@angular/forms';
import { CampoConfig, Opcao } from '@shared/models/campo.model';
import { Bolha, Elemento, PerfilDoDesenho, TipoElemento } from '../../models/desenho.model';
import {
  FAMILIAS,
  LIMITES,
  NOME_DO_CAMPO,
  NOME_DO_DONO,
  rotuloDaFlag,
} from '../utils/elementos';
import { mmParaPontos, pontosParaMm } from '../utils/geometria';

export type Valor = string | number | boolean | null;

export interface Definicao {
  nome: string;
  rotulo: string;
  /** `percentual`: fração no documento (0,15), inteiro na tela (15). */
  tipo: 'medida' | 'inteiro' | 'percentual' | 'texto' | 'area' | 'cor' | 'escolha' | 'logico';
  /** Limites na unidade do documento (pontos, pt ou unidade). */
  limites?: readonly [number, number?];
  opcoes?: Opcao[];
  opcional?: boolean;
  /** Campo que o documento pode omitir: o valor mostrado, e que não é gravado se não mudar. */
  padrao?: Valor;
  ajuda?: string;
  maximoDeCaracteres?: number;
}

export const COR = /^#[0-9a-fA-F]{6}$/;

export const paraPercentual = (fracao: number): number => Math.round(fracao * 100);

const inteiro: ValidatorFn = (c) =>
  c.value === null || Number.isInteger(c.value) ? null : { inteiro: true };

function validadores(d: Definicao): ValidatorFn[] {
  const v: ValidatorFn[] = [];
  if (!d.opcional && d.tipo !== 'logico') v.push(Validators.required);
  if (d.tipo === 'inteiro') v.push(inteiro);
  if (d.maximoDeCaracteres) v.push(Validators.maxLength(d.maximoDeCaracteres));
  if (d.tipo === 'cor') v.push(Validators.pattern(COR));
  if (d.tipo === 'percentual') v.push(inteiro);
  if (d.limites) {
    const [minimo, maximo] = d.limites.map((l) =>
      d.tipo === 'medida' && l !== undefined ? pontosParaMm(l) : l,
    );
    v.push(Validators.min(minimo!));
    if (maximo !== undefined) v.push(Validators.max(maximo));
  }
  return v;
}

const medida = (nome: string, rotulo: string, extra: Partial<Definicao> = {}): Definicao => ({
  nome,
  rotulo: `${rotulo} (mm)`,
  tipo: 'medida',
  limites: [1],
  ...extra,
});
const numero = (nome: string, rotulo: string, limites: readonly [number, number?]): Definicao => ({
  nome,
  rotulo,
  tipo: 'inteiro',
  limites,
});
const logico = (nome: string, rotulo: string): Definicao => ({ nome, rotulo, tipo: 'logico' });
const cor = (nome: string, rotulo: string, ajuda?: string): Definicao => ({
  ajuda,
  nome,
  rotulo: `${rotulo} (#rrggbb)`,
  tipo: 'cor',
  padrao: '#000000',
});
const AJUDA_DA_COR_DA_BOLHA = 'Use uma cor escura: o leitor não enxerga anel claro.';
const escolha = (nome: string, rotulo: string, opcoes: Opcao[]): Definicao => ({
  nome,
  rotulo,
  tipo: 'escolha',
  opcoes,
});

const percentual = (nome: string, rotulo: string, limites: readonly [number, number]): Definicao => ({
  nome,
  rotulo: `${rotulo} (%)`,
  tipo: 'percentual',
  limites,
});
const opcoesDe = (o: Record<string, string>): Opcao[] =>
  Object.entries(o).map(([valor, rotulo]) => ({ valor, rotulo }));

const ALINHAMENTOS: Opcao[] = [
  { valor: 'esquerda', rotulo: 'Esquerda' },
  { valor: 'centro', rotulo: 'Centro' },
  { valor: 'direita', rotulo: 'Direita' },
];

export class PropriedadesForm extends FormGroup<Record<string, AbstractControl>> {
  readonly campos: CampoConfig[];
  private readonly definicoes: Definicao[];
  protected readonly originais: Record<string, unknown>;

  constructor(definicoes: Definicao[], valores: Record<string, unknown>) {
    super(
      Object.fromEntries(
        definicoes.map((d) => {
          const bruto = valores[d.nome] ?? d.padrao;
          const valor =
            typeof bruto === 'number' && d.tipo === 'medida'
              ? pontosParaMm(bruto)
              : typeof bruto === 'number' && d.tipo === 'percentual'
                ? paraPercentual(bruto)
                : ((bruto ?? null) as Valor);
          return [d.nome, new FormControl<Valor>(valor, validadores(d))];
        }),
      ),
    );
    this.definicoes = definicoes;
    this.originais = valores;
    this.campos = definicoes.map((d): CampoConfig => ({
      nome: d.nome,
      rotulo: d.rotulo,
      tipo:
        d.tipo === 'medida' || d.tipo === 'inteiro' || d.tipo === 'percentual'
          ? 'number'
          : d.tipo === 'escolha'
            ? 'select'
            : d.tipo === 'logico'
              ? 'checkbox'
              : d.tipo === 'area'
                ? 'textarea'
                : 'text',
      opcoes: d.opcoes,
      ajuda: d.ajuda,
    }));
  }

  /** Antes de aplicar: acerta o valor que depende de outros campos. */
  normalizar(): void {}

  /** Valores no formato do documento. */
  alteracoes(): Record<string, unknown> {
    return Object.fromEntries(
      this.definicoes.map((d) => {
        const valor = this.controls[d.nome].value as Valor;
        const original = this.originais[d.nome];
        if (original === undefined && valor === d.padrao) return [d.nome, undefined];
        if (d.tipo === 'medida' && typeof valor === 'number') {
          const igual = typeof original === 'number' && pontosParaMm(original) === valor;
          return [d.nome, igual ? original : mmParaPontos(valor)];
        }
        if (d.tipo === 'percentual' && typeof valor === 'number') {
          const igual = typeof original === 'number' && paraPercentual(original) === valor;
          return [d.nome, igual ? original : valor / 100];
        }
        if (d.tipo === 'cor' && typeof valor === 'string') return [d.nome, valor.toLowerCase()];
        return [d.nome, valor ?? (d.opcional ? undefined : valor)];
      }),
    );
  }
}

/** Só a última coluna pode ficar incompleta: (colunas − 1) × porColuna + 1 até colunas × porColuna. */
const faixaDoTotal = (colunas: number, porColuna: number) => ({
  minimo: (colunas - 1) * porColuna + 1,
  maximo: colunas * porColuna,
});

const totalNaFaixa: ValidatorFn = (grupo) => {
  const { colunas, questoesPorColuna, quantidade } = grupo.value as Record<string, number | null>;
  if (!colunas || !questoesPorColuna || quantidade === null) return null;
  const faixa = faixaDoTotal(colunas, questoesPorColuna);
  return quantidade < faixa.minimo || quantidade > faixa.maximo ? { faixaDoTotal: faixa } : null;
};

export class GradeForm extends PropriedadesForm {
  constructor(definicoes: Definicao[], valores: Record<string, unknown>) {
    super(definicoes, valores);
    this.addValidators(totalNaFaixa);
    this.updateValueAndValidity();
  }

  /** A caixa de seleção vale o campo `fundoNumeracao` do documento. */
  override alteracoes(): Record<string, unknown> {
    const { fundoCinza, ...resto } = super.alteracoes();
    const atual = this.originais['fundoNumeracao'];
    const fundo = fundoCinza ? 'cinza' : atual === undefined ? undefined : 'nenhum';
    return { ...resto, fundoNumeracao: fundo };
  }

  /** Mudaram as colunas ou as questões por coluna: o total vai para a faixa nova. */
  override normalizar(): void {
    const { colunas, questoesPorColuna, quantidade } = this.controls;
    const mudou =
      colunas.value !== this.originais['colunas'] ||
      questoesPorColuna.value !== this.originais['questoesPorColuna'];
    if (!mudou || quantidade.value === null || colunas.invalid || questoesPorColuna.invalid) return;
    const { minimo, maximo } = faixaDoTotal(colunas.value, questoesPorColuna.value);
    quantidade.setValue(Math.min(maximo, Math.max(minimo, quantidade.value)));
  }
}

type ItemControls = { nome: FormControl<string>; rotulo: FormControl<string> };

export class ItemDeFlagForm extends FormGroup<ItemControls> {
  readonly campos: CampoConfig[];

  constructor(item: { nome: string; rotulo: string }, nomes: string[]) {
    super({
      nome: new FormControl(item.nome, { nonNullable: true, validators: Validators.required }),
      rotulo: new FormControl(item.rotulo, {
        nonNullable: true,
        validators: Validators.maxLength(LIMITES.rotulo),
      }),
    });
    const opcoes = [...new Set([...nomes, item.nome])];
    this.campos = [
      {
        nome: 'nome',
        rotulo: 'Nome na correção',
        tipo: 'select',
        opcoes: opcoes.map((n) => ({ valor: n, rotulo: n })),
      },
      { nome: 'rotulo', rotulo: 'Texto impresso' },
    ];
  }
}

export class QuadroDeFlagsForm extends PropriedadesForm {
  readonly itens: FormArray<ItemDeFlagForm>;

  constructor(
    definicoes: Definicao[],
    valores: Record<string, unknown>,
    itens: { nome: string; rotulo: string }[],
    private readonly nomes: string[],
  ) {
    super(definicoes, valores);
    this.itens = new FormArray(itens.map((i) => new ItemDeFlagForm(i, nomes)));
    this.addControl('itens', this.itens);
  }

  get podeIncluir(): boolean {
    return this.itens.length < LIMITES.itensDoQuadro[1];
  }

  get podeRemover(): boolean {
    return this.itens.length > LIMITES.itensDoQuadro[0];
  }

  /** O item novo leva o próximo nome do perfil ainda sem uso. */
  incluir(usadosEmOutrosQuadros: string[] = []): void {
    if (!this.podeIncluir) return;
    const usados = new Set([...usadosEmOutrosQuadros, ...this.itens.getRawValue().map((i) => i.nome)]);
    const nome = this.nomes.find((n) => !usados.has(n)) ?? this.nomes.at(-1) ?? 'ausente';
    this.itens.push(new ItemDeFlagForm({ nome, rotulo: rotuloDaFlag(nome) }, this.nomes));
  }

  remover(indice: number): void {
    if (this.podeRemover) this.itens.removeAt(indice);
  }

  override alteracoes(): Record<string, unknown> {
    return { ...super.alteracoes(), itens: this.itens.getRawValue() };
  }
}

const razaoDoTraco: ValidatorFn = (grupo) => {
  const { raio, espessura } = grupo.value as { raio: number | null; espessura: number | null };
  if (!raio || !espessura) return null;
  const razao = mmParaPontos(espessura) / mmParaPontos(raio);
  const [minima, maxima] = LIMITES.razaoDoTraco;
  return razao < minima || razao > maxima ? { razaoDoTraco: true } : null;
};

/** Raio e traço das bolhas, iguais no cartão inteiro. */
export class CartaoForm extends PropriedadesForm {
  constructor(bolha: Bolha) {
    super(
      [
        medida('raio', 'Raio da bolha', {
          limites: LIMITES.raio,
          ajuda: 'De 1,19 a 3,73 mm (14 a 44 pontos).',
        }),
        medida('espessura', 'Traço da bolha', { ajuda: 'Entre 6% e 25% do raio.' }),
      ],
      { ...bolha },
    );
    this.addValidators(razaoDoTraco);
    this.updateValueAndValidity();
  }
}

const POSICAO = (centroDaBolha: boolean): Definicao[] => {
  const sufixo = centroDaBolha ? ' da 1ª bolha' : '';
  return [
    medida('x', `X${sufixo}`, { limites: [0, 2480] }),
    medida('y', `Y${sufixo}`, { limites: [0, 3508] }),
  ];
};

const CAIXA: Definicao[] = [medida('largura', 'Largura'), medida('altura', 'Altura')];

function definicoesDe(tipo: TipoElemento): Definicao[] {
  const fonte = (limites: readonly [number, number]) =>
    numero('tamanhoFonte', 'Tamanho da fonte (pt)', limites);
  const texto = (opcional: boolean): Definicao => ({
    nome: 'texto',
    rotulo: 'Texto',
    tipo: 'area',
    opcional,
    maximoDeCaracteres: LIMITES.texto,
  });
  switch (tipo) {
    case 'Qr':
      return [
        medida('largura', 'Largura', { limites: LIMITES.qr }),
        medida('altura', 'Altura', { limites: LIMITES.qr }),
      ];
    case 'Retangulo':
      return [
        medida('largura', 'Largura', { limites: [LIMITES.minimoDaCaixa] }),
        medida('altura', 'Altura', { limites: [LIMITES.minimoDaCaixa] }),
        medida('espessura', 'Espessura', { limites: LIMITES.espessuraDoTraco }),
        escolha('preenchimento', 'Preenchimento', [
          { valor: 'nenhum', rotulo: 'Nenhum' },
          { valor: 'cinza', rotulo: 'Cinza' },
        ]),
      ];
    case 'CaixaDeTexto':
    case 'Texto':
      return [
        ...CAIXA,
        ...(tipo === 'CaixaDeTexto'
          ? [
              medida('espessura', 'Borda', {
                limites: LIMITES.espessuraDaBorda,
                ajuda: '0 = sem borda.',
              }),
            ]
          : []),
        texto(tipo === 'CaixaDeTexto'),
        escolha(
          'familia',
          'Fonte',
          FAMILIAS.map((f) => ({ valor: f, rotulo: f })),
        ),
        fonte(LIMITES.fonteDoTexto),
        logico('negrito', 'Negrito'),
        logico('italico', 'Itálico'),
        logico('sublinhado', 'Sublinhado'),
        { nome: 'cor', rotulo: 'Cor do texto (#rrggbb)', tipo: 'cor' },
        escolha('alinhamento', 'Alinhamento', ALINHAMENTOS),
      ];
    case 'Linha':
      return [
        medida('comprimento', 'Comprimento', { limites: [LIMITES.minimoDaCaixa] }),
        escolha('orientacao', 'Orientação', [
          { valor: 'horizontal', rotulo: 'Horizontal' },
          { valor: 'vertical', rotulo: 'Vertical' },
        ]),
        medida('espessura', 'Espessura', { limites: LIMITES.espessuraDoTraco }),
      ];
    case 'Imagem':
      return [
        ...CAIXA,
        percentual('opacidade', 'Opacidade', [5, 100]),
        logico('manterProporcao', 'Manter a proporção'),
      ];
    case 'Logo':
      return [escolha('dono', 'Logo', opcoesDe(NOME_DO_DONO)), ...CAIXA];
    case 'CampoAluno':
      return [
        escolha('campo', 'Campo', opcoesDe(NOME_DO_CAMPO)),
        ...CAIXA,
        fonte(LIMITES.fonteDoCampo),
      ];
    case 'GradeDeQuestoes':
      return [
        numero('colunas', 'Colunas', LIMITES.colunas),
        numero('questoesPorColuna', 'Questões por coluna', LIMITES.questoesPorColuna),
        {
          // A faixa depende das colunas: quem confere é o validador do grupo.
          nome: 'quantidade',
          rotulo: 'Total de questões',
          tipo: 'inteiro',
          opcional: true,
          ajuda: 'Vazio = colunas × questões por coluna.',
        },
        numero('primeiraQuestao', 'Primeira questão', LIMITES.primeiraQuestao),
        numero('alternativas', 'Alternativas', LIMITES.alternativas),
        medida('passoAlternativa', 'Passo entre alternativas'),
        medida('passoQuestao', 'Passo entre questões'),
        medida('passoColuna', 'Passo entre colunas'),
        logico('numeracao', 'Número das questões'),
        logico('cabecalhoDeLetras', 'Cabeçalho de letras'),
        logico('letraNaBolha', 'Letra dentro da bolha'),
        logico('fundoCinza', 'Fundo cinza atrás dos números'),
        cor('corBolha', 'Cor das bolhas', AJUDA_DA_COR_DA_BOLHA),
        cor('corNumeracao', 'Cor dos números'),
      ];
    case 'QuadroDeFlags':
      return [
        medida('passoY', 'Passo entre linhas'),
        medida('larguraRotulo', 'Largura do texto'),
        cor('corBolha', 'Cor das bolhas', AJUDA_DA_COR_DA_BOLHA),
      ];
    case 'CodigoDeficiencia':
      return [
        medida('passoX', 'Passo horizontal'),
        medida('passoY', 'Passo vertical'),
        logico('rotulos', 'Letra dentro da bolha'),
        cor('corBolha', 'Cor das bolhas', AJUDA_DA_COR_DA_BOLHA),
      ];
  }
}

export function formularioDoElemento(e: Elemento, perfil: PerfilDoDesenho): PropriedadesForm {
  const porBolhas = ['GradeDeQuestoes', 'QuadroDeFlags', 'CodigoDeficiencia'].includes(e.tipo);
  const definicoes = [...POSICAO(porBolhas), ...definicoesDe(e.tipo)];
  const valores = { ...e } as unknown as Record<string, unknown>;
  if (e.tipo === 'GradeDeQuestoes') valores['fundoCinza'] = e.fundoNumeracao === 'cinza';
  if (e.tipo === 'QuadroDeFlags') {
    return new QuadroDeFlagsForm(definicoes, valores, e.itens, perfil.flags);
  }
  return e.tipo === 'GradeDeQuestoes'
    ? new GradeForm(definicoes, valores)
    : new PropriedadesForm(definicoes, valores);
}
