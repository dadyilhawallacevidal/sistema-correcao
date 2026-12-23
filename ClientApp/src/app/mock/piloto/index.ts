import { ModuloMock } from './apoio-mock';
import { avaliacoesMock } from './avaliacoes.mock';
import { cadastrosMock } from './cadastros.mock';
import { desenhosMock } from './desenhos.mock';
import { jobsMock } from './jobs.mock';
import { leituraMock } from './leitura.mock';
import { resultadosMock } from './resultados.mock';
import { templatesMock } from './templates.mock';

/** Mocks dos módulos do piloto, atendidos pelo `MockApi` depois das rotas de identidade. */
export const MODULOS_PILOTO = [
  jobsMock,
  cadastrosMock,
  templatesMock,
  desenhosMock,
  avaliacoesMock,
  leituraMock,
  resultadosMock,
] as ModuloMock<unknown>[];
