import {
  ApiError,
  type CreateDiagramRequest,
  type CreateFolderRequest,
  type CreateShareLinkRequest,
  type AddCollaboratorRequest,
  type AdminDiagramMetadata,
  type AuditLogEntry,
  type AuditLogQuery,
  type ChangePasswordRequest,
  type CreateAdminUserRequest,
  type DiagramContent,
  type DiagramDetail,
  type DiagramListQuery,
  type DiagramSummary,
  type DiagramSharing,
  type DiagramVersionPreview,
  type DiagramVersionSummary,
  type FlowPactApi,
  type FolderSummary,
  type ImportDiagramRequest,
  type LoginRequest,
  type ManagedUser,
  type ManagedUserListQuery,
  type PagedResult,
  type PurgeDiagramRequest,
  type ResetAdminUserPasswordRequest,
  type RoleSummary,
  type SaveDiagramContentRequest,
  type ShareLinkCreated,
  type CollaboratorSummary,
  type SharedDiagram,
  type TransferOwnershipRequest,
  type UpdateDiagramRequest,
  type UpdateFolderRequest,
  type UpdateCollaboratorRequest,
  type UpdateRolePermissionsRequest,
  type UserSession,
  type UserStatus,
  type WorkspaceSummary
} from './contracts';

interface ProblemDetails {
  title?: string;
  detail?: string;
  status?: number;
  code?: string;
  currentVersionNo?: number;
  errors?: Record<string, string[]>;
}

export class HttpFlowPactApi implements FlowPactApi {
  constructor(private readonly baseUrl: string) {}

  login(request: LoginRequest): Promise<UserSession> {
    return this.request('/api/auth/login', {
      method: 'POST',
      body: JSON.stringify(request)
    });
  }

  async logout(): Promise<void> {
    await this.request('/api/auth/logout', { method: 'POST' });
  }

  getCurrentUser(): Promise<UserSession> {
    return this.request('/api/auth/me');
  }

  getWorkspaceSummary(): Promise<WorkspaceSummary> {
    return this.request('/api/diagrams/summary');
  }

  listDiagrams(query: DiagramListQuery = {}): Promise<PagedResult<DiagramSummary>> {
    const parameters = new URLSearchParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '') {
        parameters.set(key, String(value));
      }
    }

    const suffix = parameters.size > 0 ? `?${parameters.toString()}` : '';
    return this.request(`/api/diagrams${suffix}`);
  }

  searchDiagrams(
    query: DiagramListQuery = {}
  ): Promise<PagedResult<DiagramSummary>> {
    return this.request(`/api/search/diagrams${this.queryString(query)}`);
  }

  getDiagram(id: string): Promise<DiagramDetail> {
    return this.request(`/api/diagrams/${encodeURIComponent(id)}`);
  }

  getDiagramContent(id: string): Promise<DiagramContent> {
    return this.request(`/api/diagrams/${encodeURIComponent(id)}/content`);
  }

  createDiagram(request: CreateDiagramRequest): Promise<DiagramDetail> {
    return this.request('/api/diagrams', {
      method: 'POST',
      body: JSON.stringify(request)
    });
  }

  updateDiagram(
    id: string,
    request: UpdateDiagramRequest
  ): Promise<DiagramDetail> {
    return this.request(`/api/diagrams/${encodeURIComponent(id)}`, {
      method: 'PATCH',
      body: JSON.stringify(request)
    });
  }

  copyDiagram(id: string): Promise<DiagramDetail> {
    return this.request(`/api/diagrams/${encodeURIComponent(id)}/copy`, {
      method: 'POST'
    });
  }

  async deleteDiagram(id: string): Promise<void> {
    await this.request(`/api/diagrams/${encodeURIComponent(id)}`, {
      method: 'DELETE'
    });
  }

  importDiagram(request: ImportDiagramRequest): Promise<DiagramDetail> {
    return this.request('/api/diagrams/import', {
      method: 'POST',
      body: JSON.stringify(request)
    });
  }

  async exportDiagramDrawio(id: string): Promise<string> {
    const response = await fetch(
      `${this.baseUrl.replace(/\/+$/, '')}/api/diagrams/${encodeURIComponent(id)}/export/drawio`,
      {
        credentials: 'include',
        headers: { Accept: 'application/vnd.jgraph.mxfile' }
      }
    );
    if (!response.ok) {
      let problem: ProblemDetails = {};
      try {
        problem = (await response.json()) as ProblemDetails;
      } catch {
        // Stable fallback below.
      }
      throw new ApiError(
        response.status,
        problem.code ?? 'REQUEST_FAILED',
        problem.detail ?? problem.title ?? '导出失败，请稍后重试',
        {
          currentVersionNo: problem.currentVersionNo,
          fieldErrors: problem.errors
        }
      );
    }
    return response.text();
  }

  saveDiagramContent(
    id: string,
    request: SaveDiagramContentRequest
  ): Promise<DiagramContent> {
    return this.request(`/api/diagrams/${encodeURIComponent(id)}/content`, {
      method: 'PUT',
      body: JSON.stringify(request)
    });
  }

  listDiagramVersions(id: string): Promise<DiagramVersionSummary[]> {
    return this.request(`/api/diagrams/${encodeURIComponent(id)}/versions`);
  }

  previewDiagramVersion(
    id: string,
    versionNo: number
  ): Promise<DiagramVersionPreview> {
    return this.request(
      `/api/diagrams/${encodeURIComponent(id)}/versions/${versionNo}/preview`
    );
  }

  restoreDiagramVersion(
    id: string,
    versionNo: number
  ): Promise<DiagramContent> {
    return this.request(
      `/api/diagrams/${encodeURIComponent(id)}/versions/${versionNo}/restore`,
      { method: 'POST' }
    );
  }

  createShareLink(
    id: string,
    request: CreateShareLinkRequest
  ): Promise<ShareLinkCreated> {
    return this.request(
      `/api/diagrams/${encodeURIComponent(id)}/share-links`,
      {
        method: 'POST',
        body: JSON.stringify(request)
      }
    );
  }

  async revokeShareLink(id: string, linkId: string): Promise<void> {
    await this.request(
      `/api/diagrams/${encodeURIComponent(id)}/share-links/${encodeURIComponent(linkId)}`,
      { method: 'DELETE' }
    );
  }

  getDiagramSharing(id: string): Promise<DiagramSharing> {
    return this.request(`/api/diagrams/${encodeURIComponent(id)}/sharing`);
  }

  getSharedDiagram(token: string): Promise<SharedDiagram> {
    return this.request(`/api/shared/${encodeURIComponent(token)}`);
  }

  listDiagramCollaborators(id: string): Promise<CollaboratorSummary[]> {
    return this.request(
      `/api/diagrams/${encodeURIComponent(id)}/collaborators`
    );
  }

  addDiagramCollaborator(
    id: string,
    request: AddCollaboratorRequest
  ): Promise<CollaboratorSummary> {
    return this.request(
      `/api/diagrams/${encodeURIComponent(id)}/collaborators`,
      {
        method: 'POST',
        body: JSON.stringify(request)
      }
    );
  }

  updateDiagramCollaborator(
    id: string,
    userId: string,
    request: UpdateCollaboratorRequest
  ): Promise<CollaboratorSummary> {
    return this.request(
      `/api/diagrams/${encodeURIComponent(id)}/collaborators/${encodeURIComponent(userId)}`,
      {
        method: 'PATCH',
        body: JSON.stringify(request)
      }
    );
  }

  async removeDiagramCollaborator(
    id: string,
    userId: string
  ): Promise<void> {
    await this.request(
      `/api/diagrams/${encodeURIComponent(id)}/collaborators/${encodeURIComponent(userId)}`,
      { method: 'DELETE' }
    );
  }

  transferDiagramOwnership(
    id: string,
    request: TransferOwnershipRequest
  ): Promise<DiagramDetail> {
    return this.request(`/api/diagrams/${encodeURIComponent(id)}/transfer`, {
      method: 'POST',
      body: JSON.stringify(request)
    });
  }

  listFolders(): Promise<FolderSummary[]> {
    return this.request('/api/folders');
  }

  createFolder(request: CreateFolderRequest): Promise<FolderSummary> {
    return this.request('/api/folders', {
      method: 'POST',
      body: JSON.stringify(request)
    });
  }

  updateFolder(
    id: string,
    request: UpdateFolderRequest
  ): Promise<FolderSummary> {
    return this.request(`/api/folders/${encodeURIComponent(id)}`, {
      method: 'PATCH',
      body: JSON.stringify(request)
    });
  }

  async deleteFolder(id: string): Promise<void> {
    await this.request(`/api/folders/${encodeURIComponent(id)}`, {
      method: 'DELETE'
    });
  }

  listRecycleBin(): Promise<DiagramSummary[]> {
    return this.request('/api/recycle-bin');
  }

  restoreDiagram(id: string): Promise<DiagramDetail> {
    return this.request(`/api/recycle-bin/${encodeURIComponent(id)}/restore`, {
      method: 'POST'
    });
  }

  async purgeDiagram(
    id: string,
    request: PurgeDiagramRequest
  ): Promise<void> {
    await this.request(`/api/recycle-bin/${encodeURIComponent(id)}`, {
      method: 'DELETE',
      body: JSON.stringify(request)
    });
  }

  async changePassword(request: ChangePasswordRequest): Promise<void> {
    await this.request('/api/auth/password', {
      method: 'PUT',
      body: JSON.stringify(request)
    });
  }

  listAdminUsers(
    query: ManagedUserListQuery = {}
  ): Promise<PagedResult<ManagedUser>> {
    return this.request(`/api/admin/users${this.queryString(query)}`);
  }

  getAdminUser(id: string): Promise<ManagedUser> {
    return this.request(`/api/admin/users/${encodeURIComponent(id)}`);
  }

  createAdminUser(request: CreateAdminUserRequest): Promise<ManagedUser> {
    return this.request('/api/admin/users', {
      method: 'POST',
      body: JSON.stringify(request)
    });
  }

  async updateAdminUserStatus(
    id: string,
    status: UserStatus
  ): Promise<void> {
    await this.request(`/api/admin/users/${encodeURIComponent(id)}/status`, {
      method: 'PUT',
      body: JSON.stringify({ status })
    });
  }

  async resetAdminUserPassword(
    id: string,
    request: ResetAdminUserPasswordRequest
  ): Promise<void> {
    await this.request(
      `/api/admin/users/${encodeURIComponent(id)}/reset-password`,
      {
        method: 'POST',
        body: JSON.stringify(request)
      }
    );
  }

  assignAdminUserRole(
    id: string,
    request: { role: 'User' | 'Admin' }
  ): Promise<ManagedUser> {
    return this.request(`/api/admin/users/${encodeURIComponent(id)}/role`, {
      method: 'PUT',
      body: JSON.stringify(request)
    });
  }

  listAdminRoles(): Promise<RoleSummary[]> {
    return this.request('/api/admin/roles');
  }

  updateRolePermissions(
    roleCode: RoleSummary['code'],
    request: UpdateRolePermissionsRequest
  ): Promise<RoleSummary> {
    return this.request(
      `/api/admin/roles/${encodeURIComponent(roleCode)}/permissions`,
      {
        method: 'PUT',
        body: JSON.stringify(request)
      }
    );
  }

  listAuditLogs(
    query: AuditLogQuery = {}
  ): Promise<PagedResult<AuditLogEntry>> {
    return this.request(`/api/admin/logs${this.queryString(query)}`);
  }

  listAdminDiagrams(
    query: { search?: string; page?: number; pageSize?: number } = {}
  ): Promise<PagedResult<AdminDiagramMetadata>> {
    return this.request(`/api/admin/diagrams${this.queryString(query)}`);
  }

  async resetMockData(): Promise<void> {
    throw new ApiError(400, 'MOCK_ONLY_ACTION', '重置演示数据仅在 Mock 模式可用');
  }

  private queryString(query: object): string {
    const parameters = new URLSearchParams();
    for (const [key, value] of Object.entries(query)) {
      if (value !== undefined && value !== null && value !== '') {
        parameters.set(key, String(value));
      }
    }

    return parameters.size > 0 ? `?${parameters.toString()}` : '';
  }

  private async request<T>(
    path: string,
    options: RequestInit = {}
  ): Promise<T> {
    const response = await fetch(`${this.baseUrl.replace(/\/+$/, '')}${path}`, {
      ...options,
      credentials: 'include',
      headers: {
        Accept: 'application/json',
        ...(options.body === undefined ? {} : { 'Content-Type': 'application/json' }),
        ...options.headers
      }
    });

    if (!response.ok) {
      let problem: ProblemDetails = {};
      try {
        problem = (await response.json()) as ProblemDetails;
      } catch {
        // Keep the stable fallback message when the response is not JSON.
      }

      throw new ApiError(
        response.status,
        problem.code ?? 'REQUEST_FAILED',
        problem.detail ?? problem.title ?? '请求处理失败，请稍后重试',
        {
          currentVersionNo: problem.currentVersionNo,
          fieldErrors: problem.errors
        }
      );
    }

    if (response.status === 204) {
      return undefined as T;
    }

    return (await response.json()) as T;
  }
}
