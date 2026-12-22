/* Formatação pt-BR. `null`/`undefined` viram travessão. */

export const SEM_VALOR = '—';

const nota = new Intl.NumberFormat('pt-BR', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const dataHora = new Intl.DateTimeFormat('pt-BR', {
  day: '2-digit',
  month: '2-digit',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
});

export function formatarNota(valor: number | null | undefined): string {
  return valor === null || valor === undefined ? SEM_VALOR : nota.format(valor);
}

export function formatarNumero(valor: number | null | undefined, casas = 0): string {
  if (valor === null || valor === undefined) return SEM_VALOR;
  return valor.toLocaleString('pt-BR', {
    minimumFractionDigits: casas,
    maximumFractionDigits: casas,
  });
}

/** `fracao` de 0 a 1: `formatarPercentual(0.825, 1)` = "82,5%". */
export function formatarPercentual(fracao: number | null | undefined, casas = 0): string {
  if (fracao === null || fracao === undefined || !Number.isFinite(fracao)) return SEM_VALOR;
  return formatarNumero(fracao * 100, casas) + '%';
}

/** Data sem hora do contrato (`2027-03-09`): sem `Date`, para o fuso não mudar o dia. */
export function formatarData(data: string | null | undefined): string {
  const partes = /^(\d{4})-(\d{2})-(\d{2})/.exec(data ?? '');
  return partes ? `${partes[3]}/${partes[2]}/${partes[1]}` : SEM_VALOR;
}

/** Instante UTC exibido no fuso do navegador. */
export function formatarDataHora(instante: string | null | undefined): string {
  const data = instante ? new Date(instante) : null;
  return data && !Number.isNaN(data.getTime()) ? dataHora.format(data).replace(',', '') : SEM_VALOR;
}

export function formatarBytes(bytes: number | null | undefined): string {
  if (bytes === null || bytes === undefined) return SEM_VALOR;
  if (bytes < 1024) return `${bytes} B`;
  const unidades = ['KB', 'MB', 'GB'];
  let valor = bytes / 1024;
  let i = 0;
  while (valor >= 1024 && i < unidades.length - 1) {
    valor /= 1024;
    i++;
  }
  return `${formatarNumero(valor, valor < 10 && valor % 1 !== 0 ? 1 : 0)} ${unidades[i]}`;
}
