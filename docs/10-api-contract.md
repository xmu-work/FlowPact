# API 契约基线

> 状态：目标契约，未实现
>
> 目标：先固定权限、状态码和错误语义，避免实现阶段用前端隐藏代替后端授权。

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
