import { MockApi } from './mock-api';
import { IDS, SENHA_MOCK, criarBanco } from './mock-dados';

/** Comportamentos em que o mock precisa responder como a API. */
describe('MockApi parity with the API', () => {
  const memoria = (banco: unknown) =>
    ({ getItem: () => JSON.stringify(banco), setItem: () => undefined, removeItem: () => undefined }) as unknown as Storage;
  const pedir = (api: MockApi, metodo: string, caminho: string, consulta = '', corpo: unknown = null, token: string | null = null) =>
    api.responder(metodo, caminho, new URLSearchParams(consulta), corpo, token).body as never;

  it('answers the identity of an inactive company or client', () => {
    const banco = criarBanco();
    banco.empresas[0].ativo = false;
    banco.clientes[0].ativo = false;
    const api = new MockApi(memoria(banco));
    const identidade = pedir(api, 'GET', '/publico/identidade', `dominio=${banco.clientes[0].dominio}`) as {
      cliente: { id: string };
    };
    expect(identidade.cliente.id).toBe(IDS.manaus);
    expect(() => pedir(api, 'GET', '/publico/identidade', `dominio=${banco.empresas[0].dominio}`)).not.toThrow();
  });

  it('returns the effective theme of a company without colors', () => {
    const banco = criarBanco();
    banco.empresas[0].tema = null;
    const api = new MockApi(memoria(banco));
    const { accessToken } = pedir(api, 'POST', '/auth/login', '', {
      email: 'marina.costa@exemplo.gov.br',
      senha: SENHA_MOCK,
      dominio: banco.empresas[0].dominio,
    }) as { accessToken: string };
    const empresa = pedir(api, 'GET', `/empresas/${IDS.inove}`, '', null, accessToken) as { tema: unknown };
    expect(empresa.tema).toEqual({ corPrimaria: '#1F3B5A', corSecundaria: '#F28C28' });
  });
});
