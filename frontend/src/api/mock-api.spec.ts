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
      sharedCount: 4,
      updatedTodayCount: 6
    });
    expect(firstPage.total).toBe(22);
    expect(firstPage.items).toHaveLength(5);
    expect(searchResult.items.map((diagram) => diagram.title)).toEqual(
      expect.arrayContaining(['权限校验时序', '权限模型总览'])
    );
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
  });
});
