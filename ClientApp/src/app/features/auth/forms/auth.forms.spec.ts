import { LoginForm } from './login.form';
import { TrocarSenhaForm } from './trocar-senha.form';

describe('auth forms', () => {
  it('normalizes the login payload and attaches the domain', () => {
    const form = new LoginForm();
    expect(form.valid).toBe(false);
    form.setValue({ email: 'Marina@Exemplo.gov.br', senha: 'x', manterConectado: true });
    expect(form.payload('a.app')).toEqual({
      email: 'marina@exemplo.gov.br',
      senha: 'x',
      manterConectado: true,
      dominio: 'a.app',
    });
  });

  it('requires a different and confirmed new password', () => {
    const form = new TrocarSenhaForm();
    form.setValue({ senhaAtual: 'Senha-Antiga-1', novaSenha: 'Senha-Antiga-1', confirmacao: 'outra' });
    expect(form.controls.novaSenha.errors).toEqual({ igualAtual: true });
    expect(form.controls.confirmacao.errors).toEqual({ diferente: true });
    form.controls.novaSenha.setValue('Senha-Nova-2026');
    form.controls.confirmacao.setValue('Senha-Nova-2026');
    expect(form.valid).toBe(true);
    expect(form.payload).toEqual({ senhaAtual: 'Senha-Antiga-1', novaSenha: 'Senha-Nova-2026' });
  });
});
