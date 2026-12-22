import { FormControl, FormGroup } from '@angular/forms';
import { ConsultaFiltroForm } from './consulta-filtro.form';
import { aplicarErrosServidor, mensagemErro } from './erros';
import { corPrimariaValida, dominioValido, politicaSenha } from './validadores';

describe('shared forms', () => {
  it('validates color contrast, password policy and domain', () => {
    expect(corPrimariaValida(new FormControl('#1F3B5A'))).toBeNull();
    expect(corPrimariaValida(new FormControl('#FACC15'))).toEqual({ contraste: true });
    expect(corPrimariaValida(new FormControl('azul'))).toEqual({ cor: true });
    expect(politicaSenha(new FormControl('Senha-Forte-2026'))).toBeNull();
    expect(politicaSenha(new FormControl('curta1A'))).not.toBeNull();
    expect(politicaSenha(new FormControl('semmaiuscula123'))).not.toBeNull();
    expect(dominioValido(new FormControl('Manaus.Correcao.app'))).toBeNull();
    expect(dominioValido(new FormControl('http://x'))).not.toBeNull();
  });

  it('keeps only non empty filters', () => {
    const form = new ConsultaFiltroForm([{ nome: 'ativo', rotulo: 'Situação', opcoes: [] }]);
    form.controls['busca'].setValue('  ana ');
    expect(form.parametros).toEqual({ busca: 'ana' });
  });

  it('spreads ProblemDetails errors over controls, nested included', () => {
    const form = new FormGroup({ nome: new FormControl(''), tema: new FormGroup({ corPrimaria: new FormControl('') }) });
    const sobras = aplicarErrosServidor(form, {
      status: 400,
      codigo: 'validacao',
      title: '',
      errors: { nome: ['Nome curto.'], 'tema.corPrimaria': ['Sem contraste.'], outro: ['Solto.'] },
    });
    expect(sobras).toEqual(['Solto.']);
    expect(mensagemErro(form.get('nome'))).toBe('Nome curto.');
    expect(mensagemErro(form.get('tema.corPrimaria'))).toBe('Sem contraste.');
  });

  it('sends the error of a whole group to the form notice', () => {
    const form = new FormGroup({ tema: new FormGroup({ corPrimaria: new FormControl('') }) });
    const sobras = aplicarErrosServidor(form, { status: 400, codigo: 'validacao', title: '', errors: { tema: ['Tema inválido.'] } });
    expect(sobras).toEqual(['Tema inválido.']);
  });
});
