import { apiBaseUrl } from './client';
import type { StoredFile } from './contracts';
import { readProblem } from './errors';
import { authenticatedFetch } from './session';

export async function uploadFile(file: File): Promise<StoredFile> {
  const formData = new FormData();
  formData.append('file', file);

  const response = await authenticatedFetch(new Request(new URL(apiBaseUrl + '/api/files', window.location.origin), {
    method: 'POST',
    body: formData,
  }));
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response.json() as Promise<StoredFile>;
}

export async function fetchFileBlob(id: string, thumbnail = false): Promise<Blob> {
  const path = '/api/files/' + encodeURIComponent(id) + (thumbnail ? '/thumbnail' : '');
  const response = await authenticatedFetch(new Request(new URL(apiBaseUrl + path, window.location.origin), {
    method: 'GET',
  }));
  if (!response.ok) {
    throw await readProblem(response);
  }
  return response.blob();
}

export async function downloadFile(id: string, fileName: string): Promise<void> {
  const blob = await fetchFileBlob(id, false);
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = fileName;
  document.body.appendChild(link);
  link.click();
  document.body.removeChild(link);
  window.setTimeout(() => URL.revokeObjectURL(url), 1000);
}
