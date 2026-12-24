/*
 * Esquema (400) e problemas principais do desenho, como em desenho-v1.md. Fica de fora a regra
 * `agrupamento`, que depende do motor de leitura. Não substitui o validador do backend.
 */
import {
  DocumentoDesenho,
  Elemento,
  LogosDisponiveis,
  PerfilDoDesenho,
  ProblemaDesenho,
} from '@features/templates/models/desenho.model';
import {
  FAMILIAS,
  LIMITES,
  imagensReferenciadas,
  nomeDoElemento,
  totalDeCaracteres,
} from '@features/templates/desenho/utils/elementos';
import {
  ALTURA_PAGINA,
  Caixa,
  LARGURA_PAGINA,
  bolhasDoElemento,
  caixaDoElemento,
  caixasDeTinta,
  distanciaAteCaixa,
  luminancia,
  questoesDaGrade,
  sobrepoem,
} from '@features/templates/desenho/utils/geometria';

const COR = /^#[0-9a-fA-F]{6}$/;
/** Pixels das imagens distintas de um documento. */
const LIMITE_DE_PIXELS = 30_000_000;

const CIRCULARES = /[●○◯⚪⚫◉◎◍⊙⦿⭕❍]/u;

/** Erros por caminho (`documento.elementos[3].alternativas`), para o 400 do `PUT`. */
export function errosDeEsquema(documento: DocumentoDesenho): Record<string, string[]> {
  const erros: Record<string, string[]> = {};
  const exigir = (caminho: string, ok: boolean, mensagem: string) => {
    if (!ok) erros[caminho] = [mensagem];
  };
  const inteiro = (caminho: string, v: unknown, minimo: number, maximo = Number.MAX_SAFE_INTEGER) =>
    exigir(
      caminho,
      typeof v === 'number' && Number.isInteger(v) && v >= minimo && v <= maximo,
      maximo === Number.MAX_SAFE_INTEGER
        ? `Use um inteiro a partir de ${minimo}.`
        : `Use um inteiro de ${minimo} a ${maximo}.`,
    );
  if (!documento || !Array.isArray(documento.elementos) || !documento.bolha) {
    return { documento: ['Documento inválido.'] };
  }
  const versao: number = documento.versaoEsquema;
  exigir('documento.versaoEsquema', versao === 1 || versao === 2, 'Use a versão 1 ou 2.');
  const decimal = (caminho: string, v: unknown, minimo: number, maximo: number) =>
    exigir(
      caminho,
      typeof v === 'number' && v >= minimo && v <= maximo && Math.round(v * 100) / 100 === v,
      `Use de ${minimo} a ${maximo}, com até duas casas.`,
    );
  const fundo = documento.pagina?.fundo;
  if (fundo && fundo.tipo !== 'nenhum') {
    exigir('documento.pagina.fundo.tipo', ['cor', 'imagem'].includes(fundo.tipo), 'Tipo inválido.');
    if (fundo.tipo === 'cor') {
      exigir('documento.pagina.fundo.cor', COR.test(fundo.cor ?? ''), 'Use uma cor #rrggbb.');
    }
    if (fundo.tipo === 'imagem') {
      exigir('documento.pagina.fundo.imagemId', !!fundo.imagemId, 'Escolha a imagem.');
      decimal('documento.pagina.fundo.opacidade', fundo.opacidade, 0, 0.5);
    }
  }
  const marca = documento.pagina?.marcaDagua;
  if (marca) {
    const c = 'documento.pagina.marcaDagua';
    exigir(`${c}.imagemId`, !!marca.imagemId, 'Escolha a imagem.');
    decimal(`${c}.opacidade`, marca.opacidade, 0.05, 0.5);
    inteiro(`${c}.escala`, marca.escala, 10, 100);
    inteiro(`${c}.rotacao`, marca.rotacao, -90, 90);
    if (marca.centro) {
      inteiro(`${c}.centro.x`, marca.centro.x, 0, LARGURA_PAGINA);
      inteiro(`${c}.centro.y`, marca.centro.y, 0, ALTURA_PAGINA);
    }
  }
  exigir(
    'documento.pagina',
    documento.pagina?.largura === LARGURA_PAGINA && documento.pagina?.altura === ALTURA_PAGINA,
    'A página é de 2480 × 3508.',
  );
  const { raio, espessura } = documento.bolha;
  inteiro('documento.bolha.raio', raio, ...LIMITES.raio);
  inteiro('documento.bolha.espessura', espessura, 1);
  exigir(
    'documento.bolha.espessura',
    espessura / raio >= LIMITES.razaoDoTraco[0] && espessura / raio <= LIMITES.razaoDoTraco[1],
    'O traço deve ficar entre 6% e 25% do raio.',
  );
  const dosElementos = [
    documento.elementos.length > LIMITES.maximoDeElementos && 'Use no máximo 200 componentes.',
    totalDeCaracteres(documento.elementos) > LIMITES.maximoDeCaracteres &&
      'O texto do cartão passa de 20 000 caracteres.',
  ].filter((m): m is string => !!m);
  if (dosElementos.length) erros['documento.elementos'] = dosElementos;

  const ids = new Set<string>();
  documento.elementos.forEach((e, i) => {
    const c = (campo: string) => `documento.elementos[${i}].${campo}`;
    exigir(c('id'), /^[A-Za-z0-9_-]{1,40}$/.test(e.id) && !ids.has(e.id), 'Id inválido ou repetido.');
    ids.add(e.id);
    // Coordenadas negativas passam no esquema: viram o problema `fora-da-pagina`.
    inteiro(c('x'), e.x, -LARGURA_PAGINA);
    inteiro(c('y'), e.y, -ALTURA_PAGINA);
    const texto = (campo: string, v: string, minimo: number, maximo: number) => {
      exigir(c(campo), typeof v === 'string' && v.length >= minimo && v.length <= maximo,
        `Use de ${minimo} a ${maximo} caracteres.`);
    };
    switch (e.tipo) {
      case 'Qr':
        inteiro(c('largura'), e.largura, ...LIMITES.qr);
        inteiro(c('altura'), e.altura, ...LIMITES.qr);
        break;
      case 'Retangulo':
        inteiro(c('largura'), e.largura, LIMITES.minimoDaCaixa);
        inteiro(c('altura'), e.altura, LIMITES.minimoDaCaixa);
        inteiro(c('espessura'), e.espessura, ...LIMITES.espessuraDoTraco);
        break;
      case 'CaixaDeTexto':
      case 'Texto':
        inteiro(c('largura'), e.largura, 1);
        inteiro(c('altura'), e.altura, 1);
        inteiro(c('tamanhoFonte'), e.tamanhoFonte, ...LIMITES.fonteDoTexto);
        if (e.tipo === 'CaixaDeTexto') {
          inteiro(c('espessura'), e.espessura, ...LIMITES.espessuraDaBorda);
        }
        texto('texto', e.texto, e.tipo === 'Texto' ? 1 : 0, LIMITES.texto);
        exigir(c('familia'), FAMILIAS.includes(e.familia ?? 'DejaVu Sans'), 'Família desconhecida.');
        exigir(c('cor'), COR.test(e.cor ?? '#000000'), 'Use uma cor #rrggbb.');
        for (const campo of ['negrito', 'italico', 'sublinhado'] as const) {
          exigir(c(campo), typeof e[campo] === 'boolean', 'Use verdadeiro ou falso.');
        }
        break;
      case 'Imagem':
        inteiro(c('largura'), e.largura, 1, 10_000);
        inteiro(c('altura'), e.altura, 1, 10_000);
        exigir(c('imagemId'), !!e.imagemId, 'Escolha a imagem.');
        decimal(c('opacidade'), e.opacidade, 0.05, 1);
        break;
      case 'Linha':
        inteiro(c('comprimento'), e.comprimento, LIMITES.minimoDaCaixa);
        inteiro(c('espessura'), e.espessura, ...LIMITES.espessuraDoTraco);
        break;
      case 'Logo':
        inteiro(c('largura'), e.largura, 1);
        inteiro(c('altura'), e.altura, 1);
        break;
      case 'CampoAluno':
        inteiro(c('largura'), e.largura, 1);
        inteiro(c('altura'), e.altura, 1);
        inteiro(c('tamanhoFonte'), e.tamanhoFonte, ...LIMITES.fonteDoCampo);
        break;
      case 'GradeDeQuestoes':
        inteiro(c('colunas'), e.colunas, ...LIMITES.colunas);
        inteiro(c('questoesPorColuna'), e.questoesPorColuna, ...LIMITES.questoesPorColuna);
        if (e.quantidade !== undefined) {
          inteiro(
            c('quantidade'),
            e.quantidade,
            (e.colunas - 1) * e.questoesPorColuna + 1,
            e.colunas * e.questoesPorColuna,
          );
        }
        inteiro(c('primeiraQuestao'), e.primeiraQuestao, ...LIMITES.primeiraQuestao);
        inteiro(c('alternativas'), e.alternativas, ...LIMITES.alternativas);
        inteiro(c('passoAlternativa'), e.passoAlternativa, 1);
        inteiro(c('passoQuestao'), e.passoQuestao, 1);
        inteiro(c('passoColuna'), e.passoColuna, 1);
        break;
      case 'QuadroDeFlags':
        inteiro(c('passoY'), e.passoY, 1);
        inteiro(c('larguraRotulo'), e.larguraRotulo, 1);
        exigir(
          c('itens'),
          e.itens.length >= LIMITES.itensDoQuadro[0] && e.itens.length <= LIMITES.itensDoQuadro[1],
          'Use de 1 a 8 itens.',
        );
        e.itens.forEach((item, j) => texto(`itens[${j}].rotulo`, item.rotulo, 0, LIMITES.rotulo));
        break;
      case 'CodigoDeficiencia':
        inteiro(c('passoX'), e.passoX, 1);
        inteiro(c('passoY'), e.passoY, 1);
        break;
      default:
        exigir(c('tipo'), false, 'Tipo desconhecido.');
    }
  });
  return erros;
}

export interface CadastroDoDesenho {
  qtdQuestoes: number;
  qtdAlternativas: number;
}

export function problemasDoDesenho(
  documento: DocumentoDesenho,
  cadastro: CadastroDoDesenho,
  perfil: PerfilDoDesenho,
  logos: LogosDisponiveis,
  imagens: readonly { imagemId: string; largura: number; altura: number }[] = [],
): ProblemaDesenho[] {
  const problemas: ProblemaDesenho[] = [];
  const apontar = (codigo: string, mensagem: string, elementoId: string | null = null) => {
    if (!problemas.some((p) => p.codigo === codigo && p.elementoId === elementoId)) {
      problemas.push({ codigo, mensagem, elementoId });
    }
  };
  const { elementos, bolha } = documento;
  const de = <T extends Elemento['tipo']>(tipo: T) =>
    elementos.filter((e): e is Extract<Elemento, { tipo: T }> => e.tipo === tipo);

  if (de('Qr').length !== 1) apontar('componente-obrigatorio', 'O desenho precisa de um QR Code.');
  for (const campo of ['Nome', 'Matricula', 'Turma', 'Unidade'] as const) {
    if (de('CampoAluno').filter((e) => e.campo === campo).length !== 1) {
      apontar('componente-obrigatorio', `O desenho precisa de um campo ${campo}.`);
    }
  }
  const grades = de('GradeDeQuestoes');
  if (!grades.length) apontar('componente-obrigatorio', 'Falta uma grade de questões.');
  if (de('CodigoDeficiencia').length > 1) {
    apontar('componente-obrigatorio', 'Use só um código de deficiência.');
  }

  const numeros = grades.flatMap((g) => questoesDaGrade(g).map((q) => q.numero)).sort((a, b) => a - b);
  if (grades.length) {
    if (numeros.some((n, i) => n !== i + 1)) {
      apontar('numeracao', 'As questões não formam uma sequência de 1 em diante, sem repetição.');
    }
    if (numeros.length !== cadastro.qtdQuestoes) {
      apontar(
        'quantidade-questoes',
        `O desenho tem ${numeros.length} questões; o cadastro, ${cadastro.qtdQuestoes}.`,
      );
    }
  }
  for (const g of grades.filter((g) => g.alternativas !== cadastro.qtdAlternativas)) {
    apontar('quantidade-alternativas', `O cadastro tem ${cadastro.qtdAlternativas} alternativas.`, g.id);
  }

  const itens = de('QuadroDeFlags')
    .flatMap((q) => q.itens.map((item, i) => ({ nome: item.nome, x: q.x, y: q.y + i * q.passoY })))
    .sort((a, b) => a.y - b.y || a.x - b.x);
  if (itens.length !== perfil.flags.length) {
    apontar(
      'quantidade-flags',
      `Os quadros têm ${itens.length} flags; o template pede ${perfil.flags.length}.`,
    );
  } else if (itens.some((item, i) => item.nome !== perfil.flags[i])) {
    apontar('nome-de-flag', `Os nomes, de cima para baixo, devem ser: ${perfil.flags.join(', ')}.`);
  }

  const letras = perfil.letrasCodigo.length;
  const codigo = de('CodigoDeficiencia')[0];
  if (letras > 0 && !codigo) apontar('quantidade-codigo', 'Falta o código de deficiência.');
  if (letras === 0 && codigo) {
    apontar('quantidade-codigo', 'O template não tem letras de código de deficiência.', codigo.id);
  }
  if (codigo && letras % perfil.porLinha !== 0) {
    apontar('linha-de-codigo-incompleta', 'A última linha do código fica incompleta.', codigo.id);
  }

  // Só a cor é conferida: o mock não mede os pixels da camada composta.
  const { fundo, marcaDagua } = documento.pagina;
  if (fundo?.tipo === 'cor' && luminancia(fundo.cor ?? '#ffffff') < 0.85) {
    apontar('fundo-escuro', 'O fundo é escuro demais para a leitura.');
  }
  const existentes = new Map(imagens.map((i) => [i.imagemId, i]));
  const ausente = 'A imagem não existe mais neste template.';
  for (const e of de('Imagem')) {
    if (!existentes.has(e.imagemId)) apontar('imagem-ausente', ausente, e.id);
  }
  const daPagina = [fundo?.tipo === 'imagem' ? fundo.imagemId : null, marcaDagua?.imagemId];
  if (daPagina.some((id) => id && !existentes.has(id))) apontar('imagem-ausente', ausente);
  const pixels = imagensReferenciadas(documento).reduce((soma, id) => {
    const i = existentes.get(id);
    return soma + (i ? i.largura * i.altura : 0);
  }, 0);
  if (pixels > LIMITE_DE_PIXELS) {
    apontar('imagens-excessivas', 'As imagens do cartão passam de 30 megapixels.');
  }

  for (const logo of de('Logo')) {
    if (!(logo.dono === 'Cliente' ? logos.cliente : logos.empresa)) {
      apontar('logo-indisponivel', 'Cadastre o logo em PNG ou JPEG ou remova o componente.', logo.id);
    }
  }
  for (const e of elementos) {
    const textos =
      e.tipo === 'Texto' || e.tipo === 'CaixaDeTexto'
        ? [e.texto]
        : e.tipo === 'QuadroDeFlags'
          ? e.itens.map((i) => i.rotulo)
          : [];
    if (textos.some((t) => CIRCULARES.test(t))) {
      apontar('caractere-circular', 'O texto tem um caractere em forma de círculo.', e.id);
    }
  }

  /* ---------- geometria ---------- */

  const r = bolha.raio;
  const bolhas = elementos.flatMap((e) => bolhasDoElemento(e, perfil));
  const pagina: Caixa = { x: 0, y: 0, largura: LARGURA_PAGINA, altura: ALTURA_PAGINA };
  const nome = (id: string) => nomeDoElemento(elementos.find((e) => e.id === id)!);

  for (const e of elementos) {
    const c = caixaDoElemento(e, bolha, perfil);
    if (
      c.x < pagina.x ||
      c.y < pagina.y ||
      c.x + c.largura > pagina.largura ||
      c.y + c.altura > pagina.altura
    ) {
      apontar('fora-da-pagina', `${nome(e.id)} sai da página.`, e.id);
    }
  }
  for (let i = 0; i < bolhas.length; i++) {
    const a = bolhas[i];
    for (let j = i + 1; j < bolhas.length; j++) {
      const b = bolhas[j];
      if (Math.abs(a.x - b.x) < 2.3 * r && Math.hypot(a.x - b.x, a.y - b.y) < 2.3 * r) {
        apontar('bolhas-proximas', `Bolhas próximas demais em ${nome(b.elementoId)}.`, b.elementoId);
      }
      if ((a.tipo === 'flag' || b.tipo === 'flag') && Math.abs(a.y - b.y) <= 0.6 * r) {
        const flag = a.tipo === 'flag' ? a : b;
        apontar('flag-nao-isolada', 'Há outra bolha na linha de uma flag.', flag.elementoId);
      }
    }
  }
  for (const e of elementos) {
    const cor = 'corBolha' in e ? e.corBolha : undefined;
    if (cor && luminancia(cor) > 0.35) {
      apontar('cor-bolha-clara', 'A cor das bolhas é clara demais: o leitor não enxerga o anel. Use uma cor mais escura.', e.id);
    }
  }
  const tintas = elementos.flatMap((e) => caixasDeTinta(e, bolha));
  const areas: (Caixa & { elementoId: string })[] = [
    ...tintas,
    ...de('CampoAluno').map((e) => ({ ...e, elementoId: e.id })),
  ];
  for (const area of areas) {
    // O fundo da numeração pode chegar mais perto: é chapado e termina em 1,2 raio.
    const folga = 'tipo' in area && area.tipo === 'fundo-numeracao' ? 1.2 * r - 0.001 : 1.6 * r;
    if (bolhas.some((b) => distanciaAteCaixa(b.x, b.y, area) < folga)) {
      apontar('folga-da-bolha', `${nome(area.elementoId)} está perto demais de uma bolha.`, area.elementoId);
    }
  }
  const qr = de('Qr')[0];
  if (qr) {
    for (const area of areas.filter((a) => a.elementoId !== qr.id)) {
      if (sobrepoem(area, qr)) {
        apontar('regiao-do-qr', `${nome(area.elementoId)} invade a região do QR.`, area.elementoId);
      }
    }
    for (const b of bolhas) {
      if (distanciaAteCaixa(b.x, b.y, qr) < r) {
        apontar('regiao-do-qr', `${nome(b.elementoId)} invade a região do QR.`, b.elementoId);
      }
    }
  }
  return problemas;
}
