/**
 * `logoUrl` vem relativa (`/api/v1/...`). Se a API estiver em outra origem
 * (apiUrl absoluta), a origem é prefixada.
 */
export function urlArquivo(url: string | null | undefined, apiUrl: string): string | null {
  if (!url) return null;
  if (/^(data:|blob:|https?:)/.test(url) || !/^https?:/.test(apiUrl)) return url;
  return new URL(apiUrl).origin + url;
}
