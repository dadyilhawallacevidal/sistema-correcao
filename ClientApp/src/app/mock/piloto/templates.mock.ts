/* Esqueleto do módulo Templates: o executor completa (contrato 3.2, itens 18 a 35). */
import { TemplateDetalhe } from '@features/templates/models/templates.model';
import { naoEncontrado } from '../mock-erro';
import { ModuloMock, paginar, por } from './apoio-mock';
import { IDS_PILOTO, TENANT_PILOTO } from './base';

export type TemplateMock = TemplateDetalhe & { clienteId: string };

export interface EstadoTemplates {
  templates: TemplateMock[];
}

export const templatesMock: ModuloMock<EstadoTemplates> = {
  nome: 'templates',
  semear: () => ({
    templates: [
      {
        clienteId: TENANT_PILOTO,
        id: IDS_PILOTO.template44,
        tipo: 'Prova',
        codigoQr: 34,
        nome: 'Objetiva 44',
        qtdQuestoes: 44,
        qtdAlternativas: 4,
        versaoTxt: '1.2',
        situacao: 'Ativo',
        temMaster: true,
        emUso: true,
        layoutPublicado: { id: 'layout-34-1', versao: 1 },
        calibracaoVersao: 0,
        posicoes: [{ campo: 'Qr', x: 100, y: 100, largura: 540, altura: 540 }],
      },
    ],
  }),
  rotas: [
    {
      metodo: 'GET',
      padrao: /^\/templates$/,
      perfil: 'Operador',
      acao: (p) =>
        paginar(
          p.estado.templates
            .filter((t) => t.clienteId === p.ator.clienteId)
            .filter((t) =>
              (['tipo', 'situacao', 'qtdAlternativas', 'qtdQuestoes'] as const).every(
                (f) => !p.params.get(f) || p.params.get(f) === String(t[f]),
              ),
            )
            .map(
              ({
                clienteId: _c,
                posicoes: _p,
                emUso: _u,
                layoutPublicado,
                calibracaoVersao: _v,
                ...t
              }) => ({
                ...t,
                versaoLayoutPublicada: layoutPublicado?.versao ?? null,
              }),
            ),
          p.params,
          {
            texto: (t) => [t.nome, t.codigoQr],
            ordenacao: { codigoQr: por('codigoQr'), nome: por('nome') },
            padrao: 'codigoQr',
          },
        ),
    },
    {
      metodo: 'GET',
      padrao: /^\/templates\/([^/]+)$/,
      perfil: 'Operador',
      acao: (p) => {
        const achado = p.estado.templates.find(
          (t) => t.id === p.ids[0] && t.clienteId === p.ator.clienteId,
        );
        if (!achado) throw naoEncontrado();
        const { clienteId: _c, ...template } = achado;
        return template;
      },
    },
  ],
};
