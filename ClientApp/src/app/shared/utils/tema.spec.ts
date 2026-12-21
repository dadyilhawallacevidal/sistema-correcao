import { contraste } from './cor';
import { variaveisDoTema } from './tema';
import { gerarSlug, sigla } from './texto';
import { urlArquivo } from './url';

describe('theme and text utils', () => {
  it('computes WCAG contrast', () => {
    expect(contraste('#000000', '#ffffff')).toBeCloseTo(21, 0);
    expect(contraste('#FFFFFF', '#ffffff')).toBe(1);
  });

  it('derives tokens from the two colors, falling back to the platform theme', () => {
    const vars = variaveisDoTema({ corPrimaria: '#0F4C3A', corSecundaria: '#F2B705' });
    expect(vars['--brand-primary']).toBe('#0F4C3A');
    expect(vars['--brand-accent']).toBe('#F2B705');
    expect(vars['--on-accent']).toBe('#1b1b1b');
    expect(contraste(vars['--brand-primary-strong'], '#ffffff')).toBeGreaterThanOrEqual(4.5);
    expect(variaveisDoTema(null)['--brand-primary']).toBe('#1F3B5A');
    expect(variaveisDoTema({ corPrimaria: 'red;x', corSecundaria: '' })['--brand-primary']).toBe('#1F3B5A');
  });

  it('builds initials, slugs and file URLs', () => {
    expect(sigla('SEMED Manaus')).toBe('SM');
    expect(sigla('Inove')).toBe('IN');
    expect(gerarSlug('SME São João de Meriti')).toBe('sme-sao-joao-de-meriti');
    expect(urlArquivo('/api/v1/x/logo', '/api/v1')).toBe('/api/v1/x/logo');
    expect(urlArquivo('/api/v1/x/logo', 'https://api.exemplo/api/v1')).toBe('https://api.exemplo/api/v1/x/logo');
    expect(urlArquivo(null, '/api/v1')).toBeNull();
  });
});
