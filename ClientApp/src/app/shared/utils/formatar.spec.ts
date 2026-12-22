import {
  formatarBytes,
  formatarData,
  formatarDataHora,
  formatarNota,
  formatarPercentual,
} from './formatar';

describe('pt-BR formatting', () => {
  it('formats grades and percentages, with a dash for no value', () => {
    expect(formatarNota(6.82)).toBe('6,82');
    expect(formatarNota(10)).toBe('10,00');
    expect(formatarNota(null)).toBe('—');
    expect(formatarPercentual(0.825, 1)).toBe('82,5%');
    expect(formatarPercentual(1)).toBe('100%');
    expect(formatarPercentual(Number.NaN)).toBe('—');
  });

  it('keeps the day of a date without time', () => {
    expect(formatarData('2027-03-09')).toBe('09/03/2027');
    expect(formatarData(null)).toBe('—');
    expect(formatarDataHora('not a date')).toBe('—');
    expect(formatarDataHora('2027-03-15T13:00:00Z')).toContain('/03/2027');
  });

  it('formats file sizes', () => {
    expect(formatarBytes(512)).toBe('512 B');
    expect(formatarBytes(4815162)).toBe('4,6 MB');
    expect(formatarBytes(1048576)).toBe('1 MB');
  });
});
