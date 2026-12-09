import type { ProcessExportData } from '../models/ProcessTypes';

export type User = { id: string; displayName: string; email: string };
export type Settings = {
  name: string; description: string | null; timeUnit: 'Minutes' | 'Hours' | 'Days' | 'Weeks'; currency: string;
};
export type Project = Settings & { id: string };
export type Diagram = {
  bpmnXml: string; errorCount: number; warningCount: number; isOptimizable: boolean;
};
export type Scenario = {
  index: number; totalDuration: number; timeUnit: string; totalCost: number; currency: string;
  criticalPath: string[]; activities: { bpmnId: string; name: string }[]; hasMissingEstimates: boolean;
};
export type Limits = {
  minCost: number; maxCost: number; currency: string; timeUnit: string;
  minCriticalPathDuration: number; maxCriticalPathDuration: number; maxDurationBound: number; notes: string[];
};
export type Matrix = {
  nodes: { name: string; bpmnId: string }[]; matrix: number[][]; convention: string; diagonalMeaning: string;
};
export type Optimal = { scenario: Scenario; objective: string; solver: string; bpmnXml: string; process: ProcessExportData };

const key = 'processOptimizer.token';
export const session = {
  token: () => sessionStorage.getItem(key),
  start: (token: string) => sessionStorage.setItem(key, token),
  end: () => sessionStorage.removeItem(key),
};

export class SessionExpired extends Error {}

async function request<T>(path: string, method = 'GET', body?: unknown): Promise<T> {
  const token = path === '/auth/login' || path === '/auth/register' ? null : session.token();
  const headers = new Headers();
  if (token) headers.set('Authorization', 'Bearer ' + token);
  if (body !== undefined) headers.set('Content-Type', 'application/json');
  const response = await fetch('/api' + path, { method, headers, body: JSON.stringify(body) });
  if (response.status === 401 && token) throw new SessionExpired('Session expired. Sign in again.');
  if (response.status === 204) return undefined as T;
  if (response.ok && path.endsWith('/diagram/file')) return await response.blob() as T;
  const result = await response.json().catch(() => null);
  if (!response.ok || !result || !('data' in result)) {
    const details = Object.values(result?.errors ?? {}).flat().join(' ');
    throw new Error(details || result?.message || 'API unavailable (HTTP ' + response.status + '). Check the backend.');
  }
  return result.data;
}

const project = (id: string) => '/projects/' + encodeURIComponent(id);
export const api = {
  register: (displayName: string, email: string, password: string) =>
    request<User>('/auth/register', 'POST', { displayName, email, password }),
  login: (email: string, password: string) =>
    request<{ accessToken: string; user: User }>('/auth/login', 'POST', { email, password }),
  me: () => request<User>('/auth/me'),
  list: () => request<Pick<Project, 'id' | 'name'>[]>('/projects'),
  create: (settings: Settings) => request<Project>('/projects', 'POST', settings),
  get: (id: string) => request<Project>(project(id)),
  update: (id: string, settings: Settings) => request<void>(project(id), 'PUT', settings),
  remove: (id: string) => request<void>(project(id), 'DELETE'),
  diagram: (id: string) => request<Diagram>(project(id) + '/diagram'),
  save: (id: string, bpmnXml: string) => request<Diagram>(project(id) + '/diagram', 'PUT', { bpmnXml }),
  saveJson: (id: string, data: ProcessExportData) => request<Diagram>(project(id) + '/diagram/json', 'PUT', data),
  file: (id: string) => request<Blob>(project(id) + '/diagram/file'),
  count: (id: string) => request<{ count: number }>(project(id) + '/scenario-count'),
  scenarios: (id: string) => request<Scenario[]>(project(id) + '/scenarios'),
  scenario: (id: string, index: string) => request<Scenario>(project(id) + '/scenarios/' + encodeURIComponent(index)),
  limits: (id: string, basis: 'Planned' | 'Pessimistic') =>
    request<Limits>(project(id) + '/resource-limits?basis=' + basis),
  matrix: (id: string) => request<Matrix>(project(id) + '/matrix'),
  optimize: (id: string, objective: 'Time' | 'Cost') =>
    request<Optimal>(project(id) + '/optimization?objective=' + objective),
};

export function download(blob: Blob, name: string) {
  const url = URL.createObjectURL(blob);
  const link = document.createElement('a');
  link.href = url;
  link.download = name;
  link.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
