import { iguais } from './igualdade';

describe('iguais', () => {
  it('ignores the order of the keys and undefined entries', () => {
    expect(iguais({ a: 1, b: { c: 2, d: 3 } }, { b: { d: 3, c: 2 }, a: 1, e: undefined })).toBe(
      true,
    );
  });

  it('tells apart values, lists and missing entries', () => {
    expect(iguais({ a: 1 }, { a: 2 })).toBe(false);
    expect(iguais([1, 2], [2, 1])).toBe(false);
    expect(iguais([1], { 0: 1 })).toBe(false);
    expect(iguais({ a: null }, {})).toBe(false);
  });
});
