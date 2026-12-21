export class MockErro {
  constructor(
    readonly status: number,
    readonly codigo: string,
    readonly title: string,
    readonly errors?: Record<string, string[]>,
    readonly headers: Record<string, string> = {},
  ) {}
}

export const naoEncontrado = () => new MockErro(404, 'nao-encontrado', 'Recurso não encontrado.');
export const negado = () => new MockErro(403, 'acesso-negado', 'Você não tem permissão para esta ação.');
export const duplicado = (oque: string) =>
  new MockErro(409, 'duplicado', `Já existe um registro com este ${oque}.`);
export const invalido = (errors: Record<string, string[]>) =>
  new MockErro(400, 'validacao', 'Um ou mais campos são inválidos.', errors);
