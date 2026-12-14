import { ApiError } from './contracts';
import { MockFlowPactApi } from './mock-api';

describe('MockFlowPactApi', () => {
  const api = new MockFlowPactApi();

  beforeEach(async () => {
    window.localStorage.clear();
    await api.resetMockData();
    await api.login({ username: 'user', password: 'user123' });
  });

  it('provides the dashboard summary and filtered pagination', async () => {
    const summary = await api.getWorkspaceSummary();
    const firstPage = await api.listDiagrams({ page: 1, pageSize: 5 });
    const searchResult = await api.listDiagrams({ search: '权限' });

    expect(summary).toMatchObject({
      ownedCount: 18,
      sharedCount: 4
    });
    expect(summary.updatedTodayCount).toBeGreaterThanOrEqual(1);
    expect(firstPage.total).toBe(22);
    expect(firstPage.items).toHaveLength(5);
    expect(searchResult.items.map((diagram) => diagram.title)).toEqual(
      expect.arrayContaining(['权限校验时序', '权限模型总览'])
    );
  });

  it('rejects invalid login, unauthenticated access and repeated logout', async () => {
    await expect(
      api.login({ username: 'user', password: 'wrong-password' })
    ).rejects.toMatchObject({
      status: 401,
      code: 'INVALID_CREDENTIALS'
    });
    expect((await api.getCurrentUser()).username).toBe('user');

    await api.logout();
    await expect(api.getCurrentUser()).rejects.toMatchObject({
      status: 401,
      code: 'AUTH_REQUIRED'
    });
    await expect(api.logout()).rejects.toMatchObject({
      status: 401,
      code: 'AUTH_REQUIRED'
    });
  });

  it('rejects invalid list pagination and date filters', async () => {
    await expect(
      api.listDiagrams({ page: 0, pageSize: 101 })
    ).rejects.toMatchObject({
      status: 400,
      code: 'VALIDATION_FAILED',
      details: {
        fieldErrors: {
          page: expect.any(Array),
          pageSize: expect.any(Array)
        }
      }
    });
    await expect(
      api.listDiagrams({
        createdFrom: '2026-12-31',
        createdTo: '2026-12-01'
      })
    ).rejects.toMatchObject({
      status: 400,
      code: 'VALIDATION_FAILED'
    });
  });

  it('moves diagrams to root when their folder is deleted', async () => {
    const folder = await api.createFolder({ name: '临时文件夹' });
    const diagram = await api.createDiagram({
      title: '测试移动',
      folderId: folder.id
    });

    await api.deleteFolder(folder.id);
    const moved = await api.getDiagram(diagram.id);

    expect(moved.folderId).toBeNull();
    expect(moved.folderName).toBeNull();
  });

  it('preserves XML and reports a version conflict instead of overwriting', async () => {
    const staleEditor = new MockFlowPactApi();
    const diagram = await api.createDiagram({
      title: '并发测试',
      folderId: null
    });
    const xml = '<mxfile host="FlowPact"><diagram id="same">  <keep /></diagram></mxfile>';
    const firstSave = await api.saveDiagramContent(diagram.id, {
      content: xml,
      baseVersionNo: 1
    });

    let conflict: unknown;
    try {
      await staleEditor.saveDiagramContent(diagram.id, {
        content: '<mxfile>stale</mxfile>',
        baseVersionNo: 1
      });
    } catch (error) {
      conflict = error;
    }

    expect(firstSave.currentVersionNo).toBe(2);
    expect(firstSave.content).toBe(xml);
    expect(await api.getDiagramContent(diagram.id)).toMatchObject({
      content: xml,
      currentVersionNo: 2
    });
    expect(conflict).toBeInstanceOf(ApiError);
    expect(conflict).toMatchObject({
      status: 409,
      code: 'DIAGRAM_VERSION_CONFLICT',
      details: { currentVersionNo: 2 }
    });
  });

  it('lists, previews and rolls back immutable diagram versions', async () => {
    const diagram = await api.createDiagram({
      title: '版本历史测试',
      folderId: null
    });
    const initial = await api.getDiagramContent(diagram.id);
    const version2Xml = '<mxfile><diagram id="v2">second</diagram></mxfile>';
    await api.saveDiagramContent(diagram.id, {
      content: version2Xml,
      baseVersionNo: 1
    });

    const versions = await api.listDiagramVersions(diagram.id);
    expect(versions.map((version) => version.versionNo)).toEqual([2, 1]);
    expect(versions[0].isCurrent).toBe(true);
    expect(
      (await api.previewDiagramVersion(diagram.id, 1)).content
    ).toBe(initial.content);

    const rolledBack = await api.restoreDiagramVersion(diagram.id, 1);
    expect(rolledBack).toMatchObject({
      content: initial.content,
      currentVersionNo: 3
    });
    expect(
      (await api.previewDiagramVersion(diagram.id, 1)).content
    ).toBe(initial.content);
    expect((await api.listDiagramVersions(diagram.id))[0]).toMatchObject({
      versionNo: 3,
      sourceVersionNo: 1,
      isCurrent: true
    });
  });

  it('manages read-only share links and collaborators in the mock', async () => {
    const diagram = await api.createDiagram({
      title: '分享管理测试',
      folderId: null
    });
    const created = await api.createShareLink(diagram.id, { expiresAt: null });
    const shared = await api.getSharedDiagram(created.token);
    expect(shared).toMatchObject({
      title: diagram.title,
      currentVersionNo: 1
    });

    await api.addDiagramCollaborator(diagram.id, {
      username: 'chen',
      permission: 'View'
    });
    await api.updateDiagramCollaborator(diagram.id, 'user-chen', {
      permission: 'Edit'
    });
    const sharing = await api.getDiagramSharing(diagram.id);
    expect(sharing.links[0]).toMatchObject({
      id: created.id,
      status: 'Active',
      accessCount: 1
    });
    expect(sharing.collaborators[0]).toMatchObject({
      userId: 'user-chen',
      permission: 'Edit'
    });

    await api.revokeShareLink(diagram.id, created.id);
    await expect(api.getSharedDiagram(created.token)).rejects.toMatchObject({
      status: 410,
      code: 'SHARE_LINK_INACTIVE'
    });

    const transferred = await api.transferDiagramOwnership(diagram.id, {
      newOwnerUsername: 'chen'
    });
    expect(transferred).toMatchObject({
      ownerId: 'user-chen',
      access: 'Edit'
    });
  });

  it('changes passwords and administers users, roles, logs and metadata in the mock', async () => {
    await api.changePassword({
      currentPassword: 'user123',
      newPassword: 'new-password-123'
    });
    await api.logout();
    await expect(
      api.login({ username: 'user', password: 'user123' })
    ).rejects.toMatchObject({ status: 401 });
    await api.login({ username: 'user', password: 'new-password-123' });
    await api.logout();
    await api.login({ username: 'admin', password: 'admin123' });

    const created = await api.createAdminUser({
      username: 'new-user',
      displayName: '新用户',
      password: 'initial-password',
      role: 'User'
    });
    expect((await api.listAdminUsers({ search: 'new-user' })).items).toHaveLength(1);
    await api.resetAdminUserPassword(created.id, {
      newPassword: 'reset-password-123'
    });
    await api.updateAdminUserStatus(created.id, 'Disabled');
    await api.assignAdminUserRole(created.id, { role: 'Admin' });

    const roles = await api.listAdminRoles();
    expect(roles.map((role) => role.code)).toEqual(['Guest', 'User', 'Admin']);
    await expect(
      api.updateRolePermissions('Admin', {
        permissions: ['diagram.create', 'diagram.share']
      })
    ).rejects.toMatchObject({ status: 400 });

    const logs = await api.listAuditLogs({ action: 'user.create' });
    expect(logs.items[0].action).toBe('user.create');
    expect(JSON.stringify(logs)).not.toContain('initial-password');

    const metadata = await api.listAdminDiagrams({ search: '订单支付流程' });
    expect(metadata.items[0]).toMatchObject({ title: '订单支付流程' });
    expect(JSON.stringify(metadata)).not.toContain('<mxfile');
  });

  it('exports raw drawio only for editable diagrams and supports dedicated search', async () => {
    const diagram = await api.createDiagram({
      title: '导出测试图',
      folderId: null
    });
    const exported = await api.exportDiagramDrawio(diagram.id);
    expect(exported).toContain('<mxfile');

    await expect(
      api.exportDiagramDrawio('diagram-shared-3')
    ).rejects.toMatchObject({ status: 403, code: 'PERMISSION_DENIED' });

    const search = await api.searchDiagrams({
      scope: 'owned',
      search: '导出测试图'
    });
    expect(search.items.map((item) => item.id)).toContain(diagram.id);
  });

  it('covers diagram detail, update, copy, import and resource authorization failures', async () => {
    const created = await api.createDiagram({
      title: '接口测试图',
      folderId: null
    });
    const renamed = await api.updateDiagram(created.id, {
      title: '接口测试图-重命名'
    });
    const copied = await api.copyDiagram(created.id);
    const importedXml = '<mxfile host="FlowPact"><diagram id="imported" /></mxfile>';
    const imported = await api.importDiagram({
      fileName: 'imported.drawio',
      content: importedXml,
      folderId: null
    });

    expect(renamed.title).toBe('接口测试图-重命名');
    expect(copied.ownerId).toBe('user-lin');
    expect((await api.getDiagramContent(imported.id)).content).toBe(importedXml);

    await expect(
      api.createDiagram({ title: '  ', folderId: null })
    ).rejects.toMatchObject({ status: 400, code: 'VALIDATION_FAILED' });
    await expect(
      api.createDiagram({ title: '无效文件夹', folderId: 'missing-folder' })
    ).rejects.toMatchObject({ status: 404, code: 'RESOURCE_NOT_FOUND' });
    await expect(api.getDiagram('missing-diagram')).rejects.toMatchObject({
      status: 404,
      code: 'RESOURCE_NOT_FOUND'
    });
    await expect(api.getDiagramContent('missing-diagram')).rejects.toMatchObject({
      status: 404,
      code: 'RESOURCE_NOT_FOUND'
    });
    await expect(
      api.updateDiagram('diagram-shared-1', { title: '越权重命名' })
    ).rejects.toMatchObject({ status: 403, code: 'PERMISSION_DENIED' });
    await expect(api.deleteDiagram('diagram-shared-1')).rejects.toMatchObject({
      status: 403,
      code: 'PERMISSION_DENIED'
    });
    await expect(
      api.saveDiagramContent('diagram-shared-3', {
        content: '<mxfile />',
        baseVersionNo: 1
      })
    ).rejects.toMatchObject({ status: 403, code: 'PERMISSION_DENIED' });
    await expect(
      api.importDiagram({
        fileName: 'empty.drawio',
        content: '   ',
        folderId: null
      })
    ).rejects.toMatchObject({ status: 400, code: 'VALIDATION_FAILED' });
    await expect(
      api.importDiagram({
        fileName: 'large.drawio',
        content: 'x'.repeat(5 * 1024 * 1024 + 1),
        folderId: null
      })
    ).rejects.toMatchObject({ status: 413, code: 'CONTENT_TOO_LARGE' });
  });

  it('covers folder lifecycle and duplicate / missing-resource failures', async () => {
    const folder = await api.createFolder({ name: '接口文件夹' });
    const renamed = await api.updateFolder(folder.id, { name: '接口文件夹-新' });

    expect(renamed.name).toBe('接口文件夹-新');
    expect((await api.listFolders()).map((item) => item.id)).toContain(folder.id);

    await expect(api.createFolder({ name: '  ' })).rejects.toMatchObject({
      status: 400,
      code: 'VALIDATION_FAILED'
    });
    await expect(
      api.createFolder({ name: '接口文件夹-新' })
    ).rejects.toMatchObject({
      status: 400,
      code: 'VALIDATION_FAILED'
    });
    await expect(
      api.updateFolder('missing-folder', { name: '不存在' })
    ).rejects.toMatchObject({
      status: 404,
      code: 'RESOURCE_NOT_FOUND'
    });
    await expect(api.deleteFolder('missing-folder')).rejects.toMatchObject({
      status: 404,
      code: 'RESOURCE_NOT_FOUND'
    });
  });

  it('recycles and restores diagrams, and requires the title to purge', async () => {
    const diagram = await api.createDiagram({
      title: '回收站测试',
      folderId: null
    });
    await api.deleteDiagram(diagram.id);

    expect((await api.listRecycleBin()).map((item) => item.id)).toContain(
      diagram.id
    );

    await api.restoreDiagram(diagram.id);
    expect((await api.listDiagrams({ search: '回收站测试' })).total).toBe(1);

    await api.deleteDiagram(diagram.id);
    await expect(api.purgeDiagram(diagram.id, { confirmation: '错误标题' })).rejects.toMatchObject({
      status: 400,
      code: 'VALIDATION_FAILED'
    });
    await api.purgeDiagram(diagram.id, { confirmation: '回收站测试' });
    expect(await api.listRecycleBin()).toHaveLength(0);

    await expect(api.restoreDiagram('missing-diagram')).rejects.toMatchObject({
      status: 404,
      code: 'RESOURCE_NOT_FOUND'
    });
    await expect(
      api.purgeDiagram('missing-diagram', { confirmation: '不存在' })
    ).rejects.toMatchObject({
      status: 404,
      code: 'RESOURCE_NOT_FOUND'
    });
  });
});
