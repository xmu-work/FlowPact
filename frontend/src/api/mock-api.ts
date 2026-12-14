import {
  ApiError,
  type CreateDiagramRequest,
  type CreateFolderRequest,
  type DiagramAccess,
  type DiagramContent,
  type DiagramDetail,
  type DiagramListQuery,
  type DiagramStatus,
  type DiagramSummary,
  type DiagramVersionPreview,
  type DiagramVersionSummary,
  type FlowPactApi,
  type FolderSummary,
  type ImportDiagramRequest,
  type LoginRequest,
  type PagedResult,
  type PermissionCode,
  type PurgeDiagramRequest,
  type SaveDiagramContentRequest,
  type UpdateDiagramRequest,
  type UpdateFolderRequest,
  type UserSession,
  type WorkspaceSummary
} from './contracts';

const MOCK_DATABASE_KEY = 'flowpact.mock.database.v1';
const MOCK_SESSION_KEY = 'flowpact.mock.session.v1';
const MOCK_SCHEMA_VERSION = 2;
const MAX_CONTENT_BYTES = 5 * 1024 * 1024;

interface MockUser {
  id: string;
  username: string;
  displayName: string;
  password: string;
  role: 'User' | 'Admin';
  permissions: PermissionCode[];
}

interface MockFolder {
  id: string;
  ownerId: string;
  name: string;
  createdAt: string;
  updatedAt: string;
}

interface MockDiagram {
  id: string;
  ownerId: string;
  folderId: string | null;
  title: string;
  status: DiagramStatus;
  access: DiagramAccess;
  sizeBytes: number;
  currentVersionNo: number;
  createdAt: string;
  updatedAt: string;
  deletedAt: string | null;
  purgeAt: string | null;
  content: string;
  versions: MockDiagramVersion[];
}

interface MockDiagramVersion {
  versionNo: number;
  content: string;
  sizeBytes: number;
  createdBy: string;
  createdAt: string;
  sourceVersionNo: number | null;
}

interface MockDatabase {
  version: number;
  users: MockUser[];
  folders: MockFolder[];
  diagrams: MockDiagram[];
}

const USER_PERMISSIONS: PermissionCode[] = [
  'diagram.create',
  'diagram.edit_own',
  'diagram.delete_own',
  'diagram.share',
  'diagram.transfer',
  'diagram.restore',
  'diagram.edit_shared'
];

let memoryDatabase: MockDatabase | null = null;
let memorySession: string | null = null;
let storageAvailability: boolean | null = null;

export class MockFlowPactApi implements FlowPactApi {
  async login(request: LoginRequest): Promise<UserSession> {
    await waitForMockLatency();
    const database = loadDatabase();
    const user = database.users.find(
      (candidate) =>
        candidate.username === request.username.trim() &&
        candidate.password === request.password
    );

    if (user === undefined) {
      throw new ApiError(401, 'INVALID_CREDENTIALS', '账号或密码不正确');
    }

    const session = toSession(user);
    saveMockSession(user.id);
    return session;
  }

  async logout(): Promise<void> {
    await waitForMockLatency(80);
    if (loadMockSession() === null) {
      throw new ApiError(401, 'AUTH_REQUIRED', '当前没有可撤销的登录会话');
    }
    saveMockSession(null);
  }

  async getCurrentUser(): Promise<UserSession> {
    await waitForMockLatency(80);
    const database = loadDatabase();
    const userId = loadMockSession();
    const user = database.users.find((candidate) => candidate.id === userId);

    if (user === undefined) {
      throw new ApiError(401, 'AUTH_REQUIRED', '登录状态已失效，请重新登录');
    }

    return toSession(user);
  }

  async getWorkspaceSummary(): Promise<WorkspaceSummary> {
    const { user, database } = await getAuthenticatedState();
    const visible = database.diagrams.filter(
      (diagram) => diagram.status === 'Active' && isVisibleTo(diagram, user.id)
    );
    const today = new Date().toDateString();

    return {
      ownedCount: visible.filter((diagram) => diagram.ownerId === user.id).length,
      sharedCount: visible.filter((diagram) => diagram.ownerId !== user.id).length,
      updatedTodayCount: visible.filter(
        (diagram) => new Date(diagram.updatedAt).toDateString() === today
      ).length,
      lastUpdatedAt:
        visible
          .map((diagram) => diagram.updatedAt)
          .sort((left, right) => right.localeCompare(left))[0] ?? null
    };
  }

  async listDiagrams(
    query: DiagramListQuery = {}
  ): Promise<PagedResult<DiagramSummary>> {
    const { user, database } = await getAuthenticatedState();
    validateDiagramListQuery(query);
    const page = query.page ?? 1;
    const pageSize = query.pageSize ?? 20;
    const search = query.search?.trim().toLocaleLowerCase('zh-CN') ?? '';
    const scope = query.scope ?? 'all';
    let diagrams = database.diagrams.filter(
      (diagram) =>
        diagram.status === 'Active' &&
        isVisibleTo(diagram, user.id) &&
        (scope === 'all' ||
          (scope === 'owned' && diagram.ownerId === user.id) ||
          (scope === 'shared' && diagram.ownerId !== user.id))
    );

    if (search) {
      diagrams = diagrams.filter((diagram) =>
        diagram.title.toLocaleLowerCase('zh-CN').includes(search)
      );
    }

    if (query.folderId !== undefined) {
      diagrams = diagrams.filter((diagram) =>
        query.folderId === 'root'
          ? diagram.folderId === null
          : diagram.folderId === query.folderId
      );
    }

    if (query.createdFrom) {
      diagrams = diagrams.filter(
        (diagram) => diagram.createdAt.slice(0, 10) >= query.createdFrom!
      );
    }

    if (query.createdTo) {
      diagrams = diagrams.filter(
        (diagram) => diagram.createdAt.slice(0, 10) <= query.createdTo!
      );
    }

    diagrams = sortDiagrams(diagrams, query.sort ?? 'updated_desc');
    const total = diagrams.length;
    const paged = diagrams.slice((page - 1) * pageSize, page * pageSize);

    return {
      items: paged.map((diagram) => toSummary(diagram, database)),
      page,
      pageSize,
      total
    };
  }

  async getDiagram(id: string): Promise<DiagramDetail> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    return toDetail(diagram, user.id, database);
  }

  async getDiagramContent(id: string): Promise<DiagramContent> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);

    return {
      diagramId: diagram.id,
      content: diagram.content,
      currentVersionNo: diagram.currentVersionNo,
      updatedAt: diagram.updatedAt
    };
  }

  async createDiagram(request: CreateDiagramRequest): Promise<DiagramDetail> {
    const { user, database } = await getAuthenticatedState();
    const title = validateDiagramTitle(request.title);
    validateFolder(database, request.folderId, user.id);
    const now = new Date().toISOString();
    const content = createInitialDiagramXml(title);
    const diagram: MockDiagram = {
      id: createId('diagram'),
      ownerId: user.id,
      folderId: request.folderId,
      title,
      status: 'Active',
      access: 'Owner',
      currentVersionNo: 1,
      sizeBytes: byteLength(content),
      createdAt: now,
      updatedAt: now,
      deletedAt: null,
      purgeAt: null,
      content,
      versions: [createVersionRecord(1, content, user.id, now, null)]
    };

    database.diagrams.unshift(diagram);
    saveDatabase(database);
    return toDetail(diagram, user.id, database);
  }

  async updateDiagram(
    id: string,
    request: UpdateDiagramRequest
  ): Promise<DiagramDetail> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);

    if (request.title !== undefined) {
      diagram.title = validateDiagramTitle(request.title);
    }

    if (request.folderId !== undefined) {
      validateFolder(database, request.folderId, user.id);
      diagram.folderId = request.folderId;
    }

    diagram.updatedAt = new Date().toISOString();
    saveDatabase(database);
    return toDetail(diagram, user.id, database);
  }

  async copyDiagram(id: string): Promise<DiagramDetail> {
    const { user, database } = await getAuthenticatedState();
    const source = getActiveDiagram(database, id, user.id);
    const now = new Date().toISOString();
    const copy: MockDiagram = {
      ...source,
      id: createId('diagram'),
      ownerId: user.id,
      folderId: null,
      title: createCopyTitle(source.title, database, user.id),
      access: 'Owner',
      currentVersionNo: 1,
      createdAt: now,
      updatedAt: now,
      deletedAt: null,
      purgeAt: null,
      versions: [createVersionRecord(1, source.content, user.id, now, null)]
    };

    database.diagrams.unshift(copy);
    saveDatabase(database);
    return toDetail(copy, user.id, database);
  }

  async deleteDiagram(id: string): Promise<void> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    const now = new Date();
    const purgeAt = new Date(now);
    purgeAt.setDate(purgeAt.getDate() + 30);
    diagram.status = 'RecycleBin';
    diagram.deletedAt = now.toISOString();
    diagram.purgeAt = purgeAt.toISOString();
    diagram.updatedAt = now.toISOString();
    saveDatabase(database);
  }

  async importDiagram(request: ImportDiagramRequest): Promise<DiagramDetail> {
    if (!request.content.trim()) {
      throw new ApiError(400, 'VALIDATION_FAILED', '导入文件内容不能为空');
    }

    const contentBytes = byteLength(request.content);
    if (contentBytes > MAX_CONTENT_BYTES) {
      throw new ApiError(413, 'CONTENT_TOO_LARGE', '图内容不能超过 5 MB');
    }

    const title = request.fileName
      .replace(/\.drawio$/i, '')
      .trim()
      .slice(0, 200);
    const created = await this.createDiagram({
      title: title || '导入的图',
      folderId: request.folderId
    });
    const { database } = await getAuthenticatedState();
    const diagram = database.diagrams.find((candidate) => candidate.id === created.id);

    if (diagram === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '导入的图不存在');
    }

    diagram.content = request.content;
    diagram.sizeBytes = contentBytes;
    diagram.updatedAt = new Date().toISOString();
    diagram.versions = [
      createVersionRecord(
        1,
        request.content,
        diagram.ownerId,
        diagram.updatedAt,
        null
      )
    ];
    saveDatabase(database);
    return toDetail(diagram, diagram.ownerId, database);
  }

  async saveDiagramContent(
    id: string,
    request: SaveDiagramContentRequest
  ): Promise<DiagramContent> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);

    if (diagram.access === 'View' && diagram.ownerId !== user.id) {
      throw new ApiError(403, 'PERMISSION_DENIED', '你没有编辑此图的权限');
    }

    if (request.baseVersionNo !== diagram.currentVersionNo) {
      throw new ApiError(
        409,
        'DIAGRAM_VERSION_CONFLICT',
        '图已被其他编辑者更新，请选择放弃或覆盖当前版本',
        { currentVersionNo: diagram.currentVersionNo }
      );
    }

    const sizeBytes = byteLength(request.content);
    if (sizeBytes > MAX_CONTENT_BYTES) {
      throw new ApiError(413, 'CONTENT_TOO_LARGE', '图内容不能超过 5 MB');
    }

    const now = new Date().toISOString();
    diagram.content = request.content;
    diagram.sizeBytes = sizeBytes;
    diagram.currentVersionNo += 1;
    diagram.updatedAt = now;
    diagram.versions.unshift(
      createVersionRecord(
        diagram.currentVersionNo,
        diagram.content,
        user.id,
        now,
        null
      )
    );
    diagram.versions = diagram.versions.slice(0, 20);
    saveDatabase(database);

    return {
      diagramId: diagram.id,
      content: diagram.content,
      currentVersionNo: diagram.currentVersionNo,
      updatedAt: diagram.updatedAt
    };
  }

  async listDiagramVersions(id: string): Promise<DiagramVersionSummary[]> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    return [...diagram.versions]
      .sort((left, right) => right.versionNo - left.versionNo)
      .map((version) => ({
        versionNo: version.versionNo,
        sizeBytes: version.sizeBytes,
        createdBy: version.createdBy,
        createdByName:
          database.users.find((candidate) => candidate.id === version.createdBy)
            ?.displayName ?? version.createdBy,
        createdAt: version.createdAt,
        sourceVersionNo: version.sourceVersionNo,
        isCurrent: version.versionNo === diagram.currentVersionNo
      }));
  }

  async previewDiagramVersion(
    id: string,
    versionNo: number
  ): Promise<DiagramVersionPreview> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    const version = diagram.versions.find(
      (candidate) => candidate.versionNo === versionNo
    );
    if (version === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '历史版本不存在');
    }

    return {
      diagramId: diagram.id,
      versionNo: version.versionNo,
      content: version.content,
      sizeBytes: version.sizeBytes,
      createdAt: version.createdAt
    };
  }

  async restoreDiagramVersion(
    id: string,
    versionNo: number
  ): Promise<DiagramContent> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    if (diagram.access === 'View' && diagram.ownerId !== user.id) {
      throw new ApiError(403, 'PERMISSION_DENIED', '你没有编辑此图的权限');
    }

    const target = diagram.versions.find(
      (candidate) => candidate.versionNo === versionNo
    );
    if (target === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '历史版本不存在');
    }

    const now = new Date().toISOString();
    diagram.currentVersionNo += 1;
    diagram.content = target.content;
    diagram.sizeBytes = target.sizeBytes;
    diagram.updatedAt = now;
    diagram.versions.unshift(
      createVersionRecord(
        diagram.currentVersionNo,
        target.content,
        user.id,
        now,
        target.versionNo
      )
    );
    diagram.versions = diagram.versions.slice(0, 20);
    saveDatabase(database);
    return {
      diagramId: diagram.id,
      content: diagram.content,
      currentVersionNo: diagram.currentVersionNo,
      updatedAt: diagram.updatedAt
    };
  }

  async listFolders(): Promise<FolderSummary[]> {
    const { user, database } = await getAuthenticatedState();
    return database.folders
      .filter((folder) => folder.ownerId === user.id)
      .sort((left, right) => left.name.localeCompare(right.name, 'zh-CN'))
      .map((folder) => toFolderSummary(folder, database));
  }

  async createFolder(request: CreateFolderRequest): Promise<FolderSummary> {
    const { user, database } = await getAuthenticatedState();
    const name = validateFolderName(request.name);
    ensureFolderNameAvailable(database, user.id, name);
    const now = new Date().toISOString();
    const folder: MockFolder = {
      id: createId('folder'),
      ownerId: user.id,
      name,
      createdAt: now,
      updatedAt: now
    };
    database.folders.push(folder);
    saveDatabase(database);
    return toFolderSummary(folder, database);
  }

  async updateFolder(
    id: string,
    request: UpdateFolderRequest
  ): Promise<FolderSummary> {
    const { user, database } = await getAuthenticatedState();
    const folder = getFolder(database, id, user.id);
    const name = validateFolderName(request.name);
    ensureFolderNameAvailable(database, user.id, name, id);
    folder.name = name;
    folder.updatedAt = new Date().toISOString();
    saveDatabase(database);
    return toFolderSummary(folder, database);
  }

  async deleteFolder(id: string): Promise<void> {
    const { user, database } = await getAuthenticatedState();
    getFolder(database, id, user.id);
    const now = new Date().toISOString();

    for (const diagram of database.diagrams) {
      if (diagram.ownerId === user.id && diagram.folderId === id) {
        diagram.folderId = null;
        diagram.updatedAt = now;
      }
    }

    database.folders = database.folders.filter((folder) => folder.id !== id);
    saveDatabase(database);
  }

  async listRecycleBin(): Promise<DiagramSummary[]> {
    const { user, database } = await getAuthenticatedState();
    return database.diagrams
      .filter(
        (diagram) =>
          diagram.ownerId === user.id && diagram.status === 'RecycleBin'
      )
      .sort((left, right) =>
        (right.deletedAt ?? '').localeCompare(left.deletedAt ?? '')
      )
      .map((diagram) => toSummary(diagram, database));
  }

  async restoreDiagram(id: string): Promise<DiagramDetail> {
    const { user, database } = await getAuthenticatedState();
    const diagram = database.diagrams.find(
      (candidate) =>
        candidate.id === id &&
        candidate.ownerId === user.id &&
        candidate.status === 'RecycleBin'
    );

    if (diagram === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '回收站中不存在此图');
    }

    diagram.status = 'Active';
    diagram.deletedAt = null;
    diagram.purgeAt = null;
    diagram.updatedAt = new Date().toISOString();
    saveDatabase(database);
    return toDetail(diagram, user.id, database);
  }

  async purgeDiagram(id: string, request: PurgeDiagramRequest): Promise<void> {
    const { user, database } = await getAuthenticatedState();
    const diagram = database.diagrams.find(
      (candidate) =>
        candidate.id === id &&
        candidate.ownerId === user.id &&
        candidate.status === 'RecycleBin'
    );

    if (diagram === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '回收站中不存在此图');
    }

    if (request.confirmation !== diagram.title) {
      throw new ApiError(
        400,
        'VALIDATION_FAILED',
        '请输入完整图标题以确认彻底删除'
      );
    }

    database.diagrams = database.diagrams.filter(
      (candidate) => candidate.id !== id
    );
    saveDatabase(database);
  }

  async resetMockData(): Promise<void> {
    await waitForMockLatency(100);
    memoryDatabase = null;
    removeStoredValue(MOCK_DATABASE_KEY);
    saveDatabase(createInitialDatabase());
  }
}

async function getAuthenticatedState(): Promise<{
  user: MockUser;
  database: MockDatabase;
}> {
  await waitForMockLatency();
  const database = loadDatabase();
  const userId = loadMockSession();
  const user = database.users.find((candidate) => candidate.id === userId);

  if (user === undefined) {
    throw new ApiError(401, 'AUTH_REQUIRED', '登录状态已失效，请重新登录');
  }

  return { user, database };
}

function loadDatabase(): MockDatabase {
  if (isStorageAvailable()) {
    const stored = readStoredValue(MOCK_DATABASE_KEY);
    if (stored !== null) {
      try {
        const parsed = JSON.parse(stored) as MockDatabase;
        if (parsed.version === MOCK_SCHEMA_VERSION) {
          memoryDatabase = parsed;
          return parsed;
        }
      } catch {
        removeStoredValue(MOCK_DATABASE_KEY);
      }
    }
  } else if (memoryDatabase !== null) {
    return memoryDatabase;
  }

  memoryDatabase = createInitialDatabase();
  saveDatabase(memoryDatabase);
  return memoryDatabase;
}

function saveDatabase(database: MockDatabase) {
  memoryDatabase = database;
  writeStoredValue(MOCK_DATABASE_KEY, JSON.stringify(database));
}

function loadMockSession(): string | null {
  return isStorageAvailable()
    ? readStoredValue(MOCK_SESSION_KEY)
    : memorySession;
}

function saveMockSession(userId: string | null) {
  memorySession = userId;
  if (userId === null) {
    removeStoredValue(MOCK_SESSION_KEY);
  } else {
    writeStoredValue(MOCK_SESSION_KEY, userId);
  }
}

function getActiveDiagram(
  database: MockDatabase,
  diagramId: string,
  userId: string
): MockDiagram {
  const diagram = database.diagrams.find(
    (candidate) => candidate.id === diagramId && candidate.status === 'Active'
  );

  if (diagram === undefined || !isVisibleTo(diagram, userId)) {
    throw new ApiError(404, 'RESOURCE_NOT_FOUND', '图不存在或你无权访问');
  }

  return diagram;
}

function getFolder(
  database: MockDatabase,
  folderId: string,
  userId: string
): MockFolder {
  const folder = database.folders.find(
    (candidate) => candidate.id === folderId && candidate.ownerId === userId
  );

  if (folder === undefined) {
    throw new ApiError(404, 'RESOURCE_NOT_FOUND', '文件夹不存在');
  }

  return folder;
}

function validateFolder(
  database: MockDatabase,
  folderId: string | null,
  userId: string
) {
  if (folderId !== null) {
    getFolder(database, folderId, userId);
  }
}

function requireOwner(diagram: MockDiagram, userId: string) {
  if (diagram.ownerId !== userId) {
    throw new ApiError(403, 'PERMISSION_DENIED', '只有所有者可以执行此操作');
  }
}

function isVisibleTo(diagram: MockDiagram, userId: string): boolean {
  return diagram.ownerId === userId || diagram.access === 'Edit' || diagram.access === 'View';
}

function toSession(user: MockUser): UserSession {
  return {
    userId: user.id,
    username: user.username,
    displayName: user.displayName,
    role: user.role,
    permissions: user.permissions
  };
}

function toSummary(
  diagram: MockDiagram,
  database: MockDatabase
): DiagramSummary {
  const owner = database.users.find((user) => user.id === diagram.ownerId);
  const folder = database.folders.find((candidate) => candidate.id === diagram.folderId);

  return {
    id: diagram.id,
    title: diagram.title,
    ownerId: diagram.ownerId,
    ownerName: owner?.displayName ?? '未知用户',
    folderId: diagram.folderId,
    folderName: folder?.name ?? null,
    access: diagram.access,
    status: diagram.status,
    sizeBytes: diagram.sizeBytes,
    currentVersionNo: diagram.currentVersionNo,
    createdAt: diagram.createdAt,
    updatedAt: diagram.updatedAt,
    deletedAt: diagram.deletedAt,
    purgeAt: diagram.purgeAt
  };
}

function toDetail(
  diagram: MockDiagram,
  currentUserId: string,
  database: MockDatabase
): DiagramDetail {
  const summary = toSummary(diagram, database);
  const isOwner = diagram.ownerId === currentUserId;

  return {
    ...summary,
    readOnly: !isOwner && diagram.access === 'View',
    canDelete: isOwner,
    canRename: isOwner,
    canMove: isOwner,
    canCopy: isOwner || diagram.access === 'Edit',
    canShare: isOwner
  };
}

function toFolderSummary(
  folder: MockFolder,
  database: MockDatabase
): FolderSummary {
  return {
    id: folder.id,
    name: folder.name,
    diagramCount: database.diagrams.filter(
      (diagram) =>
        diagram.status === 'Active' &&
        diagram.ownerId === folder.ownerId &&
        diagram.folderId === folder.id
    ).length,
    createdAt: folder.createdAt,
    updatedAt: folder.updatedAt
  };
}

function sortDiagrams(
  diagrams: MockDiagram[],
  sort: NonNullable<DiagramListQuery['sort']>
): MockDiagram[] {
  return [...diagrams].sort((left, right) => {
    if (sort === 'title_asc') {
      return left.title.localeCompare(right.title, 'zh-CN');
    }

    if (sort === 'created_desc') {
      return right.createdAt.localeCompare(left.createdAt);
    }

    return right.updatedAt.localeCompare(left.updatedAt);
  });
}

function createCopyTitle(
  sourceTitle: string,
  database: MockDatabase,
  ownerId: string
): string {
  const existingTitles = new Set(
    database.diagrams
      .filter((diagram) => diagram.ownerId === ownerId)
      .map((diagram) => diagram.title)
  );
  const baseTitle = `${sourceTitle} - 副本`;

  if (!existingTitles.has(baseTitle)) {
    return baseTitle;
  }

  let index = 2;
  while (existingTitles.has(`${baseTitle} ${index}`)) {
    index += 1;
  }

  return `${baseTitle} ${index}`;
}

function validateDiagramTitle(value: string): string {
  const title = value.trim();

  if (!title) {
    throw new ApiError(400, 'VALIDATION_FAILED', '请输入图名称', {
      fieldErrors: { title: ['图名称不能为空'] }
    });
  }

  if (title.length > 200) {
    throw new ApiError(400, 'VALIDATION_FAILED', '图名称不能超过 200 个字符', {
      fieldErrors: { title: ['图名称不能超过 200 个字符'] }
    });
  }

  return title;
}

function validateFolderName(value: string): string {
  const name = value.trim();

  if (!name) {
    throw new ApiError(400, 'VALIDATION_FAILED', '请输入文件夹名称', {
      fieldErrors: { name: ['文件夹名称不能为空'] }
    });
  }

  if (name.length > 100) {
    throw new ApiError(400, 'VALIDATION_FAILED', '文件夹名称不能超过 100 个字符', {
      fieldErrors: { name: ['文件夹名称不能超过 100 个字符'] }
    });
  }

  return name;
}

function ensureFolderNameAvailable(
  database: MockDatabase,
  ownerId: string,
  name: string,
  exceptId?: string
) {
  const duplicate = database.folders.some(
    (folder) =>
      folder.ownerId === ownerId &&
      folder.id !== exceptId &&
      folder.name.toLocaleLowerCase('zh-CN') === name.toLocaleLowerCase('zh-CN')
  );

  if (duplicate) {
    throw new ApiError(400, 'VALIDATION_FAILED', '已存在同名文件夹');
  }
}

function validateDiagramListQuery(query: DiagramListQuery) {
  const fieldErrors: Record<string, string[]> = {};
  const page = query.page ?? 1;
  const pageSize = query.pageSize ?? 20;

  if (!Number.isInteger(page) || page < 1) {
    fieldErrors.page = ['页码必须是从 1 开始的整数'];
  }

  if (!Number.isInteger(pageSize) || pageSize < 1 || pageSize > 100) {
    fieldErrors.pageSize = ['每页数量必须是 1–100 的整数'];
  }

  if (
    query.scope !== undefined &&
    !['owned', 'shared', 'all'].includes(query.scope)
  ) {
    fieldErrors.scope = ['scope 只能是 owned、shared 或 all'];
  }

  if (
    query.sort !== undefined &&
    !['updated_desc', 'created_desc', 'title_asc'].includes(query.sort)
  ) {
    fieldErrors.sort = ['不支持的排序方式'];
  }

  if ((query.search?.length ?? 0) > 100) {
    fieldErrors.search = ['搜索关键词不能超过 100 个字符'];
  }

  if (
    query.createdFrom !== undefined &&
    !isIsoDate(query.createdFrom)
  ) {
    fieldErrors.createdFrom = ['createdFrom 必须使用 yyyy-MM-dd 格式'];
  }

  if (query.createdTo !== undefined && !isIsoDate(query.createdTo)) {
    fieldErrors.createdTo = ['createdTo 必须使用 yyyy-MM-dd 格式'];
  }

  if (
    query.createdFrom !== undefined &&
    query.createdTo !== undefined &&
    query.createdFrom > query.createdTo
  ) {
    fieldErrors.createdTo = ['createdTo 不能早于 createdFrom'];
  }

  if (Object.keys(fieldErrors).length > 0) {
    throw new ApiError(400, 'VALIDATION_FAILED', '图列表查询参数不正确', {
      fieldErrors
    });
  }
}

function isIsoDate(value: string): boolean {
  return /^\d{4}-\d{2}-\d{2}$/.test(value) && !Number.isNaN(Date.parse(value));
}

function createInitialDatabase(): MockDatabase {
  const now = new Date();
  const user: MockUser = {
    id: 'user-lin',
    username: 'user',
    displayName: '林舟',
    password: 'user123',
    role: 'User',
    permissions: USER_PERMISSIONS
  };
  const otherUsers: MockUser[] = [
    {
      id: 'user-chen',
      username: 'chen',
      displayName: '陈墨',
      password: 'mock-only',
      role: 'User',
      permissions: USER_PERMISSIONS
    },
    {
      id: 'user-zhou',
      username: 'zhou',
      displayName: '周宁',
      password: 'mock-only',
      role: 'User',
      permissions: USER_PERMISSIONS
    }
  ];
  const folders: MockFolder[] = [
    createFolderRecord('folder-product', user.id, '产品流程', now),
    createFolderRecord('folder-learning', user.id, '学习计划', now),
    createFolderRecord('folder-architecture', user.id, '架构草稿', now)
  ];
  const ownedSeeds = [
    ['订单支付流程', 'folder-product', 0],
    ['用户登录状态机', 'folder-product', 1],
    ['课程项目部署流程', 'folder-learning', 3],
    ['权限校验时序', 'folder-architecture', 4],
    ['文档分享流程', 'folder-product', 5],
    ['发布审批流', 'folder-product', 7],
    ['客户入驻流程', 'folder-learning', 8],
    ['API 网关部署', 'folder-architecture', 9],
    ['数据库迁移流程', 'folder-product', 10],
    ['状态机设计规范', 'folder-learning', 11],
    ['订单退款流程', 'folder-product', 12],
    ['缓存失效策略', 'folder-architecture', 13],
    ['项目周报结构', 'folder-learning', 14],
    ['CI 流水线', 'folder-architecture', 15],
    ['权限模型总览', 'folder-product', 16],
    ['文件归档流程', 'folder-learning', 17],
    ['表单校验流程', 'folder-product', 18],
    ['批量导出流程', 'folder-learning', 19]
  ] as const;
  const sharedSeeds = [
    ['数据分析平台架构', 'user-chen', 'folder-architecture', 'Edit', 2],
    ['搜索索引设计', 'user-chen', 'folder-architecture', 'Edit', 6],
    ['版本发布流程', 'user-zhou', 'folder-product', 'View', 20],
    ['客服工单状态机', 'user-zhou', 'folder-learning', 'View', 21]
  ] as const;
  const diagrams: MockDiagram[] = [
    ...ownedSeeds.map(([title, folderId, hoursAgo], index) =>
      createDiagramRecord({
        id: `diagram-owned-${index + 1}`,
        ownerId: user.id,
        folderId,
        title,
        access: 'Owner',
        hoursAgo,
        now
      })
    ),
    ...sharedSeeds.map(([title, ownerId, folderId, access, hoursAgo], index) =>
      createDiagramRecord({
        id: `diagram-shared-${index + 1}`,
        ownerId,
        folderId,
        title,
        access,
        hoursAgo,
        now
      })
    )
  ];

  return {
    version: MOCK_SCHEMA_VERSION,
    users: [user, ...otherUsers],
    folders,
    diagrams
  };
}

function createFolderRecord(
  id: string,
  ownerId: string,
  name: string,
  now: Date
): MockFolder {
  const timestamp = now.toISOString();
  return {
    id,
    ownerId,
    name,
    createdAt: timestamp,
    updatedAt: timestamp
  };
}

function createDiagramRecord(input: {
  id: string;
  ownerId: string;
  folderId: string | null;
  title: string;
  access: DiagramAccess;
  hoursAgo: number;
  now: Date;
}): MockDiagram {
  const effectiveHoursAgo =
    input.hoursAgo < 6 ? input.hoursAgo : 24 + input.hoursAgo;
  const updatedAt = new Date(
    input.now.getTime() - effectiveHoursAgo * 60 * 60 * 1000
  );
  const createdAt = new Date(updatedAt.getTime() - 7 * 24 * 60 * 60 * 1000);
  const content = createInitialDiagramXml(input.title);

  return {
    id: input.id,
    ownerId: input.ownerId,
    folderId: input.folderId,
    title: input.title,
    status: 'Active',
    access: input.access,
    sizeBytes: byteLength(content),
    currentVersionNo: 1,
    createdAt: createdAt.toISOString(),
    updatedAt: updatedAt.toISOString(),
    deletedAt: null,
    purgeAt: null,
    content,
    versions: [
      createVersionRecord(
        1,
        content,
        input.ownerId,
        updatedAt.toISOString(),
        null
      )
    ]
  };
}

function createVersionRecord(
  versionNo: number,
  content: string,
  createdBy: string,
  createdAt: string,
  sourceVersionNo: number | null
): MockDiagramVersion {
  return {
    versionNo,
    content,
    sizeBytes: byteLength(content),
    createdBy,
    createdAt,
    sourceVersionNo
  };
}

function createInitialDiagramXml(title: string): string {
  return `<mxfile host="FlowPact">
  <diagram id="flowpact-${escapeXmlAttribute(title)}" name="Page-1">
    <mxGraphModel dx="1200" dy="800" grid="1" gridSize="10" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" pageWidth="1169" pageHeight="827" math="0" shadow="0">
      <root>
        <mxCell id="0" />
        <mxCell id="1" parent="0" />
        <mxCell id="2" value="${escapeXmlAttribute(title)}" style="rounded=1;whiteSpace=wrap;html=1;fillColor=#eaf0ff;strokeColor=#1f5eff;fontColor=#172033;" vertex="1" parent="1">
          <mxGeometry x="120" y="120" width="220" height="76" as="geometry" />
        </mxCell>
      </root>
    </mxGraphModel>
  </diagram>
</mxfile>`;
}

function escapeXmlAttribute(value: string): string {
  return value
    .replaceAll('&', '&amp;')
    .replaceAll('"', '&quot;')
    .replaceAll('<', '&lt;')
    .replaceAll('>', '&gt;');
}

function byteLength(value: string): number {
  return new TextEncoder().encode(value).byteLength;
}

function createId(prefix: string): string {
  return `${prefix}-${Date.now()}-${Math.random().toString(36).slice(2, 8)}`;
}

function waitForMockLatency(milliseconds = 140): Promise<void> {
  return new Promise((resolve) => window.setTimeout(resolve, milliseconds));
}

function readStoredValue(key: string): string | null {
  try {
    return window.localStorage.getItem(key);
  } catch {
    return null;
  }
}

function writeStoredValue(key: string, value: string) {
  try {
    window.localStorage.setItem(key, value);
  } catch {
    // The in-memory copy remains usable when storage is unavailable.
  }
}

function removeStoredValue(key: string) {
  try {
    window.localStorage.removeItem(key);
  } catch {
    // Ignore unavailable storage.
  }
}

function isStorageAvailable(): boolean {
  if (storageAvailability !== null) {
    return storageAvailability;
  }

  try {
    const probeKey = 'flowpact.mock.storage-probe';
    window.localStorage.setItem(probeKey, '1');
    window.localStorage.removeItem(probeKey);
    storageAvailability = true;
  } catch {
    storageAvailability = false;
  }

  return storageAvailability;
}
