/* Esqueleto do módulo Avaliações: o executor completa (contrato 3.3, itens 36 a 49). */
import { SimuladoDetalhe } from '@features/avaliacoes/models/avaliacoes.model';
import { naoEncontrado } from '../mock-erro';
import { ModuloMock, PedidoPiloto, paginar, por } from './apoio-mock';
import { IDS_PILOTO, TENANT_PILOTO, UNIDADE_PILOTO } from './base';

export type SimuladoMock = SimuladoDetalhe & {
  clienteId: string;
  unidadeIds: string[];
  ativo: boolean;
  qtdQuestoes: number | null;
  cartoesLidos: number;
};

export interface EstadoAvaliacoes {
  simulados: SimuladoMock[];
}

/** Com escopo de unidade, só simulados com turma dela. */
function visiveis(p: PedidoPiloto<EstadoAvaliacoes>): SimuladoMock[] {
  return p.estado.simulados.filter(
    (s) =>
      s.clienteId === p.ator.clienteId &&
      (!p.ator.unidadeId || s.unidadeIds.includes(p.ator.unidadeId)),
  );
}

export const avaliacoesMock: ModuloMock<EstadoAvaliacoes> = {
  nome: 'avaliacoes',
  semear: () => ({
    simulados: [
      {
        clienteId: TENANT_PILOTO,
        unidadeIds: [UNIDADE_PILOTO],
        ativo: true,
        id: IDS_PILOTO.simulado7,
        codigo: 7,
        nome: 'Diagnóstica 1º bim.',
        anoLetivo: 2027,
        periodoInicio: '2027-03-09',
        periodoFim: '2027-03-13',
        situacao: 'EmAplicacao',
        turmas: [
          { id: IDS_PILOTO.turmaB, nome: '5º ano B', unidadeNome: 'E.M. Monte Alegre', alunos: 2 },
        ],
        temProva: true,
        gabaritoCompleto: true,
        pendencias: { revisao: 0, alertas: 0, erros: 0 },
        qtdQuestoes: 44,
        cartoesLidos: 0,
      },
    ],
  }),
  rotas: [
    {
      metodo: 'GET',
      padrao: /^\/simulados$/,
      perfil: 'Leitor',
      acao: (p) =>
        paginar(
          visiveis(p)
            .filter((s) => String(s.ativo) === (p.params.get('ativo') ?? 'true'))
            .filter((s) =>
              (['anoLetivo', 'situacao'] as const).every(
                (f) => !p.params.get(f) || p.params.get(f) === String(s[f]),
              ),
            )
            .map(
              ({
                clienteId: _c,
                unidadeIds: _u,
                turmas,
                temProva: _t,
                gabaritoCompleto: _g,
                pendencias: _p,
                ativo: _a,
                ...s
              }) => ({
                ...s,
                quantidadeTurmas: turmas.length,
                participantes: turmas.reduce((soma, t) => soma + t.alunos, 0),
              }),
            ),
          p.params,
          {
            texto: (s) => [s.nome, s.codigo],
            ordenacao: {
              nome: por('nome'),
              periodoInicio: por('periodoInicio'),
              criadoEm: por('codigo'),
            },
            padrao: '-periodoInicio',
          },
        ),
    },
    {
      metodo: 'GET',
      padrao: /^\/simulados\/([^/]+)$/,
      perfil: 'Leitor',
      acao: (p) => {
        const achado = visiveis(p).find((s) => s.id === p.ids[0]);
        if (!achado) throw naoEncontrado();
        const {
          clienteId: _c,
          unidadeIds: _u,
          ativo: _a,
          qtdQuestoes: _q,
          cartoesLidos: _l,
          ...simulado
        } = achado;
        return simulado;
      },
    },
  ],
};
