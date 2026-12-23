import { apiBaseUrl } from './client';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export interface ReportResultDto {
  name: string;
  title: string;
  isMoneyReport: boolean;
  columns: string[];
  rows: (string | number | boolean | null)[][];
}

export interface ReportQueryParams {
  from?: string;
  to?: string;
}

export const REPORT_DEFINITIONS = [
  { name: 'orders', category: 'operational' as const, isMoney: false },
  { name: 'sales-by-client', category: 'finance' as const, isMoney: true },
  { name: 'sales-by-category', category: 'finance' as const, isMoney: true },
  { name: 'payments-by-method', category: 'finance' as const, isMoney: true },
  { name: 'receivables-ageing', category: 'finance' as const, isMoney: true },
  { name: 'stock-balance', category: 'stock' as const, isMoney: false },
  { name: 'stock-movements', category: 'stock' as const, isMoney: false },
  { name: 'material-usage', category: 'stock' as const, isMoney: false },
  { name: 'damage', category: 'stock' as const, isMoney: false },
  { name: 'revisions', category: 'operational' as const, isMoney: false },
  { name: 'turnaround', category: 'operational' as const, isMoney: false },
] as const;

export type ReportName = typeof REPORT_DEFINITIONS[number]['name'];

function buildQuery(params: ReportQueryParams, format?: 'json' | 'xlsx' | 'pdf'): string {
  const search = new URLSearchParams();
  if (params.from) {
    search.set('from', params.from);
  }
  if (params.to) {
    search.set('to', params.to);
  }
  if (format) {
    search.set('format', format);
  }
  const qs = search.toString();
  return qs ? `?${qs}` : '';
}

function parseFilename(contentDisposition: string | null, fallback: string): string {
  if (!contentDisposition) {
    return fallback;
  }
  const utf8Match = /filename\*=UTF-8''([^;]+)/i.exec(contentDisposition);
  if (utf8Match?.[1]) {
    try {
      return decodeURIComponent(utf8Match[1]);
    } catch {
      return fallback;
    }
  }
  const asciiMatch = /filename="?([^";]+)"?/i.exec(contentDisposition);
  return asciiMatch?.[1] ?? fallback;
}

export function triggerBlobDownload(blob: Blob, fileName: string): void {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}

export async function getReport(name: string, params: ReportQueryParams = {}): Promise<ReportResultDto> {
  const path = '/api/reports/' + encodeURIComponent(name) + buildQuery(params, 'json');
  const response = await authenticatedFetch(
    new Request(new URL(apiBaseUrl + path, window.location.origin), { method: 'GET' }),
  );
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response.json() as Promise<ReportResultDto>;
}

export async function downloadReport(
  name: string,
  format: 'xlsx' | 'pdf',
  params: ReportQueryParams = {},
): Promise<string> {
  const path = '/api/reports/' + encodeURIComponent(name) + buildQuery(params, format);
  const response = await authenticatedFetch(
    new Request(new URL(apiBaseUrl + path, window.location.origin), { method: 'GET' }),
  );
  if (!response.ok) {
    throw await readProblem(response);
  }
  const fallback = `${name}.${format}`;
  const fileName = parseFilename(response.headers.get('content-disposition'), fallback);
  const blob = await response.blob();
  triggerBlobDownload(blob, fileName);
  return fileName;
}
