import {
  ApiError,
  type CreateDiagramRequest,
  type CreateFolderRequest,
  type CreateShareLinkRequest,
  type AddCollaboratorRequest,
  type AccountRole,
  type AdminDiagramMetadata,
  type AuditLogEntry,
  type AuditLogQuery,
  type ChangePasswordRequest,
  type CreateAdminUserRequest,
  type DiagramAccess,
  type DiagramContent,
  type DiagramDetail,
  type DiagramListQuery,
  type DiagramStatus,
  type DiagramSummary,
  type DiagramSharing,
  type CollaboratorPermission,
  type CollaboratorSummary,
  type DiagramVersionPreview,
  type DiagramVersionSummary,
  type FlowPactApi,
  type FolderSummary,
  type ImportDiagramRequest,
  type LoginRequest,
  type ManagedUser,
  type ManagedUserListQuery,
  type PagedResult,
  type PermissionCode,
  type PurgeDiagramRequest,
  type SaveDiagramContentRequest,
  type ShareLinkCreated,
  type ShareLinkStatus,
  type SharedDiagram,
  type TransferOwnershipRequest,
  type RoleSummary,
  type UpdateRolePermissionsRequest,
  type UpdateDiagramRequest,
  type UpdateFolderRequest,
  type UpdateCollaboratorRequest,
  type UserSession,
  type UserStatus,
  type WorkspaceSummary
} from './contracts';

const MOCK_DATABASE_KEY = 'flowpact.mock.database.v1';
const MOCK_SESSION_KEY = 'flowpact.mock.session.v1';
const MOCK_SCHEMA_VERSION = 4;
const MAX_CONTENT_BYTES = 5 * 1024 * 1024;

interface MockUser {
  id: string;
  username: string;
  displayName: string;
  password: string;
  role: 'User' | 'Admin';
  status: UserStatus;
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
  collaborators: MockCollaborator[];
  shareLinks: MockShareLink[];
}

interface MockDiagramVersion {
  versionNo: number;
  content: string;
  sizeBytes: number;
  createdBy: string;
  createdAt: string;
  sourceVersionNo: number | null;
}

interface MockCollaborator {
  userId: string;
  permission: CollaboratorPermission;
  updatedAt: string;
}

interface MockShareLink {
  id: string;
  tokenHash: string;
  expiresAt: string | null;
  revokedAt: string | null;
  accessCount: number;
  createdAt: string;
}

interface MockDatabase {
  version: number;
  users: MockUser[];
  folders: MockFolder[];
  diagrams: MockDiagram[];
  rolePermissions: Record<'Guest' | 'User' | 'Admin', PermissionCode[]>;
  auditLogs: MockAuditLog[];
}

interface MockAuditLog {
  id: string;
  actorUserId: string | null;
  actorUsername: string | null;
  actorDisplayName: string | null;
  action: string;
  objectType: string;
  objectId: string | null;
  detail: string | null;
  createdAt: string;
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
const GUEST_PERMISSIONS: PermissionCode[] = ['diagram.view_shared'];
const ADMIN_PERMISSIONS: PermissionCode[] = [
  'diagram.create',
  'diagram.edit_own',
  'diagram.delete_own',
  'admin.user_manage',
  'admin.metadata_view',
  'admin.log_view'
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
        candidate.password === request.password &&
        candidate.status === 'Active'
    );

    if (user === undefined) {
      throw new ApiError(401, 'INVALID_CREDENTIALS', '账号或密码不正确');
    }

    const session = toSession(user);
    saveMockSession(user.id);
    appendMockAudit(database, user.id, 'auth.login', 'User', user.id, {
      username: user.username
    });
    saveDatabase(database);
    return session;
  }

  async logout(): Promise<void> {
    await waitForMockLatency(80);
    const userId = loadMockSession();
    if (userId === null) {
      throw new ApiError(401, 'AUTH_REQUIRED', '当前没有可撤销的登录会话');
    }
    const database = loadDatabase();
    const user = database.users.find((candidate) => candidate.id === userId);
    if (user !== undefined) {
      appendMockAudit(database, user.id, 'auth.logout', 'User', user.id);
      saveDatabase(database);
    }
    saveMockSession(null);
  }

  async getCurrentUser(): Promise<UserSession> {
    await waitForMockLatency(80);
    const database = loadDatabase();
    const userId = loadMockSession();
    const user = database.users.find((candidate) => candidate.id === userId);

    if (user === undefined || user.status !== 'Active') {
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

  searchDiagrams(
    query: DiagramListQuery = {}
  ): Promise<PagedResult<DiagramSummary>> {
    return this.listDiagrams(query);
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
      versions: [createVersionRecord(1, content, user.id, now, null)],
      collaborators: [],
      shareLinks: []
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
      versions: [createVersionRecord(1, source.content, user.id, now, null)],
      collaborators: [],
      shareLinks: []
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

  async exportDiagramDrawio(id: string): Promise<string> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    if (diagram.ownerId !== user.id && diagram.access !== 'Edit') {
      throw new ApiError(403, 'PERMISSION_DENIED', '没有导出此图的权限');
    }
    return diagram.content;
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

  async createShareLink(
    id: string,
    request: CreateShareLinkRequest
  ): Promise<ShareLinkCreated> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    const expiresAt = request.expiresAt;
    if (expiresAt !== null && new Date(expiresAt).getTime() <= Date.now()) {
      throw new ApiError(400, 'VALIDATION_FAILED', '分享链接有效期必须晚于当前时间');
    }

    const now = new Date().toISOString();
    const token = `guest-${createId('share')}-${Math.random()
      .toString(36)
      .slice(2)}`;
    const link: MockShareLink = {
      id: createId('share-link'),
      tokenHash: mockTokenHash(token),
      expiresAt,
      revokedAt: null,
      accessCount: 0,
      createdAt: now
    };
    diagram.shareLinks.unshift(link);
    saveDatabase(database);
    return {
      id: link.id,
      token,
      expiresAt: link.expiresAt,
      createdAt: link.createdAt
    };
  }

  async revokeShareLink(id: string, linkId: string): Promise<void> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    const link = diagram.shareLinks.find((candidate) => candidate.id === linkId);
    if (link === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '分享链接不存在');
    }

    link.revokedAt ??= new Date().toISOString();
    saveDatabase(database);
  }

  async getDiagramSharing(id: string): Promise<DiagramSharing> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    return {
      links: diagram.shareLinks.map((link) => ({
        id: link.id,
        status: mockShareStatus(link),
        expiresAt: link.expiresAt,
        revokedAt: link.revokedAt,
        accessCount: link.accessCount,
        createdAt: link.createdAt
      })),
      collaborators: diagram.collaborators.map((collaborator) =>
        toMockCollaboratorSummary(database, collaborator)
      )
    };
  }

  async getSharedDiagram(token: string): Promise<SharedDiagram> {
    await waitForMockLatency();
    const database = loadDatabase();
    const tokenHash = mockTokenHash(token);
    const diagram = database.diagrams.find((candidate) =>
      candidate.shareLinks.some((link) => link.tokenHash === tokenHash)
    );
    const link = diagram?.shareLinks.find(
      (candidate) => candidate.tokenHash === tokenHash
    );
    if (diagram === undefined || link === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '分享链接不存在');
    }

    if (
      mockShareStatus(link) !== 'Active' ||
      diagram.status !== 'Active'
    ) {
      throw new ApiError(
        410,
        'SHARE_LINK_INACTIVE',
        '分享链接已过期或已撤销'
      );
    }

    link.accessCount += 1;
    saveDatabase(database);
    const owner = database.users.find((candidate) => candidate.id === diagram.ownerId);
    return {
      title: diagram.title,
      ownerName: owner?.displayName ?? '未知用户',
      content: diagram.content,
      currentVersionNo: diagram.currentVersionNo,
      updatedAt: diagram.updatedAt
    };
  }

  async listDiagramCollaborators(id: string): Promise<CollaboratorSummary[]> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    return diagram.collaborators.map((collaborator) =>
      toMockCollaboratorSummary(database, collaborator)
    );
  }

  async addDiagramCollaborator(
    id: string,
    request: AddCollaboratorRequest
  ): Promise<CollaboratorSummary> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    const target = database.users.find(
      (candidate) =>
        candidate.username === request.username.trim().toLowerCase()
    );
    if (
      target === undefined ||
      target.role !== 'User' ||
      target.id === diagram.ownerId ||
      diagram.collaborators.some((item) => item.userId === target.id)
    ) {
      throw new ApiError(400, 'VALIDATION_FAILED', '只能添加有效普通用户为协作者');
    }

    const collaborator: MockCollaborator = {
      userId: target.id,
      permission: request.permission,
      updatedAt: new Date().toISOString()
    };
    diagram.collaborators.push(collaborator);
    saveDatabase(database);
    return toMockCollaboratorSummary(database, collaborator);
  }

  async updateDiagramCollaborator(
    id: string,
    userId: string,
    request: UpdateCollaboratorRequest
  ): Promise<CollaboratorSummary> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    const collaborator = diagram.collaborators.find(
      (item) => item.userId === userId
    );
    if (collaborator === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '协作者不存在');
    }

    collaborator.permission = request.permission;
    collaborator.updatedAt = new Date().toISOString();
    saveDatabase(database);
    return toMockCollaboratorSummary(database, collaborator);
  }

  async removeDiagramCollaborator(
    id: string,
    userId: string
  ): Promise<void> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    const exists = diagram.collaborators.some((item) => item.userId === userId);
    if (!exists) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '协作者不存在');
    }

    diagram.collaborators = diagram.collaborators.filter(
      (item) => item.userId !== userId
    );
    saveDatabase(database);
  }

  async transferDiagramOwnership(
    id: string,
    request: TransferOwnershipRequest
  ): Promise<DiagramDetail> {
    const { user, database } = await getAuthenticatedState();
    const diagram = getActiveDiagram(database, id, user.id);
    requireOwner(diagram, user.id);
    const target = database.users.find(
      (candidate) =>
        candidate.username === request.newOwnerUsername.trim().toLowerCase()
    );
    if (
      target === undefined ||
      target.role !== 'User' ||
      target.id === diagram.ownerId
    ) {
      throw new ApiError(400, 'VALIDATION_FAILED', '只能转交给有效普通用户');
    }

    const now = new Date().toISOString();
    diagram.collaborators = diagram.collaborators.filter(
      (item) => item.userId !== target.id
    );
    const oldOwnerCollaborator = diagram.collaborators.find(
      (item) => item.userId === user.id
    );
    if (oldOwnerCollaborator === undefined) {
      diagram.collaborators.push({
        userId: user.id,
        permission: 'Edit',
        updatedAt: now
      });
    } else {
      oldOwnerCollaborator.permission = 'Edit';
      oldOwnerCollaborator.updatedAt = now;
    }

    diagram.ownerId = target.id;
    diagram.folderId = null;
    diagram.access = 'Edit';
    diagram.updatedAt = now;
    saveDatabase(database);
    return toDetail(diagram, user.id, database);
  }

  async changePassword(request: ChangePasswordRequest): Promise<void> {
    const { user, database } = await getAuthenticatedState();
    if (request.currentPassword !== user.password) {
      throw new ApiError(400, 'VALIDATION_FAILED', '当前密码不正确');
    }
    if (
      request.newPassword.length < 8 ||
      request.newPassword.length > 128 ||
      request.newPassword === request.currentPassword
    ) {
      throw new ApiError(400, 'VALIDATION_FAILED', '新密码不符合安全要求');
    }

    user.password = request.newPassword;
    appendMockAudit(database, user.id, 'auth.password.change', 'User', user.id);
    saveDatabase(database);
  }

  async listAdminUsers(
    query: ManagedUserListQuery = {}
  ): Promise<PagedResult<ManagedUser>> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const search = query.search?.trim().toLowerCase() ?? '';
    const page = query.page ?? 1;
    const pageSize = query.pageSize ?? 20;
    let users = database.users.filter(
      (candidate) =>
        (!search ||
          candidate.username.toLowerCase().includes(search) ||
          candidate.displayName.toLowerCase().includes(search)) &&
        (!query.role || candidate.role === query.role) &&
        (!query.status || candidate.status === query.status)
    );
    users = [...users].sort((left, right) =>
      left.username.localeCompare(right.username)
    );
    return {
      items: users
        .slice((page - 1) * pageSize, page * pageSize)
        .map(toManagedUser),
      page,
      pageSize,
      total: users.length
    };
  }

  async getAdminUser(id: string): Promise<ManagedUser> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const target = database.users.find((candidate) => candidate.id === id);
    if (target === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '用户不存在');
    }
    return toManagedUser(target);
  }

  async createAdminUser(
    request: CreateAdminUserRequest
  ): Promise<ManagedUser> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const username = request.username.trim().toLowerCase();
    if (
      !/^[a-z0-9._-]{3,64}$/.test(username) ||
      database.users.some((candidate) => candidate.username === username)
    ) {
      throw new ApiError(
        400,
        'VALIDATION_FAILED',
        '用户名无效或已存在'
      );
    }
    if (request.password.length < 8) {
      throw new ApiError(400, 'VALIDATION_FAILED', '密码至少 8 个字符');
    }
    if (!['User', 'Admin'].includes(request.role)) {
      throw new ApiError(400, 'VALIDATION_FAILED', '账号角色无效');
    }

    const now = new Date().toISOString();
    const created: MockUser = {
      id: createId('user'),
      username,
      displayName: request.displayName.trim(),
      password: request.password,
      role: request.role as AccountRole,
      status: 'Active',
      permissions: [...database.rolePermissions[request.role as AccountRole]]
    };
    database.users.push(created);
    appendMockAudit(database, user.id, 'user.create', 'User', created.id, {
      username: created.username,
      role: created.role
    });
    saveDatabase(database);
    return toManagedUser(created);
  }

  async updateAdminUserStatus(
    id: string,
    status: UserStatus
  ): Promise<void> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const target = database.users.find((candidate) => candidate.id === id);
    if (target === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '用户不存在');
    }
    if (
      target.role === 'Admin' &&
      target.status === 'Active' &&
      status === 'Disabled' &&
      database.users.filter(
        (candidate) =>
          candidate.role === 'Admin' && candidate.status === 'Active'
      ).length <= 1
    ) {
      throw new ApiError(400, 'VALIDATION_FAILED', '不能停用最后一个管理员');
    }
    target.status = status;
    appendMockAudit(
      database,
      user.id,
      'user.status.update',
      'User',
      target.id,
      { status }
    );
    saveDatabase(database);
  }

  async resetAdminUserPassword(
    id: string,
    request: { newPassword: string }
  ): Promise<void> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const target = database.users.find((candidate) => candidate.id === id);
    if (target === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '用户不存在');
    }
    if (request.newPassword.length < 8 || request.newPassword.length > 128) {
      throw new ApiError(400, 'VALIDATION_FAILED', '密码长度不符合要求');
    }
    target.password = request.newPassword;
    appendMockAudit(
      database,
      user.id,
      'user.password.reset',
      'User',
      target.id
    );
    saveDatabase(database);
  }

  async assignAdminUserRole(
    id: string,
    request: { role: AccountRole }
  ): Promise<ManagedUser> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const target = database.users.find((candidate) => candidate.id === id);
    if (target === undefined) {
      throw new ApiError(404, 'RESOURCE_NOT_FOUND', '用户不存在');
    }
    if (!['User', 'Admin'].includes(request.role)) {
      throw new ApiError(400, 'VALIDATION_FAILED', '账号角色无效');
    }
    if (
      target.role === 'Admin' &&
      request.role !== 'Admin' &&
      database.users.filter(
        (candidate) =>
          candidate.role === 'Admin' && candidate.status === 'Active'
      ).length <= 1
    ) {
      throw new ApiError(400, 'VALIDATION_FAILED', '不能降级最后一个管理员');
    }
    target.role = request.role;
    target.permissions = [...database.rolePermissions[request.role]];
    appendMockAudit(database, user.id, 'user.role.update', 'User', target.id, {
      to: request.role
    });
    saveDatabase(database);
    return toManagedUser(target);
  }

  async listAdminRoles(): Promise<RoleSummary[]> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    return (['Guest', 'User', 'Admin'] as const).map((code) => ({
      code,
      name: code === 'Guest' ? '访客' : code === 'User' ? '注册用户' : '系统管理员',
      permissions: [...database.rolePermissions[code]]
    }));
  }

  async updateRolePermissions(
    roleCode: RoleSummary['code'],
    request: UpdateRolePermissionsRequest
  ): Promise<RoleSummary> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const baselines: Record<RoleSummary['code'], PermissionCode[]> = {
      Guest: GUEST_PERMISSIONS,
      User: USER_PERMISSIONS,
      Admin: ADMIN_PERMISSIONS
    };
    if (
      !baselines[roleCode] ||
      request.permissions.some(
        (permission) => !baselines[roleCode].includes(permission)
      )
    ) {
      throw new ApiError(
        400,
        'VALIDATION_FAILED',
        '权限矩阵留空格为需求约束，不能授予该权限'
      );
    }
    const permissions = [...new Set(request.permissions)];
    database.rolePermissions[roleCode] = permissions;
    for (const account of database.users.filter(
      (candidate) => candidate.role === roleCode
    )) {
      account.permissions = [...permissions];
    }
    appendMockAudit(
      database,
      user.id,
      'role.permissions.update',
      'Role',
      roleCode,
      { permissions: permissions.join(',') }
    );
    saveDatabase(database);
    return (await this.listAdminRoles()).find((role) => role.code === roleCode)!;
  }

  async listAuditLogs(
    query: AuditLogQuery = {}
  ): Promise<PagedResult<AuditLogEntry>> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const page = query.page ?? 1;
    const pageSize = query.pageSize ?? 20;
    const search = query.search?.trim().toLowerCase() ?? '';
    const actor = query.actor?.trim().toLowerCase() ?? '';
    let logs = database.auditLogs.filter((log) => {
      const created = new Date(log.createdAt).getTime();
      return (
        (!actor ||
          log.actorUserId?.toLowerCase().includes(actor) ||
          log.actorUsername?.toLowerCase().includes(actor)) &&
        (!query.objectType || log.objectType === query.objectType) &&
        (!query.objectId || log.objectId === query.objectId) &&
        (!query.action || log.action === query.action) &&
        (!search ||
          log.action.toLowerCase().includes(search) ||
          log.objectType.toLowerCase().includes(search) ||
          log.objectId?.toLowerCase().includes(search) ||
          log.detail?.toLowerCase().includes(search)) &&
        (!query.from || created >= new Date(query.from).getTime()) &&
        (!query.to || created < new Date(query.to).getTime())
      );
    });
    logs = [...logs].sort((left, right) =>
      right.createdAt.localeCompare(left.createdAt)
    );
    return {
      items: logs.slice((page - 1) * pageSize, page * pageSize),
      page,
      pageSize,
      total: logs.length
    };
  }

  async listAdminDiagrams(query: {
    search?: string;
    page?: number;
    pageSize?: number;
  } = {}): Promise<PagedResult<AdminDiagramMetadata>> {
    const { user, database } = await getAuthenticatedState();
    requireMockAdmin(user);
    const page = query.page ?? 1;
    const pageSize = query.pageSize ?? 20;
    const search = query.search?.trim().toLowerCase() ?? '';
    const diagrams = database.diagrams
      .filter(
        (diagram) =>
          !search ||
          diagram.title.toLowerCase().includes(search) ||
          database.users
            .find((candidate) => candidate.id === diagram.ownerId)
            ?.displayName.toLowerCase()
            .includes(search)
      )
      .sort((left, right) => right.updatedAt.localeCompare(left.updatedAt));
    return {
      items: diagrams
        .slice((page - 1) * pageSize, page * pageSize)
        .map((diagram) => ({
          id: diagram.id,
          title: diagram.title,
          ownerId: diagram.ownerId,
          ownerName:
            database.users.find((candidate) => candidate.id === diagram.ownerId)
              ?.displayName ?? '未知用户',
          sizeBytes: diagram.sizeBytes,
          status: diagram.status,
          createdAt: diagram.createdAt,
          updatedAt: diagram.updatedAt
        })),
      page,
      pageSize,
      total: diagrams.length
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

  if (user === undefined || user.status !== 'Active') {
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
    canCopy: true,
    canShare: isOwner,
    canExport: isOwner || diagram.access === 'Edit'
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
    status: 'Active',
    permissions: USER_PERMISSIONS
  };
  const otherUsers: MockUser[] = [
    {
      id: 'user-chen',
      username: 'chen',
      displayName: '陈墨',
      password: 'mock-only',
      role: 'User',
      status: 'Active',
      permissions: USER_PERMISSIONS
    },
    {
      id: 'user-zhou',
      username: 'zhou',
      displayName: '周宁',
      password: 'mock-only',
      role: 'User',
      status: 'Active',
      permissions: USER_PERMISSIONS
    },
    {
      id: 'user-admin',
      username: 'admin',
      displayName: '系统管理员',
      password: 'admin123',
      role: 'Admin',
      status: 'Active',
      permissions: ADMIN_PERMISSIONS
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
    diagrams,
    rolePermissions: {
      Guest: [...GUEST_PERMISSIONS],
      User: [...USER_PERMISSIONS],
      Admin: [...ADMIN_PERMISSIONS]
    },
    auditLogs: [
      createMockAuditLog(
        'user-lin',
        user.displayName,
        'diagram.create',
        'Diagram',
        'diagram-owned-1',
        { title: '订单支付流程', sizeBytes: byteLength(diagrams[0].content) },
        now
      )
    ]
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
    ],
    collaborators: [],
    shareLinks: []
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

function appendMockAudit(
  database: MockDatabase,
  actorUserId: string | null,
  action: string,
  objectType: string,
  objectId: string | null,
  detail?: Record<string, unknown>
) {
  const actor = database.users.find((user) => user.id === actorUserId);
  database.auditLogs.unshift({
    id: createId('audit'),
    actorUserId,
    actorUsername: actor?.username ?? null,
    actorDisplayName: actor?.displayName ?? null,
    action,
    objectType,
    objectId,
    detail: serializeSafeMockDetail(detail),
    createdAt: new Date().toISOString()
  });
}

function createMockAuditLog(
  actorUserId: string,
  actorDisplayName: string,
  action: string,
  objectType: string,
  objectId: string,
  detail: Record<string, unknown>,
  now: Date
): MockAuditLog {
  return {
    id: createId('audit'),
    actorUserId,
    actorUsername: 'user',
    actorDisplayName,
    action,
    objectType,
    objectId,
    detail: serializeSafeMockDetail(detail),
    createdAt: now.toISOString()
  };
}

function serializeSafeMockDetail(
  detail: Record<string, unknown> | undefined
): string | null {
  if (detail === undefined) {
    return null;
  }
  const safe = Object.fromEntries(
    Object.entries(detail).filter(
      ([key]) =>
        !['password', 'token', 'xml', 'content'].some((fragment) =>
          key.toLowerCase().includes(fragment)
        )
    )
  );
  return JSON.stringify(safe);
}

function requireMockAdmin(user: MockUser) {
  if (user.role !== 'Admin') {
    throw new ApiError(403, 'PERMISSION_DENIED', '无权执行此操作');
  }
}

function toManagedUser(user: MockUser): ManagedUser {
  return {
    id: user.id,
    username: user.username,
    displayName: user.displayName,
    role: user.role,
    status: user.status,
    createdAt: new Date().toISOString(),
    updatedAt: new Date().toISOString()
  };
}

function mockTokenHash(token: string): string {
  return `mock-token-${token.length}-${[...token].reverse().join('')}`;
}

function mockShareStatus(link: MockShareLink): ShareLinkStatus {
  if (link.revokedAt !== null) {
    return 'Revoked';
  }
  if (link.expiresAt !== null && new Date(link.expiresAt).getTime() <= Date.now()) {
    return 'Expired';
  }
  return 'Active';
}

function toMockCollaboratorSummary(
  database: MockDatabase,
  collaborator: MockCollaborator
): CollaboratorSummary {
  const user = database.users.find((candidate) => candidate.id === collaborator.userId);
  return {
    userId: collaborator.userId,
    username: user?.username ?? 'unknown',
    displayName: user?.displayName ?? '未知用户',
    permission: collaborator.permission,
    updatedAt: collaborator.updatedAt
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
