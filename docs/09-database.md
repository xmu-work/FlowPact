# 数据库设计基线

> 状态：目标设计，未实现
>
> 数据库：MySQL 8.4
>
> 原则：元数据与 XML 内容分离；权限判断不依赖 XML；所有业务状态可审计。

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

- 选择主键策略和统一枚举映射。
- 落地 EF Core 模型、迁移和种子数据。
- 建立数据库约束测试。
- 通过预置 1000 张图验证元数据查询性能。
- 通过 5 MB XML 往返测试验证原样存取。
