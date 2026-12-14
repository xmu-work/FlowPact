# 数据库设计基线

> 状态：前四迭代账户、图生命周期、分享协作和管理审计表结构已实现
>
> 数据库：MySQL 8.4
>
> 原则：元数据与 XML 内容分离；权限判断不依赖 XML；所有业务状态可审计。

## 0. 第一迭代落地结果

初始迁移位于 `backend/src/FlowPact.Infrastructure/Persistence/Migrations`，包含：

- `users`、`roles`、`permissions`、`role_permissions`、`user_roles`
- `user_sessions`
- `folders`（本迭代仅提供本人文件夹只读查询）
- `diagrams`、`diagram_contents`、`diagram_versions`

实际主键策略：

- 用户、会话、文件夹、图、版本使用应用生成的 `CHAR(36)` UUID，便于与 API 字符串标识直接映射。
- `roles.code` 和 `permissions.code` 使用固定编码作为主键，迁移只写入题目规定的三类角色和 11 个权限点。

实际数据类型差异：

- 用户/图状态使用可读枚举字符串（`varchar(16)`），当前只包含设计规定的状态值。
- `content_size_bytes` 和版本 `size_bytes` 使用 `INT`，足以覆盖本系统 5 MB 单图上限。
- 当前 XML 与历史 XML 均使用 `LONGTEXT`，列表和元数据查询不连接内容表。

本迭代尚未创建协作者、分享链接和审计日志表；它们必须在对应模块变更中新增迁移，不能通过修改已发布迁移实现。

## 0.1 第二迭代迁移

第二迭代新增迁移 `FolderNameUnique`：

- 通过单条 MySQL `ALTER TABLE` 将 `(owner_id, name)` 从普通索引替换为唯一索引，避免先删除外键依赖索引造成失败。
- 唯一索引与文件夹服务层的大小写不敏感查重共同保证同一用户不能创建重名文件夹。
- 图重命名、移动、复制、删除、还原、版本预览和回滚继续使用初始迁移中的现有表，不增加冗余状态字段。
- 回滚通过 `source_version_no` 记录目标版本；新增快照后继续执行最近 20 版清理。
- 物理删除图和后台到期清理依赖数据库级联删除当前内容和历史快照。

## 0.2 第三迭代迁移

第三迭代新增迁移 `SharingAndCollaboration`：

- `diagram_collaborators`：`(diagram_id, user_id)` 联合主键，权限只能是 `View`/`Edit`；删除图时级联删除协作者关系。
- `share_links`：UUID 主键、`token_hash` 唯一索引、可空有效期和撤销时间、访问计数、创建者和创建时间。
- 分享 token 原值不进入数据库；只保存不可逆哈希。
- 图删除时通过数据库外键级联清理当前内容、历史版本、协作者和分享链接。
- 同一用户不能重复成为同一张图的协作者，由联合主键和用例层共同保证。

## 0.3 第四迭代迁移

第四迭代新增迁移 `AdministrationAndAudit`：

- 新增 `audit_logs`，记录操作者、动作、对象类型/标识、脱敏 JSON 文本详情和时间。
- `actor_user_id` 可空以记录匿名分享访问；用户实体删除时外键置空，保留操作事实。
- 建立 `(actor_user_id, created_at)`、`(object_type, object_id, created_at)` 和 `(created_at)` 索引支持日志筛选。
- 用户状态、角色和角色权限继续复用已有 RBAC 表，不新增第四类角色或矩阵外权限点。
- 审计详情写入服务主动过滤包含 password、token、xml、content 的键，禁止完整 XML、密码和分享原 token 入库。

## 1. 设计目标

- 单张图 XML 至少可容纳 5 MB，并原样存取。
- 图列表、全局搜索和 Admin 元数据查询不加载 XML。
- 一张图只有一个所有者，至多属于一个文件夹。
- 协作者、分享链接、版本号与 token 具有数据库唯一约束。
- 回收站保留 30 天，支持定时清理。
- 所有枚举有明确状态，不使用含义不明的布尔组合代替生命周期。

## 2. 建议表结构

### 2.1 账号与 RBAC

#### `users`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `id` | `BIGINT`/`CHAR(36)` | 主键 |
| `username` | `VARCHAR(64)` | 唯一、非空 |
| `display_name` | `VARCHAR(100)` | 非空 |
| `password_hash` | `VARCHAR(512)` | 加盐哈希，非空 |
| `status` | `TINYINT` | Active/Disabled |
| `created_at` | `DATETIME(6)` | 非空 |
| `updated_at` | `DATETIME(6)` | 非空 |

索引：`UNIQUE(username)`、`INDEX(status)`。

#### `roles`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `id` | `BIGINT` | 主键 |
| `code` | `VARCHAR(32)` | `Guest`/`User`/`Admin`，唯一 |
| `name` | `VARCHAR(32)` | 中文显示名 |

角色记录只能由种子数据维护，不允许业务接口增删。

#### `permissions`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `id` | `BIGINT` | 主键 |
| `code` | `VARCHAR(64)` | 11 个权限点之一，唯一 |
| `description` | `VARCHAR(200)` | 说明 |

#### `role_permissions`

联合主键 `(role_id, permission_id)`，外键分别关联角色和权限点。该表必须精确表达 `docs/00-requirements-boundaries.md` 的权限矩阵。

#### `user_roles`

建议字段为 `user_id`、`role_id`。当前业务建议每个账号只能有一个角色，并对 `user_id` 建唯一约束；Guest 不保存为系统账号。

### 2.2 文件夹与图元数据

#### `folders`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `id` | `BIGINT` | 主键 |
| `owner_id` | `BIGINT` | 外键 `users.id` |
| `name` | `VARCHAR(100)` | 非空 |
| `created_at` | `DATETIME(6)` | 非空 |
| `updated_at` | `DATETIME(6)` | 非空 |

索引：`(owner_id, name)`、`owner_id`。

#### `diagrams`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `id` | `BIGINT` | 主键 |
| `owner_id` | `BIGINT` | 非空，外键 `users.id` |
| `folder_id` | `BIGINT NULL` | 外键 `folders.id`；空为根目录 |
| `title` | `VARCHAR(200)` | 非空 |
| `status` | `TINYINT` | Active/RecycleBin |
| `current_version_no` | `INT` | 从 1 递增 |
| `content_size_bytes` | `BIGINT` | 元数据，不解析 XML |
| `created_at` | `DATETIME(6)` | 非空 |
| `updated_at` | `DATETIME(6)` | 非空 |
| `deleted_at` | `DATETIME(6) NULL` | 进入回收站时间 |
| `purge_at` | `DATETIME(6) NULL` | 删除时间 + 30 天 |

索引：

- `(owner_id, status, updated_at)`
- `(owner_id, folder_id, status)`
- `(status, purge_at)`
- `(updated_at)`
- `title` 的搜索索引按实际数据库能力决定

### 2.3 大字段

#### `diagram_contents`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `diagram_id` | `BIGINT` | 主键、外键 `diagrams.id` |
| `xml` | `LONGTEXT` | 原始 XML，非空 |
| `size_bytes` | `BIGINT` | 原文 UTF-8 字节数 |
| `updated_at` | `DATETIME(6)` | 非空 |

当前内容单独成表，禁止列表查询 join 此表。

#### `diagram_versions`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `id` | `BIGINT` | 主键 |
| `diagram_id` | `BIGINT` | 外键 `diagrams.id` |
| `version_no` | `INT` | 非空 |
| `xml` | `LONGTEXT` | 原始 XML，非空 |
| `size_bytes` | `BIGINT` | 原文 UTF-8 字节数 |
| `created_by` | `BIGINT` | 操作用户 |
| `created_at` | `DATETIME(6)` | 非空 |
| `source_version_no` | `INT NULL` | 回滚来源；普通保存为空 |

约束与索引：

- `UNIQUE(diagram_id, version_no)`
- `INDEX(diagram_id, created_at DESC)`

### 2.4 分享与协作者

#### `diagram_collaborators`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `diagram_id` | `BIGINT` | 外键 |
| `user_id` | `BIGINT` | 外键 |
| `permission` | `TINYINT` | View/Edit |
| `created_at` | `DATETIME(6)` | 非空 |
| `updated_at` | `DATETIME(6)` | 非空 |

约束：`PRIMARY KEY(diagram_id, user_id)`。所有者不得同时作为协作者。

#### `share_links`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `id` | `BIGINT` | 主键 |
| `diagram_id` | `BIGINT` | 外键 |
| `token_hash` | `CHAR(64)` | token 哈希，唯一 |
| `expires_at` | `DATETIME(6) NULL` | 空表示不设有效期 |
| `revoked_at` | `DATETIME(6) NULL` | 空表示未撤销 |
| `access_count` | `BIGINT` | 默认 0 |
| `created_by` | `BIGINT` | 所有者 |
| `created_at` | `DATETIME(6)` | 非空 |

索引：`UNIQUE(token_hash)`、`(diagram_id, revoked_at, expires_at)`。

### 2.5 审计

#### `audit_logs`

| 字段 | 类型 | 约束/说明 |
|---|---|---|
| `id` | `BIGINT` | 主键 |
| `actor_user_id` | `BIGINT NULL` | 匿名分享访问可为空 |
| `action` | `VARCHAR(64)` | 动作编码 |
| `object_type` | `VARCHAR(32)` | 对象类型 |
| `object_id` | `VARCHAR(64) NULL` | 对象标识 |
| `detail` | `JSON NULL` | 脱敏后的元数据 |
| `created_at` | `DATETIME(6)` | 非空 |

索引：`(actor_user_id, created_at)`、`(object_type, object_id, created_at)`、`created_at`。

不得记录密码、完整 XML、分享原 token、Cookie、连接串或异常堆栈。

## 3. 关键事务

### 保存

1. 锁定或条件更新 `diagrams.current_version_no`。
2. 校验 `base_version_no`。
3. 更新 `diagram_contents`。
4. 插入 `diagram_versions`。
5. 按保留策略删除第 21 个及更早快照。
6. 写审计日志。
7. 提交事务。

任何一步失败都必须回滚。

### 转交所有权

同一事务内：

1. 校验当前所有者及目标用户。
2. 更新 `diagrams.owner_id`。
3. 将新所有者从协作者表移除。
4. 将旧所有者插入或更新为 `Edit` 协作者。
5. 写审计日志。

### 删除文件夹

同一事务内：

1. 校验文件夹所有者。
2. 将其中的图 `folder_id` 更新为 `NULL`。
3. 删除文件夹。
4. 写审计日志。

## 4. 待实现事项

- 协作者、分享链接、操作日志的迁移与约束。
- 生命周期操作对应的删除、还原和到期清理事务测试。
- 通过预置 1000 张图验证元数据查询性能。
- 通过真实 MySQL 验证复杂搜索组合与索引执行计划。

第一迭代已完成 EF Core 模型、初始迁移、固定权限种子、并发版本唯一约束和 5 MB 内容原样往返验证。
