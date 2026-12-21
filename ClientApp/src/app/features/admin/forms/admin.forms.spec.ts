import { Cliente, Empresa, Usuario } from '../models/admin.model';
import { ClienteForm } from './cliente.form';
import { EmpresaForm } from './empresa.form';
import { UnidadeForm } from './unidade.form';
import { UsuarioForm } from './usuario.form';
import { VinculoForm } from './vinculo.form';

const base = { id: '1', ativo: true, criadoEm: '', atualizadoEm: '' };

describe('admin forms', () => {
  it('EmpresaForm suggests the slug and sends the administrator only on creation', () => {
    const form = new EmpresaForm();
    form.controls.nome.setValue('Educa Mais');
    form.controls.administrador.setValue({ nome: 'Admin Educa', email: 'ADMIN@educa.app' });
    expect(form.valid).toBe(true);
    expect(form.payload).toEqual({
      nome: 'Educa Mais',
      slug: 'educa-mais',
      dominio: null,
      emailRemetente: null,
      tema: null,
      administrador: { nome: 'Admin Educa', email: 'admin@educa.app' },
    });
  });

  it('EmpresaForm on edit drops slug and administrator and completes the theme', () => {
    const form = new EmpresaForm();
    form.carregar({ ...base, nome: 'Inove', slug: 'inove', dominio: 'inove.app', emailRemetente: null, tema: null } as Empresa);
    form.controls.tema.controls.corPrimaria.setValue('#17275b');
    expect(form.payload).toEqual({
      nome: 'Inove',
      dominio: 'inove.app',
      emailRemetente: null,
      tema: { corPrimaria: '#17275B', corSecundaria: '#F28C28' },
      ativo: true,
    });
  });

  it('ClienteForm sends null colors to inherit and keeps immutable fields', () => {
    const form = new ClienteForm();
    form.carregar({
      ...base,
      empresaId: 'e1',
      nome: 'SEMED',
      slug: 'semed',
      dominio: null,
      tema: { corPrimaria: null, corSecundaria: '#E8731A' },
    } as Cliente);
    expect(form.payload).toEqual({
      empresaId: 'e1',
      nome: 'SEMED',
      slug: 'semed',
      dominio: null,
      ativo: true,
      tema: { corPrimaria: null, corSecundaria: '#E8731A' },
    });
  });

  it('UnidadeForm accepts only an 8 digit INEP and nulls empty fields', () => {
    const form = new UnidadeForm();
    form.controls.nome.setValue('E.M. Rio Negro');
    form.controls.codigoInep.setValue('123');
    expect(form.valid).toBe(false);
    form.controls.codigoInep.setValue('');
    expect(form.payload).toEqual({ nome: 'E.M. Rio Negro', codigoInep: null, distrito: null, ativo: true });
  });

  it('UsuarioForm locks own profile and status but still sends them', () => {
    const form = new UsuarioForm();
    form.carregar({ ...base, nome: 'Marina', email: 'm@x.app', perfil: 'AdminEmpresa', empresaId: 'e1' } as Usuario, true);
    expect(form.controls.perfil.disabled).toBe(true);
    expect(form.payload).toEqual({ nome: 'Marina', email: 'm@x.app', perfil: 'AdminEmpresa', ativo: true });
  });

  it('VinculoForm clears the unit when the client changes', () => {
    const form = new VinculoForm();
    expect(form.payload).toBeNull();
    form.controls.clienteId.setValue('c1');
    form.controls.unidadeId.setValue('u1');
    form.controls.clienteId.setValue('c2');
    expect(form.payload).toEqual({ clienteId: 'c2', unidadeId: null });
  });
});
