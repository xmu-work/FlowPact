# API 契约基线

> 状态：完整契约已实现，包含认证、图生命周期、分享协作、管理审计和导入导出
>
> 目标：先固定权限、状态码和错误语义，避免实现阶段用前端隐藏代替后端授权。
>
> 逐端点正向/失败测试：`docs/11-api-test-cases.md`

## 0. 已实现范围

以下端点和契约已经由 ASP.NET Core + MySQL 真实实现，并有 `FlowPact.Api.IntegrationTests`：

- `POST /api/auth/login`
- `POST /api/auth/logout`
- `GET /api/auth/me`
- `GET /api/diagrams`
- `GET /api/diagrams/summary`
- `POST /api/diagrams`
- `GET /api/diagrams/{id}`
- `GET /api/diagrams/{id}/content`
- `PUT /api/diagrams/{id}/content`
- `GET /api/folders`
- `POST /api/folders`、`PATCH /api/folders/{id}`、`DELETE /api/folders/{id}`
- `PATCH /api/diagrams/{id}`、`POST /api/diagrams/{id}/copy`、`DELETE /api/diagrams/{id}`
- `GET /api/diagrams/{id}/versions`
- `GET /api/diagrams/{id}/versions/{versionNo}/preview`
- `POST /api/diagrams/{id}/versions/{versionNo}/restore`
- `GET /api/recycle-bin`
- `POST /api/recycle-bin/{id}/restore`
- `DELETE /api/recycle-bin/{id}`
- `POST/DELETE /api/diagrams/{id}/share-links`
- `GET /api/diagrams/{id}/sharing`
- `GET /api/shared/{token}`
- `GET/POST /api/diagrams/{id}/collaborators`
- `PATCH/DELETE /api/diagrams/{id}/collaborators/{userId}`
- `POST /api/diagrams/{id}/transfer`
- `PUT /api/auth/password`
- `GET/POST /api/admin/users`、`GET /api/admin/users/{id}`
- `PUT /api/admin/users/{id}/status`、`POST /api/admin/users/{id}/reset-password`
- `GET /api/admin/roles`、`PUT /api/admin/roles/{id}/permissions`
- `PUT /api/admin/users/{id}/role`
- `GET /api/admin/logs`、`GET /api/admin/diagrams`
- `POST /api/diagrams/import`
- `GET /api/diagrams/{id}/export/drawio`
- `GET /api/search/diagrams`

`PUT /api/diagrams/{id}/content` 已落实端点权限、应用层所有权、`baseVersionNo` 条件更新、409 冲突、5 MB 上限、原样 XML 存储和 20 版快照保留。列表、摘要和详情只返回元数据，不加载 XML。

第二迭代进一步落实：

- 文件夹 CRUD 的用户隔离和删除事务。
- 图移动不生成内容版本，复制生成新图并从第 1 版开始。
- 回收站内容的不可见性、30 天保留、二次确认永久删除和后台到期清理。
- 版本元数据列表不加载 XML，预览返回原始 XML，回滚生成带 `sourceVersionNo` 的新版本并继续执行 20 版上限。

第三迭代进一步落实：

- 分享 token 只保存哈希，原 token 仅在生成响应返回一次。
- 匿名分享端点每次校验 token 存在、有效期、撤销状态和 Active 图，成功/失败均 `no-store`。
- 协作者仅允许 `View`/`Edit`；所有图列表、详情、内容、保存、版本和复制统一按资源关系授权。
- Admin 不能被添加为他人图协作者，Edit 协作者不能执行 owner-only 操作。
- 所有权转交按单个事务完成，旧主降为 Edit，图移回根目录。

第四迭代进一步落实：

- 修改密码保留当前会话、撤销其他会话并立即淘汰旧密码。
- 用户管理、账号停用、密码重置和授角即时影响后续请求。
- 角色授权严格限制在固定 11 点矩阵原有单元格，任何补满留空的请求返回 400。
- 操作日志按操作人、对象、动作、关键词和时间筛选，详情禁止写入密码、token 或 XML。
- 管理元数据查询只投影图元数据，不连接内容或版本表。

契约中的目标端点现已全部实现；Mock 与 HTTP 客户端测试仍只作为契约回归，不代替真实后端集成测试。

## 1. 通用约束

- 除 `GET /api/health`、登录接口和分享只读接口外，所有 API 默认要求登录。
- 未登录业务请求返回 401。
- 已登录但无权限返回 403。
- 资源不存在或不应向当前用户暴露时返回 404。
- 覆盖保存冲突返回 409。
- 输入校验失败返回 400，并携带稳定错误码。
- 所有时间使用 ISO 8601 往返，展示层统一为 `yyyy-MM-dd HH:mm`。
- API 不返回 XML 给列表、元数据、Admin 或日志接口。

## 2. 错误响应

使用 RFC 7807 Problem Details 风格：

```json
{
  "type": "https://flowpact.local/problems/permission-denied",
  "title": "无权执行此操作",
  "status": 403,
  "code": "PERMISSION_DENIED",
  "traceId": "server-generated-id"
}
```

对用户界面必须映射为中文，不得展示异常堆栈、表名、连接串或端口。

建议稳定错误码：

| HTTP | code | 场景 |
|---|---|---|
| 400 | `VALIDATION_FAILED` | 字段校验失败 |
| 401 | `AUTH_REQUIRED` | 未登录或会话失效 |
| 403 | `PERMISSION_DENIED` | 缺少权限点或资源权限 |
| 404 | `RESOURCE_NOT_FOUND` | 资源不存在或不可见 |
| 409 | `DIAGRAM_VERSION_CONFLICT` | 保存基线版本过期 |
| 410 | `SHARE_LINK_INACTIVE` | 分享链接过期或撤销 |
| 413 | `CONTENT_TOO_LARGE` | 图内容超过明确配置上限 |

## 3. 端点草案

### 认证

| 方法 | 路径 | 权限 | 说明 |
|---|---|---|---|
| POST | `/api/auth/login` | 匿名 | 登录，成功后建立可撤销服务端会话 |
| POST | `/api/auth/logout` | 登录用户 | 服务端立即撤销会话 |
| PUT | `/api/auth/password` | 登录用户 | 修改密码并处理既有会话策略 |
| GET | `/api/auth/me` | 登录用户 | 返回当前用户、角色和权限点 |

### 管理

| 方法 | 路径 | 权限 |
|---|---|---|
| GET/POST | `/api/admin/users` | `admin.user_manage` |
| GET | `/api/admin/users/{id}` | `admin.user_manage` |
| PUT | `/api/admin/users/{id}/status` | `admin.user_manage` |
| POST | `/api/admin/users/{id}/reset-password` | `admin.user_manage` |
| GET | `/api/admin/roles` | `admin.user_manage` |
| PUT | `/api/admin/roles/{id}/permissions` | `admin.user_manage` |
| PUT | `/api/admin/users/{id}/role` | `admin.user_manage` |
| GET | `/api/admin/diagrams` | `admin.metadata_view` |
| GET | `/api/admin/logs` | `admin.log_view` |

`GET /api/admin/diagrams` 只能返回元数据投影，禁止连接 `diagram_contents` 和 `diagram_versions`。

### 图文档

| 方法 | 路径 | 权限 |
|---|---|---|
| GET | `/api/diagrams` | 登录用户，仅查询有权图 |
| GET | `/api/diagrams/summary` | 登录用户，仅统计有权图 |
| POST | `/api/diagrams` | `diagram.create` |
| GET | `/api/diagrams/{id}` | 所有者/查看或编辑协作者，返回图元数据 |
| GET | `/api/diagrams/{id}/content` | 所有者/查看或编辑协作者 |
| PUT | `/api/diagrams/{id}/content` | `diagram.edit_own` 或 `diagram.edit_shared`，并校验资源 |
| PATCH | `/api/diagrams/{id}` | 所有者重命名/移动 |
| POST | `/api/diagrams/{id}/copy` | 有读取权的用户，副本归操作者 |
| DELETE | `/api/diagrams/{id}` | 所有者且具备 `diagram.delete_own` |
| POST | `/api/diagrams/import` | `diagram.create` |
| GET | `/api/diagrams/{id}/export/drawio` | 所有者或协作者 |

保存请求必须携带 `baseVersionNo` 和原始 XML。不得在服务端对 XML 做结构化操作。

### 文件夹与搜索

| 方法 | 路径 | 权限 |
|---|---|---|
| GET/POST | `/api/folders` | 登录用户 |
| PATCH/DELETE | `/api/folders/{id}` | 所有者 |
| GET | `/api/search/diagrams` | 登录用户，仅搜索有权图 |

### 版本与回收站

| 方法 | 路径 | 权限 |
|---|---|---|
| GET | `/api/diagrams/{id}/versions` | 所有者或协作者 |
| GET | `/api/diagrams/{id}/versions/{versionNo}/preview` | 所有者或协作者 |
| POST | `/api/diagrams/{id}/versions/{versionNo}/restore` | 所有者或协作者 |
| GET | `/api/recycle-bin` | 登录用户，仅自己的图 |
| POST | `/api/recycle-bin/{id}/restore` | 所有者且具备 `diagram.restore` |
| DELETE | `/api/recycle-bin/{id}` | 所有者；请求必须包含二次确认字段 |

### 分享与所有权

| 方法 | 路径 | 权限 |
|---|---|---|
| POST | `/api/diagrams/{id}/share-links` | 所有者且具备 `diagram.share` |
| DELETE | `/api/diagrams/{id}/share-links/{linkId}` | 所有者且具备 `diagram.share` |
| GET | `/api/diagrams/{id}/sharing` | 所有者且具备 `diagram.share` |
| GET | `/api/shared/{token}` | Guest 匿名；token、有效期、撤销状态全部校验 |
| GET | `/api/diagrams/{id}/collaborators` | 所有者 |
| POST | `/api/diagrams/{id}/collaborators` | 所有者 |
| PATCH/DELETE | `/api/diagrams/{id}/collaborators/{userId}` | 所有者 |
| POST | `/api/diagrams/{id}/transfer` | 所有者且具备 `diagram.transfer` |

匿名分享接口响应必须包含 `Cache-Control: no-store` 和适当的 `Pragma: no-cache`，错误响应也不得缓存。

## 4. 实现时的双校验映射

端点级校验通过 `[Authorize(Policy = "...")]` 或等价策略完成；应用层还必须调用资源权限服务。示例：

| 操作 | 端点级 | 资源级 |
|---|---|---|
| 保存自己的图 | `diagram.edit_own` | 当前用户是所有者 |
| 保存协作者图 | `diagram.edit_shared` | 协作者权限为 `Edit` |
| 分享 | `diagram.share` | 当前用户是所有者 |
| Admin 查看全站元数据 | `admin.metadata_view` | 查询投影不含内容 |
| Guest 查看分享 | token 三项校验 | 分享关联图未被删除 |

任何端点都不得只做其中一道校验。

## 5. 前端对接 DTO 基线

以下请求/响应结构与 `frontend/src/api/contracts.ts` 保持一致。前端默认连接 ASP.NET Core 后端；只有显式设置 `VITE_API_MODE=mock` 时才启用浏览器内 Mock。

### 5.1 登录

`POST /api/auth/login`

```json
{
  "username": "user",
  "password": "user123"
}
```

成功后返回服务端会话对应的当前用户：

```json
{
  "userId": "user-lin",
  "username": "user",
  "displayName": "林舟",
  "role": "User",
  "permissions": [
    "diagram.create",
    "diagram.edit_own",
    "diagram.delete_own",
    "diagram.share",
    "diagram.transfer",
    "diagram.restore",
    "diagram.edit_shared"
  ]
}
```

`role` 只能是 `Guest`、`User`、`Admin`。`permissions` 只能包含权限矩阵中的 11 个编码。

### 5.2 工作台摘要

`GET /api/diagrams/summary`

```json
{
  "ownedCount": 18,
  "sharedCount": 4,
  "updatedTodayCount": 6,
  "lastUpdatedAt": "2026-12-13T15:57:00+08:00"
}
```

只统计当前用户有权访问且状态为 `Active` 的图。

### 5.3 图列表

`GET /api/diagrams?scope=all&search=权限&folderId=folder-product&createdFrom=2026-12-01&createdTo=2026-12-31&sort=updated_desc&page=1&pageSize=20`

查询参数：

| 参数 | 说明 |
|---|---|
| `scope` | `owned`、`shared`、`all`，默认 `all` |
| `search` | 标题包含匹配，大小写不敏感 |
| `folderId` | 指定文件夹；不传表示全部，`root` 表示根目录 |
| `createdFrom` / `createdTo` | `yyyy-MM-dd` 闭区间 |
| `sort` | `updated_desc`、`created_desc`、`title_asc` |
| `page` | 从 1 开始 |
| `pageSize` | 默认 20，最大 100 |

响应：

```json
{
  "items": [
    {
      "id": "diagram-1",
      "title": "订单支付流程",
      "ownerId": "user-lin",
      "ownerName": "林舟",
      "folderId": "folder-product",
      "folderName": "产品流程",
      "access": "Owner",
      "status": "Active",
      "sizeBytes": 248000,
      "currentVersionNo": 1,
      "createdAt": "2026-12-01T09:00:00+08:00",
      "updatedAt": "2026-12-13T10:42:00+08:00",
      "deletedAt": null,
      "purgeAt": null
    }
  ],
  "page": 1,
  "pageSize": 20,
  "total": 22
}
```

`access` 只能是 `Owner`、`Edit`、`View`。列表响应不得包含 XML、缩略图内容或历史版本内容。

`GET /api/search/diagrams` 使用与 `/api/diagrams` 相同的筛选、排序和分页参数，返回相同元数据分页结构；它不会扩大到当前用户的未授权图。

### 5.4 图详情与内容

`GET /api/diagrams/{id}` 在列表字段基础上返回操作能力：

```json
{
  "readOnly": false,
  "canDelete": true,
  "canRename": true,
  "canMove": true,
  "canCopy": true,
  "canShare": true,
  "canExport": true
}
```

`GET /api/diagrams/{id}/content`

```json
{
  "diagramId": "diagram-1",
  "content": "<mxfile host=\"FlowPact\">...</mxfile>",
  "currentVersionNo": 3,
  "updatedAt": "2026-12-13T15:57:00+08:00"
}
```

`PUT /api/diagrams/{id}/content`

```json
{
  "content": "<mxfile host=\"FlowPact\">...</mxfile>",
  "baseVersionNo": 3
}
```

版本冲突返回 409：

```json
{
  "title": "图版本已更新",
  "status": 409,
  "code": "DIAGRAM_VERSION_CONFLICT",
  "currentVersionNo": 4
}
```

前端只在用户明确选择“覆盖保存”后，使用新的 `baseVersionNo` 重试。XML 必须原样存储和回传。

### 5.5 新建、更新、复制与导入

`POST /api/diagrams`

```json
{
  "title": "订单支付流程",
  "folderId": "folder-product"
}
```

`PATCH /api/diagrams/{id}` 可提交标题、文件夹或二者组合：

```json
{
  "title": "订单支付流程 v2",
  "folderId": null
}
```

`folderId: null` 表示移动到根目录。

`POST /api/diagrams/{id}/copy` 无请求体，副本归当前操作者所有。

`POST /api/diagrams/import`

```json
{
  "fileName": "payments.drawio",
  "content": "<mxfile>...</mxfile>",
  "folderId": null
}
```

服务端只校验文件大小和元数据，不解析、不重写 XML。

导入仅接受 `.drawio` 后缀，去掉后缀后若标题为空则使用“导入的图”；成功返回新图详情并生成第 1 版快照，文件夹必须属于当前用户。

`GET /api/diagrams/{id}/export/drawio` 仅供 Owner 或 Edit 协作者使用，返回 `application/vnd.jgraph.mxfile` 附件，响应体是当前版本的原始 UTF-8 XML，并设置 `Cache-Control: no-store`。View、Admin 他人图和 Guest 不可下载。

### 5.6 文件夹

`GET /api/folders`

```json
[
  {
    "id": "folder-product",
    "name": "产品流程",
    "diagramCount": 8,
    "createdAt": "2026-12-01T09:00:00+08:00",
    "updatedAt": "2026-12-13T10:42:00+08:00"
  }
]
```

`POST /api/folders` 和 `PATCH /api/folders/{id}` 使用 `{ "name": "产品流程" }`。删除文件夹时，同一事务内把其中图移至根目录，再删除文件夹。

### 5.7 回收站

`GET /api/recycle-bin` 返回当前用户删除的 `DiagramSummary` 数组。

`POST /api/recycle-bin/{id}/restore` 无请求体。

`DELETE /api/recycle-bin/{id}` 必须执行二次确认：

```json
{
  "confirmation": "订单支付流程"
}
```

`confirmation` 必须与完整图标题一致，否则返回 400。删除成功返回 204。

### 5.8 历史版本

`GET /api/diagrams/{id}/versions` 返回最近至多 20 个版本元数据，不包含 XML：

```json
[
  {
    "versionNo": 3,
    "sizeBytes": 248000,
    "createdBy": "6c16b791-b5bd-4389-a2a6-b68d955ad16f",
    "createdByName": "林舟",
    "createdAt": "2026-12-13T10:42:00Z",
    "sourceVersionNo": null,
    "isCurrent": true
  }
]
```

`GET /api/diagrams/{id}/versions/{versionNo}/preview` 返回指定历史版本的原始 XML：

```json
{
  "diagramId": "f34c18d9-c1a0-49dc-ad78-9ec0fe294de5",
  "versionNo": 2,
  "content": "<mxfile>...</mxfile>",
  "sizeBytes": 248000,
  "createdAt": "2026-12-13T10:40:00Z"
}
```

`POST /api/diagrams/{id}/versions/{versionNo}/restore` 无请求体，将目标版本 XML 复制为新的当前版本，并返回与 `PUT /api/diagrams/{id}/content` 相同的 `DiagramContent`。新快照记录 `sourceVersionNo`，目标快照保持不变。

### 5.9 分享与协作者

`POST /api/diagrams/{id}/share-links`

```json
{
  "expiresAt": null
}
```

成功响应中的原始 `token` 只返回一次：

```json
{
  "id": "0c89e7dd-ff33-47db-98d7-7ff65fce50d8",
  "token": "<url-safe-random-token>",
  "expiresAt": null,
  "createdAt": "2026-12-14T15:00:00Z"
}
```

`GET /api/diagrams/{id}/sharing` 返回 `links[]`（状态、有效期、撤销时间、访问次数）和 `collaborators[]`（用户、`View`/`Edit`、更新时间），不返回 token 原值或哈希。

`GET /api/shared/{token}` 为 Guest 匿名只读端点，返回标题、分享者、原始 XML、当前版本号和更新时间。所有响应均包含 `Cache-Control: no-store`、`Pragma: no-cache` 和 `Expires: 0`。

添加协作者可提交用户 ID 或用户名，UI 使用用户名：

```json
{
  "username": "chen",
  "permission": "View"
}
```

`PATCH /api/diagrams/{id}/collaborators/{userId}` 只接受 `{ "permission": "View" | "Edit" }`。

`POST /api/diagrams/{id}/transfer` 接受 `newOwnerId` 或 `newOwnerUsername`；转交目标必须是有效普通用户。响应为当前操作者转交后的 `DiagramDetail`，其中 Access 为 `Edit`。

### 5.10 密码与账号管理

`PUT /api/auth/password`

```json
{
  "currentPassword": "当前密码",
  "newPassword": "至少 8 个字符的新密码"
}
```

成功返回 204；当前会话继续有效，其他会话撤销，旧密码立即不能登录。

`POST /api/admin/users`

```json
{
  "username": "managed-user",
  "displayName": "受管用户",
  "password": "initial-password",
  "role": "User"
}
```

`role` 只能是 `User` 或 `Admin`；Guest 不保存为账号。列表查询支持 `search`、`role`、`status`、`page`、`pageSize`。

状态更新使用 `{ "status": "Active" | "Disabled" }`，重置密码使用 `{ "newPassword": "..." }`，授角使用 `{ "role": "User" | "Admin" }`。Admin 不能停用或降级最后一个有效管理员。

### 5.11 角色与审计

`GET /api/admin/roles` 只返回 Guest、User、Admin 三个内置角色及其当前权限。`PUT /api/admin/roles/{roleCode}/permissions` 使用：

```json
{
  "permissions": ["diagram.create", "diagram.edit_own"]
}
```

请求必须只包含 11 个固定权限点且属于该角色基线矩阵；矩阵留空格不能授予。权限修改在下一次认证请求时立即反映到会话 Claims。

`GET /api/admin/logs` 支持 `actor`、`objectType`、`objectId`、`action`、`search`、`from`、`to`、`page`、`pageSize`，响应为分页日志。

`GET /api/admin/diagrams` 支持 `search`、`page`、`pageSize`，只返回 `id/title/ownerId/ownerName/sizeBytes/status/createdAt/updatedAt`。
