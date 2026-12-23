/*
 * Desenho de layout (specs/001-editor-layout-master/contracts/api-desenho.md). Os templates e as
 * versões ficam no mock de templates; aqui fica o rascunho de cada template.
 *
 * Atalho para demonstrar falha do job: um motivo com a palavra "falhar".
 */
import {
  AvisoDeLayout,
  DesenhoResponse,
  DocumentoDesenho,
  Elemento,
  LogosDisponiveis,
  PerfilDoDesenho,
} from '@features/templates/models/desenho.model';
import { documentoVazio } from '@features/templates/desenho/estado/editor-desenho';
import { rotuloDaFlag } from '@features/templates/desenho/utils/elementos';
import {
  caixasDeTinta,
  linhasDoTexto,
  totalDeQuestoes,
} from '@features/templates/desenho/utils/geometria';
import { Posicao } from '@features/templates/models/templates.model';
import { MockErro, invalido } from '../mock-erro';
import {
  ArquivoResposta,
  ModuloMock,
  PedidoPiloto,
  RotaPiloto,
  agora,
  estadoInvalido,
  novoId,
} from './apoio-mock';
import { desenharDesenho } from './desenho-png.mock';
import { criarJob } from './jobs.mock';
import { perfilEfetivo } from './perfil.mock';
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

const problemasDe = (p: Pedido, t: TemplateMock, documento: DocumentoDesenho) =>
  problemasDoDesenho(documento, t, perfilDe(t), logosDe(p));

function resposta(p: Pedido, t: TemplateMock): DesenhoResponse {
  const salvo = p.estado.desenhos[t.id];
  const documento = salvo?.documento ?? documentoVazio();
  const origem = salvo?.importadoDeId
    ? comTemplates(p).estado.templates.find((x) => x.id === salvo.importadoDeId)
    : null;
  return {
    revisao: salvo?.revisao ?? 0,
    documento: structuredClone(documento),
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
  const documento = p.corpo?.documento as DocumentoDesenho;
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
  const documento = salvo?.documento ?? documentoVazio();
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
      return e.espessura > 0 || !!e.texto.trim();
    case 'Texto':
      return !!e.texto.trim();
    case 'Linha':
      return e.espessura > 0;
    default:
      return e.tipo === 'Logo';
  }
}

/** Parte dos avisos da conferência; a detecção de anéis é do motor. */
function avisosDe(documento: DocumentoDesenho): AvisoDeLayout[] {
  const avisos: AvisoDeLayout[] = [];
  if (!documento.elementos.some(geraTinta)) {
    avisos.push({
      codigo: 'alinhamento-fraco',
      mensagem: 'O cartão tem pouca estrutura para o alinhamento da leitura.',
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
      avisos.push({ codigo: 'perto-da-margem', mensagem: 'Há tinta a menos de 5 mm da borda.', elementoId: e.id });
    }
    if ((e.tipo === 'Texto' || e.tipo === 'CaixaDeTexto') && linhasDoTexto(e).cortado) {
      avisos.push({ codigo: 'texto-cortado', mensagem: 'O texto não coube na caixa.', elementoId: e.id });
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
    elementos.push({ id: 'codigo', tipo: 'CodigoDeficiencia', x: 1700, y: 700, passoX: 84, passoY: 85, rotulos: true });
  }
  return { ...documento, bolha: { raio: primeira.raio, espessura: 3 }, elementos };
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
  const desenho = p.estado.desenhos[origem.id];
  if (desenho) return gravar(p, t, desenho.documento, desenho.importado, origem.id);
  const publicado = layoutsDe(comTemplates(p), origem).find((l) => l.situacao === 'Publicada');
  if (!publicado) {
    throw estadoInvalido('A origem não tem desenho nem layout publicado.');
  }
  return gravar(p, t, converter(origem, publicado), true, origem.id);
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
  semear: () => ({ desenhos: {} }),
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
      layout.avisos = avisosDe(layout.desenho.documento);
    },
  },
  rotas: [
    rota('GET', /^\/templates\/([^/]+)\/desenho$/, (p) => resposta(p, template(p))),
    rota('PUT', /^\/templates\/([^/]+)\/desenho$/, (p) => salvar(p)),
    rota('GET', /^\/templates\/([^/]+)\/desenho\/previa$/, (p) => {
      const t = template(p);
      const documento = p.estado.desenhos[t.id]?.documento ?? documentoVazio();
      return new ArquivoResposta(desenharDesenho(documento, perfilDe(t)), 'image/png');
    }),
    rota('POST', /^\/templates\/([^/]+)\/desenho\/renderizar$/, (p) => renderizar(p), 202),
    rota('POST', /^\/templates\/([^/]+)\/desenho\/importar-de\/([^/]+)$/, (p) => importar(p)),
  ],
};
