/* Esqueleto do módulo Cadastros: o executor completa (contrato 3.1, itens 1 a 17). */
import { Aluno, Turma } from '@features/cadastros/models/cadastros.model';
import { naoEncontrado } from '../mock-erro';
import { ModuloMock, PedidoPiloto, paginar, por } from './apoio-mock';
import { DATA_PILOTO, IDS_PILOTO, TENANT_PILOTO, UNIDADE_PILOTO } from './base';

export type TurmaMock = Turma & { clienteId: string };
export type AlunoMock = Aluno & { clienteId: string };

export interface EstadoCadastros {
  turmas: TurmaMock[];
  alunos: AlunoMock[];
}

/** Turmas do cliente, respeitando o escopo de unidade. */
export function turmasVisiveis<E>(p: PedidoPiloto<E>): TurmaMock[] {
  return p
    .estadoDe(cadastrosMock)
    .turmas.filter(
      (t) =>
        t.clienteId === p.ator.clienteId && (!p.ator.unidadeId || t.unidadeId === p.ator.unidadeId),
    );
}

export function alunosVisiveis<E>(p: PedidoPiloto<E>): AlunoMock[] {
  const turmas = new Set(turmasVisiveis(p).map((t) => t.id));
  return p.estadoDe(cadastrosMock).alunos.filter((a) => turmas.has(a.turmaId));
}

const igualSeInformado = (params: URLSearchParams, nome: string, valor: unknown) =>
  !params.get(nome) || params.get(nome) === String(valor);

function achar<T extends { id: string }>(itens: T[], id: string): T {
  const item = itens.find((i) => i.id === id);
  if (!item) throw naoEncontrado();
  return item;
}

export const cadastrosMock: ModuloMock<EstadoCadastros> = {
  nome: 'cadastros',
  semear: () => {
    const base = {
      clienteId: TENANT_PILOTO,
      ativo: true,
      criadoEm: DATA_PILOTO,
      atualizadoEm: DATA_PILOTO,
    };
    const turma = (id: string, codigo: number, nome: string, turno: Turma['turno']): TurmaMock => ({
      ...base,
      id,
      codigo,
      unidadeId: UNIDADE_PILOTO,
      unidadeNome: 'E.M. Monte Alegre',
      anoLetivo: 2027,
      serie: '5º ano',
      nome,
      turno,
      quantidadeAlunos: nome === 'B' ? 2 : 1,
    });
    const aluno = (
      id: string,
      matricula: string,
      nome: string,
      turmaId: string,
      turmaNome: string,
    ): AlunoMock => ({
      ...base,
      id,
      matricula,
      nome,
      dataNascimento: null,
      turmaId,
      turmaNome,
      unidadeNome: 'E.M. Monte Alegre',
      situacao: 'Ativo',
    });
    return {
      turmas: [
        turma(IDS_PILOTO.turmaB, 12, 'B', 'Matutino'),
        turma(IDS_PILOTO.turmaA, 11, 'A', 'Vespertino'),
      ],
      alunos: [
        aluno(
          IDS_PILOTO.alunoAna,
          '2019004471',
          'Ana Beatriz Exemplo',
          IDS_PILOTO.turmaB,
          '5º ano B',
        ),
        aluno(IDS_PILOTO.alunoBruno, '2019004502', 'Bruno Exemplo', IDS_PILOTO.turmaB, '5º ano B'),
        aluno(IDS_PILOTO.alunoCarla, '2019004533', 'Carla Exemplo', IDS_PILOTO.turmaA, '5º ano A'),
      ],
    };
  },
  rotas: [
    {
      metodo: 'GET',
      padrao: /^\/turmas$/,
      perfil: 'Leitor',
      acao: (p) =>
        paginar(
          turmasVisiveis(p)
            .filter((t) =>
              ['unidadeId', 'anoLetivo', 'serie', 'turno', 'ativo'].every((f) =>
                igualSeInformado(p.params, f, t[f as keyof Turma]),
              ),
            )
            .map(({ clienteId: _c, ...t }) => t),
          p.params,
          {
            texto: (t) => [t.nome, t.serie],
            ordenacao: { nome: por('nome'), serie: por('serie'), anoLetivo: por('anoLetivo') },
            padrao: 'nome',
          },
        ),
    },
    {
      metodo: 'GET',
      padrao: /^\/turmas\/([^/]+)$/,
      perfil: 'Leitor',
      acao: (p) => achar(turmasVisiveis(p), p.ids[0]),
    },
    {
      metodo: 'GET',
      padrao: /^\/alunos$/,
      perfil: 'Leitor',
      acao: (p) =>
        paginar(
          alunosVisiveis(p)
            .filter((a) =>
              ['turmaId', 'situacao', 'ativo'].every((f) =>
                igualSeInformado(p.params, f, a[f as keyof Aluno]),
              ),
            )
            .map(({ clienteId: _c, ...a }) => a),
          p.params,
          {
            texto: (a) => [a.nome, a.matricula],
            ordenacao: {
              nome: por('nome'),
              matricula: por('matricula'),
              criadoEm: por('criadoEm'),
            },
            padrao: 'nome',
          },
        ),
    },
    {
      metodo: 'GET',
      padrao: /^\/alunos\/([^/]+)$/,
      perfil: 'Leitor',
      acao: (p) => achar(alunosVisiveis(p), p.ids[0]),
    },
  ],
};
