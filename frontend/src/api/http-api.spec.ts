import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import { ApiError } from './contracts';
import { HttpFlowPactApi } from './http-api';

const fetchMock = vi.fn<typeof fetch>();
const api = new HttpFlowPactApi('http://api.flowpact.local');

describe('HttpFlowPactApi', () => {
  beforeEach(() => {
    fetchMock.mockReset();
    vi.stubGlobal('fetch', fetchMock);
  });

  afterEach(() => {
    vi.unstubAllGlobals();
  });

  it('maps authentication and summary endpoints', async () => {
    fetchMock
      .mockResolvedValueOnce(jsonResponse({ userId: 'user-lin' }))
      .mockResolvedValueOnce(new Response(null, { status: 204 }))
      .mockResolvedValueOnce(jsonResponse({ userId: 'user-lin' }))
      .mockResolvedValueOnce(jsonResponse({ ownedCount: 1 }));

    await api.login({ username: 'user', password: 'user123' });
    await api.logout();
    await api.getCurrentUser();
    await api.getWorkspaceSummary();

    expect(fetchMock).toHaveBeenNthCalledWith(
      1,
      'http://api.flowpact.local/api/auth/login',
      expect.objectContaining({
        method: 'POST',
        body: JSON.stringify({ username: 'user', password: 'user123' })
      })
    );
    expect(requestCall(2)).toMatchObject({
      url: 'http://api.flowpact.local/api/auth/logout',
      method: 'POST'
    });
    expect(requestCall(3)).toMatchObject({
      url: 'http://api.flowpact.local/api/auth/me',
      method: 'GET'
    });
    expect(requestCall(4).url).toBe(
      'http://api.flowpact.local/api/diagrams/summary'
    );
  });

  it('maps every diagram endpoint, body and query string', async () => {
    fetchMock.mockImplementation(async (input, init) => {
      const path = new URL(String(input)).pathname;
      if (path.endsWith('/content') && init?.method === 'DELETE') {
        return new Response(null, { status: 204 });
      }
      if (path === '/api/diagrams' && init?.method === 'DELETE') {
        return new Response(null, { status: 204 });
      }

      return jsonResponse({ id: 'diagram-1' });
    });

    await api.listDiagrams({
      scope: 'shared',
      search: '权限',
      folderId: 'root',
      createdFrom: '2026-12-01',
      createdTo: '2026-12-31',
      sort: 'title_asc',
      page: 2,
      pageSize: 10
    });
    await api.getDiagram('diagram-1');
    await api.getDiagramContent('diagram-1');
    await api.createDiagram({ title: '新图', folderId: null });
    await api.updateDiagram('diagram-1', { title: '重命名', folderId: null });
    await api.copyDiagram('diagram-1');
    await api.deleteDiagram('diagram-1');
    await api.importDiagram({
      fileName: 'demo.drawio',
      content: '<mxfile />',
      folderId: null
    });
    await api.saveDiagramContent('diagram-1', {
      content: '<mxfile />',
      baseVersionNo: 2
    });

    const calls = fetchMock.mock.calls.map((_, index) => requestCall(index + 1));
    expect(calls[0]).toMatchObject({
      method: 'GET',
      url: expect.stringContaining('/api/diagrams?')
    });
    expect(calls[0].url).toContain('scope=shared');
    expect(calls[0].url).toContain('folderId=root');
    expect(calls[0].url).toContain('page=2');
    expect(calls[1]).toMatchObject({
      method: 'GET',
      url: 'http://api.flowpact.local/api/diagrams/diagram-1'
    });
    expect(calls[2].url).toBe(
      'http://api.flowpact.local/api/diagrams/diagram-1/content'
    );
    expect(calls[3]).toMatchObject({
      method: 'POST',
      url: 'http://api.flowpact.local/api/diagrams'
    });
    expect(calls[4]).toMatchObject({
      method: 'PATCH',
      url: 'http://api.flowpact.local/api/diagrams/diagram-1'
    });
    expect(calls[5].url).toBe(
      'http://api.flowpact.local/api/diagrams/diagram-1/copy'
    );
    expect(calls[6].method).toBe('DELETE');
    expect(calls[7].url).toBe(
      'http://api.flowpact.local/api/diagrams/import'
    );
    expect(calls[8]).toMatchObject({
      method: 'PUT',
      url: 'http://api.flowpact.local/api/diagrams/diagram-1/content'
    });
  });

  it('maps folder and recycle-bin endpoints', async () => {
    fetchMock.mockImplementation(async (_input, init) => {
      if (init?.method === 'DELETE') {
        return new Response(null, { status: 204 });
      }
      return jsonResponse({ id: 'resource-1' });
    });

    await api.listFolders();
    await api.createFolder({ name: '产品流程' });
    await api.updateFolder('folder-1', { name: '新名称' });
    await api.deleteFolder('folder-1');
    await api.listRecycleBin();
    await api.restoreDiagram('diagram-1');
    await api.purgeDiagram('diagram-1', { confirmation: '图标题' });

    const calls = fetchMock.mock.calls.map((_, index) => requestCall(index + 1));
    expect(calls.map((call) => call.method)).toEqual([
      'GET',
      'POST',
      'PATCH',
      'DELETE',
      'GET',
      'POST',
      'DELETE'
    ]);
    expect(calls.map((call) => new URL(call.url).pathname)).toEqual([
      '/api/folders',
      '/api/folders',
      '/api/folders/folder-1',
      '/api/folders/folder-1',
      '/api/recycle-bin',
      '/api/recycle-bin/diagram-1/restore',
      '/api/recycle-bin/diagram-1'
    ]);
    expect(calls[6].body).toBe(JSON.stringify({ confirmation: '图标题' }));
  });

  it('maps version list, preview and rollback endpoints', async () => {
    fetchMock.mockImplementation(async () => jsonResponse({ versionNo: 1 }));

    await api.listDiagramVersions('diagram-1');
    await api.previewDiagramVersion('diagram-1', 1);
    await api.restoreDiagramVersion('diagram-1', 1);

    const calls = fetchMock.mock.calls.map((_, index) => requestCall(index + 1));
    expect(calls.map((call) => call.method)).toEqual(['GET', 'GET', 'POST']);
    expect(calls.map((call) => new URL(call.url).pathname)).toEqual([
      '/api/diagrams/diagram-1/versions',
      '/api/diagrams/diagram-1/versions/1/preview',
      '/api/diagrams/diagram-1/versions/1/restore'
    ]);
  });

  it('maps Problem Details failures and version conflicts', async () => {
    fetchMock
      .mockResolvedValueOnce(
        jsonResponse(
          {
            title: '无权执行此操作',
            status: 403,
            code: 'PERMISSION_DENIED'
          },
          403
        )
      )
      .mockResolvedValueOnce(
        jsonResponse(
          {
            title: '图版本已更新',
            status: 409,
            code: 'DIAGRAM_VERSION_CONFLICT',
            currentVersionNo: 7
          },
          409
        )
      )
      .mockResolvedValueOnce(
        jsonResponse(
          {
            title: '分享链接已失效',
            status: 410,
            code: 'SHARE_LINK_INACTIVE'
          },
          410
        )
      )
      .mockResolvedValueOnce(new Response('server error', { status: 500 }));

    await expect(api.getDiagram('diagram-1')).rejects.toMatchObject({
      status: 403,
      code: 'PERMISSION_DENIED',
      message: '无权执行此操作'
    });
    await expect(
      api.saveDiagramContent('diagram-1', {
        content: '<mxfile />',
        baseVersionNo: 6
      })
    ).rejects.toMatchObject({
      status: 409,
      code: 'DIAGRAM_VERSION_CONFLICT',
      details: { currentVersionNo: 7 }
    });
    await expect(api.getDiagram('expired')).rejects.toMatchObject({
      status: 410,
      code: 'SHARE_LINK_INACTIVE'
    });
    await expect(api.getWorkspaceSummary()).rejects.toMatchObject({
      status: 500,
      code: 'REQUEST_FAILED',
      message: '请求处理失败，请稍后重试'
    });
  });

  it('rejects Mock-only reset when using HTTP mode', async () => {
    await expect(api.resetMockData()).rejects.toBeInstanceOf(ApiError);
    expect(fetchMock).not.toHaveBeenCalled();
  });
});

function jsonResponse(data: unknown, status = 200): Response {
  return new Response(JSON.stringify(data), {
    status,
    headers: { 'Content-Type': 'application/json' }
  });
}

function requestCall(
  callNumber: number
): { url: string; method: string; body: string | null } {
  const [input, init] = fetchMock.mock.calls[callNumber - 1] ?? [];
  return {
    url: String(input),
    method: init?.method ?? 'GET',
    body: typeof init?.body === 'string' ? init.body : null
  };
}
