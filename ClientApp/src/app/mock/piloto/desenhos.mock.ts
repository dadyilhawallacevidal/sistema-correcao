/*
 * Desenho de layout (specs/001-editor-layout-master/contracts/api-desenho.md e
 * specs/002-editor-estilo-fundo-importacao/contracts/api-desenho-v2.md). Os templates e as versões
 * ficam no mock de templates; aqui ficam o rascunho e as imagens de cada template.
 *
 * Atalhos no motivo da geração: "falhar" faz o job falhar; "conferir" faz a conferência reprovar
 * (só bloqueia com fundo, marca d'água ou `Imagem`).
 */
import {
  AvisoDeImportacao,
  AvisoDeLayout,
  DesenhoResponse,
  DocumentoDesenho,
  Elemento,
  ImagemDoDesenho,
  Recuperados,
  LogosDisponiveis,
  PerfilDoDesenho,
} from '@features/templates/models/desenho.model';
import { documentoVazio } from '@features/templates/desenho/estado/editor-desenho';
import { documentoDeDesenhoNovo } from '@features/templates/desenho/estado/desenho-novo';
import {
  ESTILO_PADRAO,
  exigeConferenciaBloqueante,
  imagensReferenciadas,
  rotuloDaFlag,
} from '@features/templates/desenho/utils/elementos';
import {
  caixasDeTinta,
  linhasDoTexto,
  textoClaro,
  totalDeQuestoes,
} from '@features/templates/desenho/utils/geometria';
import { Posicao } from '@features/templates/models/templates.model';
import { MockErro, invalido, naoEncontrado } from '../mock-erro';
import {
  ArquivoResposta,
  CorpoMultipart,
  ModuloMock,
  PedidoPiloto,
  RotaPiloto,
  agora,
  estadoInvalido,
  novoId,
} from './apoio-mock';
import { desenharDesenho } from './desenho-png.mock';
import {
  ImagemMock,
  LIMITE_DE_IMAGENS,
  conteudoDaImagem,
  receberImagem,
  recorteRecuperado,
} from './imagens.mock';
import { criarJob } from './jobs.mock';
import { perfilDaVersao, perfilEfetivo } from './perfil.mock';
import { errosDeEsquema, problemasDoDesenho } from './problemas-desenho.mock';
import {
  EstadoTemplates,
  LayoutMock,
  TemplateMock,
  doTenant,
  escrever,
  gradeDoLayout,
  layoutNovo,
  layoutsDe,
  linhasPorColuna,
  templatesMock,
} from './templates.mock';

interface DesenhoMock {
  documento: DocumentoDesenho;
  revisao: number;
  importado: boolean;
  importadoDeId: string | null;
  atualizadoEm: string;
}

export interface EstadoDesenhos {
  desenhos: Record<string, DesenhoMock>;
  /** Por template; ausente em estado salvo antes das imagens. */
  imagens?: Record<string, ImagemMock[]>;
}

type Pedido = PedidoPiloto<EstadoDesenhos>;

/** Os templates, com o mesmo ator e a mesma requisição. */
const comTemplates = (p: PedidoPiloto<unknown>): PedidoPiloto<EstadoTemplates> => ({
  ...p,
  estado: p.estadoDe(templatesMock),
});

const template = (p: Pedido, id = p.ids[0]): TemplateMock => doTenant(comTemplates(p), id);

const perfilDe = (t: TemplateMock): PerfilDoDesenho =>
  perfilEfetivo(t.versaoTxt, t.qtdFlags, t.qtdCodigoDeficiencia);

/** PNG ou JPEG; SVG e ausente contam como indisponíveis. */
const serve = (url: string | null) => /^data:image\/(png|jpeg)/.test(url ?? '');

function logosDe(p: Pedido): LogosDisponiveis {
  const { cliente, empresa } = p.logos();
  return { cliente: serve(cliente), empresa: serve(empresa) };
}

const imagensDe = (p: Pedido, t: TemplateMock): ImagemMock[] =>
  ((p.estado.imagens ??= {})[t.id] ??= []);

const problemasDe = (p: Pedido, t: TemplateMock, documento: DocumentoDesenho) =>
  problemasDoDesenho(documento, t, perfilDe(t), logosDe(p), imagensDe(p, t));

/** Leitura da versão 1 ou 2: os campos ausentes recebem o padrão; a saída é sempre a 2. */
function promover(original: DocumentoDesenho): DocumentoDesenho {
  const documento = structuredClone(original);
  if ((documento.versaoEsquema as number) === 1) documento.versaoEsquema = 2;
  documento.elementos = (documento.elementos ?? []).map((e) => {
    if (e.tipo === 'Texto' || e.tipo === 'CaixaDeTexto') {
      const texto = { ...ESTILO_PADRAO, ...e };
      return { ...texto, cor: String(texto.cor).toLowerCase() };
    }
    return e.tipo === 'Imagem'
      ? { ...e, opacidade: e.opacidade ?? 1, manterProporcao: e.manterProporcao ?? true }
      : e;
  });
  const { fundo, marcaDagua } = documento.pagina ?? {};
  if (fundo?.tipo === 'cor')
    documento.pagina.fundo = { tipo: 'cor', cor: fundo.cor?.toLowerCase() };
  else if (fundo?.tipo === 'imagem') {
    const { imagemId, opacidade = 0.3 } = fundo;
    documento.pagina.fundo = { tipo: 'imagem', imagemId, opacidade };
  } else if (fundo && fundo.tipo === 'nenhum') delete documento.pagina.fundo;
  if (marcaDagua) {
    documento.pagina.marcaDagua = {
      ...marcaDagua,
      opacidade: marcaDagua.opacidade ?? 0.15,
      escala: marcaDagua.escala ?? 50,
      rotacao: marcaDagua.rotacao ?? 0,
    };
  }
  return documento;
}

function resposta(p: Pedido, t: TemplateMock): DesenhoResponse {
  const salvo = p.estado.desenhos[t.id];
  const documento = promover(salvo?.documento ?? documentoVazio());
  const origem = salvo?.importadoDeId
    ? comTemplates(p).estado.templates.find((x) => x.id === salvo.importadoDeId)
    : null;
  return {
    revisao: salvo?.revisao ?? 0,
    documento,
    importado: salvo?.importado ?? false,
    importadoDe: origem ? { id: origem.id, codigoQr: origem.codigoQr, nome: origem.nome } : null,
    atualizadoEm: salvo?.atualizadoEm ?? null,
    perfil: perfilDe(t),
    logos: logosDe(p),
    problemas: salvo ? problemasDe(p, t, documento) : [],
  };
}

function exigirDesenho(t: TemplateMock): void {
  if (t.origemMaster !== 'Desenho') {
    throw estadoInvalido('Este template recebe o master por arquivo.');
  }
  if (t.tipo !== 'Prova') throw estadoInvalido('Só templates de prova são desenhados.');
}

function exigirRevisao(p: Pedido, t: TemplateMock): void {
  if (Number(p.corpo?.revisao) !== (p.estado.desenhos[t.id]?.revisao ?? 0)) {
    throw new MockErro(409, 'conflito', 'O desenho foi alterado por outra pessoa.');
  }
}

function gravar(
  p: Pedido,
  t: TemplateMock,
  documento: DocumentoDesenho,
  importado: boolean,
  importadoDeId: string | null,
): DesenhoResponse {
  p.estado.desenhos[t.id] = {
    documento: structuredClone(documento),
    revisao: (p.estado.desenhos[t.id]?.revisao ?? 0) + 1,
    importado,
    importadoDeId,
    atualizadoEm: agora(),
  };
  t.temDesenho = true;
  return resposta(p, t);
}

function salvar(p: Pedido): DesenhoResponse {
  const t = template(p);
  escrever(p);
  exigirDesenho(t);
  const recebido = p.corpo?.documento as DocumentoDesenho;
  const documento = Array.isArray(recebido?.elementos) ? promover(recebido) : recebido;
  // A versão promovida passa; o que vier fora de 1 e 2 continua como chegou e é recusado.
  const erros = errosDeEsquema(documento);
  if (Object.keys(erros).length) throw invalido(erros);
  exigirRevisao(p, t);
  const atual = p.estado.desenhos[t.id];
  return gravar(p, t, documento, atual?.importado ?? false, atual?.importadoDeId ?? null);
}

/* ---------- renderizar ---------- */

function renderizar(p: Pedido) {
  const t = template(p);
  escrever(p);
  exigirDesenho(t);
  const motivo = String(p.corpo?.motivo ?? '').trim();
  if (motivo.length < 3 || motivo.length > 300) {
    throw invalido({ motivo: ['Informe de 3 a 300 caracteres.'] });
  }
  if (t.emUso) throw estadoInvalido('Template em uso não gera versão nova do desenho.');
  exigirRevisao(p, t);
  const templates = comTemplates(p);
  const existentes = layoutsDe(templates, t);
  if (existentes.some((l) => l.situacao === 'Extraindo')) {
    throw estadoInvalido('Já há uma geração em andamento.');
  }
  const salvo = p.estado.desenhos[t.id];
  const documento = promover(salvo?.documento ?? documentoVazio());
  const problemas = problemasDe(p, t, documento);
  if (problemas.length) {
    const errors: Record<string, string[]> = {};
    for (const problema of problemas) {
      const chave = problema.elementoId ? `elementos.${problema.elementoId}` : 'documento';
      (errors[chave] ??= []).push(problema.mensagem);
    }
    throw new MockErro(409, 'estado-invalido', 'O desenho tem problemas.', errors);
  }

  const versao = (existentes[0]?.versao ?? 0) + 1;
  const job = criarJob(p, {
    tipo: 'RenderizarDesenho',
    referencia: { tipo: 'Template', id: t.id },
    total: 3,
    falharCom: /falhar/i.test(motivo) ? 'Não foi possível gravar o master.' : undefined,
  });
  const perfil = perfilDe(t);
  const qr = documento.elementos.find((e) => e.tipo === 'Qr')!;
  const posicoes = posicoesDoDocumento(documento);
  const layout: LayoutMock = layoutNovo(t, {
    id: novoId(),
    versao,
    situacao: 'Extraindo',
    origem: 'Desenho',
    motivo,
    jobId: job.id,
    criadoEm: agora(),
    qr: { x: qr.x, y: qr.y, largura: qr.largura, altura: qr.altura },
    qtdFlags: perfil.flags.length,
    qtdCodigoDeficiencia: perfil.letrasCodigo.length,
    circulosIgnorados: 0,
    importado: salvo!.importado,
    posicoes,
    desenho: { documento: structuredClone(documento), perfil },
  });
  templates.estado.layouts.push(layout);
  return { jobId: job.id, layoutId: layout.id, versao };
}

function posicoesDoDocumento(documento: DocumentoDesenho): Posicao[] {
  return documento.elementos.flatMap((e): Posicao[] => {
    if (e.tipo !== 'Qr' && e.tipo !== 'CampoAluno') return [];
    const { x, y, largura, altura } = e;
    return e.tipo === 'Qr'
      ? [{ campo: 'Qr', x, y, largura, altura }]
      : [{ campo: e.campo, x, y, largura, altura, tamanhoFonte: e.tamanhoFonte }];
  });
}

/** Estrutura para o alinhamento: um componente que não imprime nada não conta. */
function geraTinta(e: Elemento): boolean {
  switch (e.tipo) {
    case 'Retangulo':
      return e.espessura > 0 || e.preenchimento === 'cinza';
    case 'CaixaDeTexto':
      return e.espessura > 0 || (!!e.texto.trim() && !textoClaro(e.cor));
    case 'Texto':
      return !!e.texto.trim() && !textoClaro(e.cor);
    case 'Linha':
      return e.espessura > 0;
    case 'Logo':
    case 'Imagem':
      return true;
    case 'Qr':
    case 'CampoAluno':
    case 'GradeDeQuestoes':
    case 'QuadroDeFlags':
    case 'CodigoDeficiencia':
      return false;
  }
}

/** Parte dos avisos da conferência; a detecção de anéis é do motor. */
function avisosDe(documento: DocumentoDesenho, motivo: string): AvisoDeLayout[] {
  const avisos: AvisoDeLayout[] = [];
  if (/conferir/i.test(motivo)) {
    avisos.push({
      codigo: 'bolha-nao-detectada',
      mensagem: 'A conferência não encontrou uma das bolhas no master.',
      bloqueante: exigeConferenciaBloqueante(documento),
    });
  }
  if (!documento.elementos.some(geraTinta)) {
    avisos.push({
      codigo: 'alinhamento-fraco',
      mensagem: 'O cartão tem pouca estrutura para o alinhamento da leitura.',
      bloqueante: true,
    });
  }
  for (const e of documento.elementos) {
    const perto = caixasDeTinta(e, documento.bolha).some(
      (c) =>
        c.x < 60 ||
        c.y < 60 ||
        c.x + c.largura > documento.pagina.largura - 60 ||
        c.y + c.altura > documento.pagina.altura - 60,
    );
    if (perto) {
      avisos.push({
        codigo: 'perto-da-margem',
        mensagem: 'Há tinta a menos de 5 mm da borda.',
        elementoId: e.id,
      });
    }
    if ((e.tipo === 'Texto' || e.tipo === 'CaixaDeTexto') && linhasDoTexto(e).cortado) {
      avisos.push({
        codigo: 'texto-cortado',
        mensagem: 'O texto não coube na caixa.',
        elementoId: e.id,
      });
    }
  }
  return avisos;
}

/* ---------- partir de um template ---------- */

/** Conversão simplificada da geometria fictícia do layout publicado. */
function converter(origem: TemplateMock, layout: LayoutMock): DocumentoDesenho {
  const documento = documentoVazio();
  const grade = gradeDoLayout(layout.qtdQuestoes, layout.qtdAlternativas);
  const [primeira, segunda] = grade.bolhas;
  const linhas = linhasPorColuna(layout.qtdQuestoes);
  const colunas = Math.ceil(layout.qtdQuestoes / linhas);
  const perfil = perfilEfetivo(origem.versaoTxt, layout.qtdFlags, layout.qtdCodigoDeficiencia);
  const elementos: Elemento[] = [
    { id: 'qr', tipo: 'Qr', ...layout.qr },
    ...origem.posicoes
      .filter((x) => x.campo !== 'Qr')
      .map((x): Elemento => ({
        id: x.campo.toLowerCase(),
        tipo: 'CampoAluno',
        campo: x.campo as Exclude<Posicao['campo'], 'Qr'>,
        x: x.x,
        y: x.y,
        largura: x.largura,
        altura: x.altura,
        tamanhoFonte: x.tamanhoFonte ?? 11,
      })),
    {
      id: 'grade',
      tipo: 'GradeDeQuestoes',
      x: primeira.x,
      y: primeira.y,
      colunas,
      questoesPorColuna: linhas,
      primeiraQuestao: 1,
      alternativas: layout.qtdAlternativas,
      passoAlternativa: segunda.x - primeira.x,
      passoQuestao: Math.min(100, Math.floor(2200 / linhas)),
      passoColuna: 1150,
      numeracao: true,
      letraNaBolha: false,
      cabecalhoDeLetras: false,
    },
  ];
  const g = elementos.at(-1)!;
  if (g.tipo === 'GradeDeQuestoes' && totalDeQuestoes(g) !== layout.qtdQuestoes) {
    g.quantidade = layout.qtdQuestoes;
  }
  if (perfil.flags.length) {
    elementos.push({
      id: 'flags',
      tipo: 'QuadroDeFlags',
      x: 900,
      y: 600,
      passoY: 85,
      larguraRotulo: 500,
      itens: perfil.flags.map((nome) => ({ nome, rotulo: rotuloDaFlag(nome) })),
    });
  }
  if (perfil.letrasCodigo) {
    elementos.push({
      id: 'codigo',
      tipo: 'CodigoDeficiencia',
      x: 1700,
      y: 700,
      passoX: 84,
      passoY: 85,
      rotulos: true,
    });
  }
  return { ...documento, bolha: { raio: primeira.raio, espessura: 3 }, elementos };
}

/** Moldura e linha de alinhamento: só quando nada estrutural foi recuperado. */
function comEstrutura(documento: DocumentoDesenho): DocumentoDesenho {
  const estrutura = documentoDeDesenhoNovo().elementos.filter(
    (e) => e.tipo === 'Retangulo' || e.tipo === 'Linha',
  );
  return { ...documento, elementos: [...estrutura, ...documento.elementos] };
}

interface Convertido {
  documento: DocumentoDesenho;
  recortes: ImagemMock[];
  recuperados: Recuperados | null;
  avisos: AvisoDeImportacao[];
}

/** O conteúdo recuperado é fictício, em áreas do cartão sem bolhas. */
function recuperar(documento: DocumentoDesenho): Convertido {
  const recorte = recorteRecuperado(400, 120);
  const texto = (
    id: string,
    x: number,
    y: number,
    largura: number,
    conteudo: string,
  ): Elemento => ({
    id,
    tipo: 'Texto',
    x,
    y,
    largura,
    altura: 110,
    texto: conteudo,
    tamanhoFonte: 12,
    ...ESTILO_PADRAO,
    alinhamento: 'esquerda',
  });
  const elementos: Elemento[] = [
    texto('texto-recuperado', 700, 40, 1100, 'Avaliação diagnóstica'),
    texto('texto-recuperado-2', 150, 3340, 1900, 'Preencha a bolha por completo.'),
    {
      id: 'linha-recuperada',
      tipo: 'Linha',
      x: 100,
      y: 960,
      comprimento: 2280,
      orientacao: 'horizontal',
      espessura: 4,
    },
    {
      id: 'retangulo-recuperado',
      tipo: 'Retangulo',
      x: 100,
      y: 3320,
      largura: 2280,
      altura: 150,
      espessura: 3,
      preenchimento: 'nenhum',
    },
    {
      id: 'imagem-recuperada',
      tipo: 'Imagem',
      x: 1900,
      y: 40,
      largura: 400,
      altura: 120,
      imagemId: recorte.imagemId,
      opacidade: 1,
      manterProporcao: true,
    },
  ];
  return {
    documento: { ...documento, elementos: [...documento.elementos, ...elementos] },
    recortes: [recorte],
    recuperados: { textos: 2, imagens: 1, linhas: 1, retangulos: 1, ignorados: 1 },
    avisos: [],
  };
}

/** O cartão impresso fictício: bolhas azuis com a letra e a numeração sobre cinza. */
function comAparenciaDoImpresso(documento: DocumentoDesenho): DocumentoDesenho {
  const corBolha = '#1f4e9c';
  const elementos = documento.elementos.map((e): Elemento => {
    if (e.tipo === 'GradeDeQuestoes') {
      return { ...e, letraNaBolha: true, fundoNumeracao: 'cinza', corBolha };
    }
    return e.tipo === 'QuadroDeFlags' || e.tipo === 'CodigoDeficiencia' ? { ...e, corBolha } : e;
  });
  return { ...documento, elementos };
}

/** Geometria do layout publicado e, se pedido e houver master, o conteúdo. */
function converterComConteudo(
  origem: TemplateMock,
  layout: LayoutMock,
  recuperarConteudo: boolean,
): Convertido {
  const geometria = converter(origem, layout);
  // Versão sem hash (carga inicial): o servidor confere o master pelas bolhas; aqui ele sempre confere.
  if (recuperarConteudo && origem.temMaster && layout.semHashDoMaster) {
    const recuperado = recuperar(comAparenciaDoImpresso(geometria));
    return {
      ...recuperado,
      avisos: [
        {
          codigo: 'master-conferido',
          mensagem: 'O master atual foi conferido pelas bolhas do layout.',
        },
        ...recuperado.avisos,
      ],
    };
  }
  // Master trocado depois da versão: o conteúdo dele não é o deste layout.
  const trocado = recuperarConteudo && !!layout.masterTrocado;
  if (recuperarConteudo && origem.temMaster && !trocado) {
    return recuperar(comAparenciaDoImpresso(geometria));
  }
  return {
    documento: comEstrutura(geometria),
    recortes: [],
    recuperados: null,
    avisos: trocado
      ? [
          {
            codigo: 'master-diferente',
            mensagem:
              'O master atual não corresponde a esta versão. Extraia e publique uma versão a partir do master atual para recuperar o conteúdo.',
          },
        ]
      : recuperarConteudo
        ? [
            {
              codigo: 'master-indisponivel',
              mensagem: 'A origem não tem master: veio só a geometria.',
            },
          ]
        : [],
  };
}

/** Tira do documento tudo que usa as imagens. */
function semImagens(documento: DocumentoDesenho, ids: ReadonlySet<string>): DocumentoDesenho {
  const { fundo, marcaDagua, ...pagina } = documento.pagina;
  return {
    ...documento,
    pagina: {
      ...pagina,
      ...(fundo && !(fundo.tipo === 'imagem' && ids.has(fundo.imagemId!)) ? { fundo } : {}),
      ...(marcaDagua && !ids.has(marcaDagua.imagemId) ? { marcaDagua } : {}),
    },
    elementos: documento.elementos.filter((e) => e.tipo !== 'Imagem' || !ids.has(e.imagemId)),
  };
}

/**
 * Guarda as imagens que chegam com o documento novo: recortes do desenho substituído saem e, sem
 * vaga para todas, ficam as maiores.
 */
function substituirImagens(
  p: Pedido,
  t: TemplateMock,
  documento: DocumentoDesenho,
  chegam: ImagemMock[],
  avisos: AvisoDeImportacao[],
): DocumentoDesenho {
  const anterior = p.estado.desenhos[t.id]?.documento;
  const antes = new Set(anterior ? imagensReferenciadas(anterior) : []);
  const depois = new Set(imagensReferenciadas(documento));
  const ficam = imagensDe(p, t).filter(
    (i) => !(i.recuperada && antes.has(i.imagemId) && !depois.has(i.imagemId)),
  );
  const novas = chegam
    .filter((i) => !ficam.some((f) => f.imagemId === i.imagemId))
    .sort((a, b) => b.largura * b.altura - a.largura * a.altura);
  const sobram = novas.splice(Math.max(0, LIMITE_DE_IMAGENS - ficam.length));
  p.estado.imagens![t.id] = [...ficam, ...novas];
  if (!sobram.length) return documento;
  avisos.push({ codigo: 'limite-imagens', mensagem: 'Não couberam todas as imagens.' });
  return semImagens(documento, new Set(sobram.map((i) => i.imagemId)));
}

/** Cópia do desenho de outro template, com as imagens dele. */
function copiarDesenho(
  p: Pedido,
  t: TemplateMock,
  origem: TemplateMock,
): Convertido & {
  importado: boolean;
} {
  const desenho = p.estado.desenhos[origem.id];
  let documento = promover(desenho.documento);
  const avisos: AvisoDeImportacao[] = [];
  const disponiveis = imagensDe(p, origem);
  const chegam: ImagemMock[] = [];
  const faltam = new Set<string>();
  for (const id of imagensReferenciadas(documento)) {
    const imagem = disponiveis.find((i) => i.imagemId === id);
    if (!imagem) faltam.add(id);
    else chegam.push(imagem);
  }
  if (faltam.size) {
    documento = semImagens(documento, faltam);
    avisos.push({ codigo: 'imagem-ausente', mensagem: 'Uma imagem da origem não existe mais.' });
  }
  return { documento, recortes: chegam, recuperados: null, avisos, importado: desenho.importado };
}

function importar(p: Pedido): DesenhoResponse {
  const t = template(p);
  escrever(p);
  exigirDesenho(t);
  const origem = template(p, p.ids[1]);
  if (origem.tipo !== 'Prova') {
    throw estadoInvalido('A origem precisa ser um template de prova.');
  }
  exigirRevisao(p, t);
  const recuperarConteudo = p.corpo?.recuperarConteudo ?? true;
  let convertido: Convertido;
  let importado = true;
  if (p.estado.desenhos[origem.id]) {
    ({ importado, ...convertido } = copiarDesenho(p, t, origem));
  } else {
    const publicado = layoutsDe(comTemplates(p), origem).find((l) => l.situacao === 'Publicada');
    if (!publicado) {
      throw estadoInvalido('A origem não tem desenho nem layout publicado.');
    }
    convertido = converterComConteudo(origem, publicado, recuperarConteudo);
  }
  const { recortes, avisos, recuperados } = convertido;
  const documento = substituirImagens(p, t, convertido.documento, recortes, avisos);
  return { ...gravar(p, t, documento, importado, origem.id), recuperados, avisos };
}

/* ---------- editar no sistema ---------- */

function importarDeArquivo(p: Pedido): DesenhoResponse {
  const t = template(p);
  escrever(p);
  if (t.origemMaster !== 'Arquivo') {
    throw estadoInvalido('O cartão deste template já é desenhado no sistema.');
  }
  if (t.tipo !== 'Prova' || (t.versaoTxt && !perfilDaVersao(t.versaoTxt))) {
    throw estadoInvalido('Só templates de prova com .txt de 1.0 a 1.4 são desenhados.');
  }
  if (t.emUso) throw estadoInvalido('Template em uso não muda a origem do master.');
  if (!t.temMaster) throw estadoInvalido('O template não tem master.');
  exigirRevisao(p, t);

  const versoes = layoutsDe(comTemplates(p), t);
  const serve = (l: LayoutMock) => l.situacao !== 'Extraindo' && l.situacao !== 'Falhou';
  const pedida = p.corpo?.versaoLayout;
  let layout: LayoutMock | undefined;
  if (pedida != null) {
    layout = versoes.find((l) => l.versao === Number(pedida));
    if (!layout) throw naoEncontrado();
  } else {
    layout =
      versoes.find((l) => l.situacao === 'Publicada') ??
      versoes.find((l) => serve(l) && !l.masterTrocado) ??
      versoes.find(serve);
  }
  if (!layout || !serve(layout)) throw estadoInvalido('Nenhuma versão com layout para converter.');

  const porLinha = perfilDe(t).porLinha;
  if (layout.qtdCodigoDeficiencia % porLinha !== 0) {
    throw new MockErro(
      400,
      'codigo-deficiencia-invalido',
      'O código do cartão não cabe no cadastro.',
    );
  }
  const convertido: Convertido = layout.desenho
    ? {
        documento: promover(layout.desenho.documento),
        recortes: [],
        recuperados: null,
        avisos:
          JSON.stringify(layout.desenho.perfil) === JSON.stringify(perfilDe(t))
            ? []
            : [
                {
                  codigo: 'perfil-alterado',
                  mensagem: 'O perfil do template mudou desde a versão.',
                },
              ],
      }
    : converterComConteudo(t, layout, p.corpo?.recuperarConteudo ?? true);

  // Nunca publicado e sem quantidade gravada: valem as da geometria.
  if (!t.layoutPublicado) {
    t.qtdFlags ??= layout.qtdFlags;
    t.qtdCodigoDeficiencia ??= layout.qtdCodigoDeficiencia;
  }
  t.origemMaster = 'Desenho';
  const { recortes, avisos, recuperados } = convertido;
  const documento = substituirImagens(p, t, convertido.documento, recortes, avisos);
  return { ...gravar(p, t, documento, !layout.desenho, null), recuperados, avisos };
}

/* ---------- imagens ---------- */

const respostaDaImagem = (p: Pedido, t: TemplateMock, i: ImagemMock): ImagemDoDesenho => {
  const salvo = p.estado.desenhos[t.id]?.documento;
  const referenciada = !!salvo && imagensReferenciadas(salvo).includes(i.imagemId);
  const { imagemId, largura, altura, bytes } = i;
  return { imagemId, largura, altura, bytes, referenciada };
};

function exigirImagem(p: Pedido, t: TemplateMock): ImagemMock {
  const imagem = imagensDe(p, t).find((i) => i.imagemId === p.ids[1]);
  if (!imagem) throw naoEncontrado();
  return imagem;
}

function enviarImagem(p: Pedido): ImagemDoDesenho {
  const t = template(p);
  escrever(p);
  exigirDesenho(t);
  const imagens = imagensDe(p, t);
  const nova = receberImagem((p.corpo as CorpoMultipart).arquivo, imagens.length);
  imagens.push(nova);
  return respostaDaImagem(p, t, nova);
}

function apagarImagem(p: Pedido): void {
  const t = template(p);
  escrever(p);
  exigirDesenho(t);
  const imagem = exigirImagem(p, t);
  if (respostaDaImagem(p, t, imagem).referenciada) {
    throw estadoInvalido('A imagem é usada pelo desenho salvo.');
  }
  p.estado.imagens![t.id] = imagensDe(p, t).filter((i) => i !== imagem);
}

const rota = (
  metodo: RotaPiloto<EstadoDesenhos>['metodo'],
  padrao: RegExp,
  acao: RotaPiloto<EstadoDesenhos>['acao'],
  status?: number,
): RotaPiloto<EstadoDesenhos> => ({
  metodo,
  padrao,
  acao,
  status,
  perfil: metodo === 'GET' ? 'Operador' : 'AdminCliente',
});

export const desenhosMock: ModuloMock<EstadoDesenhos> = {
  nome: 'desenhos',
  semear: () => ({ desenhos: {}, imagens: {} }),
  aoTerminarJob: {
    RenderizarDesenho: (job, p) => {
      const layout = p.estadoDe(templatesMock).layouts.find((l) => l.jobId === job.id);
      if (!layout?.desenho) return;
      if (job.estado === 'Falhou') {
        layout.situacao = 'Falhou';
        layout.consistente = false;
        layout.divergencias = [job.erro ?? 'Falha na geração.'];
        return;
      }
      layout.situacao = 'Rascunho';
      layout.consistente = true;
      layout.divergencias = [];
      layout.avisos = avisosDe(layout.desenho.documento, layout.motivo);
    },
  },
  rotas: [
    rota('GET', /^\/templates\/([^/]+)\/desenho$/, (p) => resposta(p, template(p))),
    rota('PUT', /^\/templates\/([^/]+)\/desenho$/, (p) => salvar(p)),
    rota('GET', /^\/templates\/([^/]+)\/desenho\/previa$/, (p) => {
      const t = template(p);
      const documento = promover(p.estado.desenhos[t.id]?.documento ?? documentoVazio());
      const imagens = new Set(imagensDe(p, t).map((i) => i.imagemId));
      return new ArquivoResposta(desenharDesenho(documento, perfilDe(t), { imagens }), 'image/png');
    }),
    rota('POST', /^\/templates\/([^/]+)\/desenho\/renderizar$/, (p) => renderizar(p), 202),
    rota('POST', /^\/templates\/([^/]+)\/desenho\/importar-de\/([^/]+)$/, (p) => importar(p)),
    rota('POST', /^\/templates\/([^/]+)\/desenho\/importar-de-arquivo$/, (p) =>
      importarDeArquivo(p),
    ),
    rota('GET', /^\/templates\/([^/]+)\/desenho\/imagens$/, (p) => {
      const t = template(p);
      return imagensDe(p, t).map((i) => respostaDaImagem(p, t, i));
    }),
    rota('POST', /^\/templates\/([^/]+)\/desenho\/imagens$/, (p) => enviarImagem(p), 201),
    rota('GET', /^\/templates\/([^/]+)\/desenho\/imagens\/([^/]+)$/, (p) => {
      const { conteudo, tipo } = conteudoDaImagem(exigirImagem(p, template(p)));
      return new ArquivoResposta(conteudo, tipo);
    }),
    rota('DELETE', /^\/templates\/([^/]+)\/desenho\/imagens\/([^/]+)$/, (p) => apagarImagem(p)),
  ],
};
