export const ROLE_CODES = ['Guest', 'User', 'Admin'] as const;

export const PERMISSION_CODES = [
  'diagram.view_shared',
  'diagram.create',
  'diagram.edit_own',
  'diagram.delete_own',
  'diagram.share',
  'diagram.transfer',
  'diagram.restore',
  'diagram.edit_shared',
  'admin.user_manage',
  'admin.metadata_view',
  'admin.log_view'
] as const;

export type RoleCode = (typeof ROLE_CODES)[number];
export type PermissionCode = (typeof PERMISSION_CODES)[number];
export type DiagramAccess = 'Owner' | 'Edit' | 'View';
export type DiagramStatus = 'Active' | 'RecycleBin';
export type DiagramScope = 'owned' | 'shared' | 'all';
export type DiagramSort = 'updated_desc' | 'created_desc' | 'title_asc';
export type CollaboratorPermission = 'View' | 'Edit';
export type ShareLinkStatus = 'Active' | 'Expired' | 'Revoked';
export type AccountRole = 'User' | 'Admin';
export type UserStatus = 'Active' | 'Disabled';

export interface UserSession {
  userId: string;
  username: string;
  displayName: string;
  role: RoleCode;
  permissions: PermissionCode[];
}

export interface FolderSummary {
  id: string;
  name: string;
  diagramCount: number;
  createdAt: string;
  updatedAt: string;
}

export interface DiagramSummary {
  id: string;
  title: string;
  ownerId: string;
  ownerName: string;
  folderId: string | null;
  folderName: string | null;
  access: DiagramAccess;
  status: DiagramStatus;
  sizeBytes: number;
  currentVersionNo: number;
  createdAt: string;
  updatedAt: string;
  deletedAt: string | null;
  purgeAt: string | null;
}

export interface DiagramDetail extends DiagramSummary {
  readOnly: boolean;
  canDelete: boolean;
  canRename: boolean;
  canMove: boolean;
  canCopy: boolean;
  canShare: boolean;
  canExport: boolean;
}

export interface DiagramContent {
  diagramId: string;
  content: string;
  currentVersionNo: number;
  updatedAt: string;
}

export interface DiagramVersionSummary {
  versionNo: number;
  sizeBytes: number;
  createdBy: string;
  createdByName: string;
  createdAt: string;
  sourceVersionNo: number | null;
  isCurrent: boolean;
}

export interface DiagramVersionPreview {
  diagramId: string;
  versionNo: number;
  content: string;
  sizeBytes: number;
  createdAt: string;
}

export interface ShareLinkCreated {
  id: string;
  token: string;
  expiresAt: string | null;
  createdAt: string;
}

export interface ShareLinkSummary {
  id: string;
  status: ShareLinkStatus;
  expiresAt: string | null;
  revokedAt: string | null;
  accessCount: number;
  createdAt: string;
}

export interface CollaboratorSummary {
  userId: string;
  username: string;
  displayName: string;
  permission: CollaboratorPermission;
  updatedAt: string;
}

export interface DiagramSharing {
  links: ShareLinkSummary[];
  collaborators: CollaboratorSummary[];
}

export interface SharedDiagram {
  title: string;
  ownerName: string;
  content: string;
  currentVersionNo: number;
  updatedAt: string;
}

export interface CreateShareLinkRequest {
  expiresAt: string | null;
}

export interface AddCollaboratorRequest {
  username: string;
  permission: CollaboratorPermission;
}

export interface UpdateCollaboratorRequest {
  permission: CollaboratorPermission;
}

export interface TransferOwnershipRequest {
  newOwnerUsername: string;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
}

export interface ManagedUser {
  id: string;
  username: string;
  displayName: string;
  role: AccountRole;
  status: UserStatus;
  createdAt: string;
  updatedAt: string;
}

export interface ManagedUserListQuery {
  search?: string;
  role?: '' | 'Guest' | AccountRole;
  status?: '' | UserStatus;
  page?: number;
  pageSize?: number;
}

export interface CreateAdminUserRequest {
  username: string;
  displayName: string;
  password: string;
  role: AccountRole;
}

export interface ResetAdminUserPasswordRequest {
  newPassword: string;
}

export interface RoleSummary {
  code: 'Guest' | 'User' | 'Admin';
  name: string;
  permissions: PermissionCode[];
}

export interface UpdateRolePermissionsRequest {
  permissions: PermissionCode[];
}

export interface AuditLogEntry {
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

export interface AuditLogQuery {
  actor?: string;
  objectType?: string;
  objectId?: string;
  action?: string;
  search?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export interface AdminDiagramMetadata {
  id: string;
  title: string;
  ownerId: string;
  ownerName: string;
  sizeBytes: number;
  status: DiagramStatus;
  createdAt: string;
  updatedAt: string;
}

export interface DiagramListQuery {
  scope?: DiagramScope;
  search?: string;
  /** Folder identifier; "root" selects diagrams without a folder. */
  folderId?: string;
  createdFrom?: string;
  createdTo?: string;
  sort?: DiagramSort;
  page?: number;
  pageSize?: number;
}

export interface PagedResult<T> {
  items: T[];
  page: number;
  pageSize: number;
  total: number;
}

export interface WorkspaceSummary {
  ownedCount: number;
  sharedCount: number;
  updatedTodayCount: number;
  lastUpdatedAt: string | null;
}

export interface LoginRequest {
  username: string;
  password: string;
}

export interface CreateDiagramRequest {
  title: string;
  folderId: string | null;
}

export interface UpdateDiagramRequest {
  title?: string;
  folderId?: string | null;
}

export interface SaveDiagramContentRequest {
  content: string;
  baseVersionNo: number;
}

export interface ImportDiagramRequest {
  fileName: string;
  content: string;
  folderId: string | null;
}

export interface CreateFolderRequest {
  name: string;
}

export interface UpdateFolderRequest {
  name: string;
}

export interface PurgeDiagramRequest {
  confirmation: string;
}

export interface ApiErrorDetails {
  currentVersionNo?: number;
  fieldErrors?: Record<string, string[]>;
}

export class ApiError extends Error {
  constructor(
    public readonly status: number,
    public readonly code: string,
    message: string,
    public readonly details: ApiErrorDetails = {}
  ) {
    super(message);
    this.name = 'ApiError';
  }
}

export interface FlowPactApi {
  login(request: LoginRequest): Promise<UserSession>;
  logout(): Promise<void>;
  getCurrentUser(): Promise<UserSession>;
  getWorkspaceSummary(): Promise<WorkspaceSummary>;

  listDiagrams(query?: DiagramListQuery): Promise<PagedResult<DiagramSummary>>;
  searchDiagrams(
    query?: DiagramListQuery
  ): Promise<PagedResult<DiagramSummary>>;
  getDiagram(id: string): Promise<DiagramDetail>;
  getDiagramContent(id: string): Promise<DiagramContent>;
  createDiagram(request: CreateDiagramRequest): Promise<DiagramDetail>;
  updateDiagram(id: string, request: UpdateDiagramRequest): Promise<DiagramDetail>;
  copyDiagram(id: string): Promise<DiagramDetail>;
  deleteDiagram(id: string): Promise<void>;
  importDiagram(request: ImportDiagramRequest): Promise<DiagramDetail>;
  exportDiagramDrawio(id: string): Promise<string>;
  saveDiagramContent(
    id: string,
    request: SaveDiagramContentRequest
  ): Promise<DiagramContent>;
  listDiagramVersions(id: string): Promise<DiagramVersionSummary[]>;
  previewDiagramVersion(
    id: string,
    versionNo: number
  ): Promise<DiagramVersionPreview>;
  restoreDiagramVersion(
    id: string,
    versionNo: number
  ): Promise<DiagramContent>;

  createShareLink(
    id: string,
    request: CreateShareLinkRequest
  ): Promise<ShareLinkCreated>;
  revokeShareLink(id: string, linkId: string): Promise<void>;
  getDiagramSharing(id: string): Promise<DiagramSharing>;
  getSharedDiagram(token: string): Promise<SharedDiagram>;

  listDiagramCollaborators(id: string): Promise<CollaboratorSummary[]>;
  addDiagramCollaborator(
    id: string,
    request: AddCollaboratorRequest
  ): Promise<CollaboratorSummary>;
  updateDiagramCollaborator(
    id: string,
    userId: string,
    request: UpdateCollaboratorRequest
  ): Promise<CollaboratorSummary>;
  removeDiagramCollaborator(id: string, userId: string): Promise<void>;
  transferDiagramOwnership(
    id: string,
    request: TransferOwnershipRequest
  ): Promise<DiagramDetail>;

  changePassword(request: ChangePasswordRequest): Promise<void>;

  listAdminUsers(
    query?: ManagedUserListQuery
  ): Promise<PagedResult<ManagedUser>>;
  getAdminUser(id: string): Promise<ManagedUser>;
  createAdminUser(request: CreateAdminUserRequest): Promise<ManagedUser>;
  updateAdminUserStatus(id: string, status: UserStatus): Promise<void>;
  resetAdminUserPassword(
    id: string,
    request: ResetAdminUserPasswordRequest
  ): Promise<void>;
  assignAdminUserRole(
    id: string,
    request: { role: AccountRole }
  ): Promise<ManagedUser>;
  listAdminRoles(): Promise<RoleSummary[]>;
  updateRolePermissions(
    roleCode: RoleSummary['code'],
    request: UpdateRolePermissionsRequest
  ): Promise<RoleSummary>;
  listAuditLogs(query?: AuditLogQuery): Promise<PagedResult<AuditLogEntry>>;
  listAdminDiagrams(query?: {
    search?: string;
    page?: number;
    pageSize?: number;
  }): Promise<PagedResult<AdminDiagramMetadata>>;

  listFolders(): Promise<FolderSummary[]>;
  createFolder(request: CreateFolderRequest): Promise<FolderSummary>;
  updateFolder(id: string, request: UpdateFolderRequest): Promise<FolderSummary>;
  deleteFolder(id: string): Promise<void>;

  listRecycleBin(): Promise<DiagramSummary[]>;
  restoreDiagram(id: string): Promise<DiagramDetail>;
  purgeDiagram(id: string, request: PurgeDiagramRequest): Promise<void>;

  resetMockData(): Promise<void>;
}
