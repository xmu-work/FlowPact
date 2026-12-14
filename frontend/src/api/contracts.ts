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
  getDiagram(id: string): Promise<DiagramDetail>;
  getDiagramContent(id: string): Promise<DiagramContent>;
  createDiagram(request: CreateDiagramRequest): Promise<DiagramDetail>;
  updateDiagram(id: string, request: UpdateDiagramRequest): Promise<DiagramDetail>;
  copyDiagram(id: string): Promise<DiagramDetail>;
  deleteDiagram(id: string): Promise<void>;
  importDiagram(request: ImportDiagramRequest): Promise<DiagramDetail>;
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

  listFolders(): Promise<FolderSummary[]>;
  createFolder(request: CreateFolderRequest): Promise<FolderSummary>;
  updateFolder(id: string, request: UpdateFolderRequest): Promise<FolderSummary>;
  deleteFolder(id: string): Promise<void>;

  listRecycleBin(): Promise<DiagramSummary[]>;
  restoreDiagram(id: string): Promise<DiagramDetail>;
  purgeDiagram(id: string, request: PurgeDiagramRequest): Promise<void>;

  resetMockData(): Promise<void>;
}
