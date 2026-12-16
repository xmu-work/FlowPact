# FlowPact 总体设计

> 状态：第五迭代交付收尾（功能契约全部实现，非功能实测与部署另行验收）
>
> 依据：`第二题 在线流程图管理系统.md`
>
> 需求边界：`docs/00-requirements-boundaries.md`

## 1. 设计范围与当前完成度

本设计先固定架构、权限、状态机、数据边界和验收方式。前三迭代完成了账号底座、图文档核心、完整生命周期与分享协作；第四迭代继续完成修改密码、用户管理、固定角色与受限授权、授角、操作日志和管理员元数据查看。Vue HTTP 模式已经贯通这些真实后端路径。浏览器内 Mock 继续保留用于前端组件和交互回归，不作为后端验收证据。

最终 UML 类图已从当前代码生成并完成自动和目视检查，分为核心图文档、分享协作、管理审计三张互补视图。它们以各模块 Application Service 为中心，不加入代码中不存在的类型。

### 最终 UML 类图

![核心图文档类图](diagrams/class-diagram.png)

![分享协作类图](diagrams/class-diagram-sharing.png)

![管理审计类图](diagrams/class-diagram-administration.png)

生成方式、类型覆盖和检查规则见 `docs/diagrams/README.md`。

## 2. 范围

### 2.1 包含

- Guest、User、Admin 三类角色和 11 个权限点。
- 登录、登出、修改密码、用户管理和审计日志。
- 图的创建、列表、搜索、编辑、保存、复制、删除、导入导出。
- 文件夹、版本、回收站、分享链接、协作者和所有权转交。
- draw.io 源码自托管、离线集成、原始 XML 后端通道。

### 2.2 不包含

实时协作、评论/通知、团队空间、模板市场、公开广场、水印/付费/配额、移动端/响应式、AI 生成图。具体禁止项见 `docs/00-requirements-boundaries.md` 第 3 节。

## 3. 技术架构

### 3.1 技术栈

| 部分 | 选择 |
|---|---|
| 服务端 | ASP.NET Core / .NET 10 |
| 前端 | Vue 3 + TypeScript + Vite + Element Plus |
| 数据库 | MySQL 8.4 |
| ORM | EF Core 10.0.12 |
| 后端测试 | xUnit + WebApplicationFactory |
| 前端测试 | Vitest + Vue Test Utils + Playwright |
| 绘图内核 | 固定版本 draw.io 源码，自托管 |

### 3.2 分层与职责

```text
FlowPact.Api
  HTTP、认证中间件、端点策略、DTO 映射、错误响应

FlowPact.Application
  用例编排、事务边界、资源级授权、DTO、接口

FlowPact.Domain
  实体、值对象、状态转换、业务不变量、领域枚举

FlowPact.Infrastructure
  EF Core、MySQL、密码哈希、会话、文件/大字段、后台任务

frontend
  页面、编辑器容器、draw.io 通信、浏览器端导出、交互状态
```

依赖方向：

```mermaid
flowchart TD
  Api --> Application
  Api --> Infrastructure
  Application --> Domain
  Infrastructure --> Application
  Infrastructure --> Domain
  Web[frontend] -->|HTTP| Api
```

禁止反向依赖。`backend/tests/FlowPact.ArchitectureTests` 已负责拦截 Domain、Application、Infrastructure 和 Api 的越界引用。

### 3.3 装配原则

- `Program.cs` 只负责装配、中间件和端点映射。
- Api 不直接依赖 Domain；业务输入输出由 Application 暴露。
- Infrastructure 通过 Application/Domain 接口实现持久化和外部适配。
- 所有外部配置通过 `IOptions` 或等价机制注入，不读取散落常量。
- 禁止使用课程外代码生成框架替代人工分层。

## 4. 一次完整请求的跨层数据流

以“编辑协作者保存图”为目标流程：

```text
1. Vue 编辑器收集原始 XML 和 baseVersionNo
2. 前端调用 PUT /api/diagrams/{id}/content
3. Api 完成认证并校验 diagram.edit_shared 端点权限
4. DTO 校验 id、baseVersionNo、内容长度和请求体上限
5. Application 用例加载图元数据及协作者关系
6. Application 再次校验当前用户是否为 Edit 协作者
7. Infrastructure 在事务中比较 currentVersionNo 与 baseVersionNo
8. 版本一致：原样更新当前 XML、插入新快照、执行 20 版保留策略
9. 版本落后：不写入，返回 409 和当前版本信息
10. 写操作日志，提交事务
11. Api 返回新版本号或冲突响应
12. 前端成功时更新版本号；冲突时显示放弃或覆盖选择
```

关键点：

- 第 3 步不是完整授权；第 6 步不可省略。
- 第 8 步不得调用 XML parser。
- 第 7–10 步必须处于同一事务边界。

## 5. 领域模型规划

领域类落地时至少覆盖以下概念。字段、方法以最终代码为准，禁止在代码不存在时画入类图。

| 概念 | 职责 |
|---|---|
| `User` | 账号、状态、密码哈希 |
| `Role` | 三类固定角色 |
| `Permission` | 11 个权限点 |
| `Folder` | 用户私有文件夹 |
| `Diagram` | 标题、所有者、文件夹、生命周期、当前版本号 |
| `DiagramContent` | 当前原始 XML 和大小元数据 |
| `DiagramVersion` | 不可变历史快照 |
| `Collaborator` | 查看/编辑协作者关系 |
| `ShareLink` | token 哈希、有效期、撤销状态、访问计数 |
| `AuditLog` | 脱敏操作记录 |

目标关系：

- User 1 — 0..* Diagram（所有者）
- User 1 — 0..* Folder
- Folder 0..1 — 0..* Diagram
- Diagram 1 — 1 DiagramContent
- Diagram 1 — 0..* DiagramVersion
- Diagram 1 — 0..* Collaborator
- Diagram 1 — 0..* ShareLink
- User 1 — 0..* Collaborator

最终 UML 类图应体现上述基数，并展示 Application 服务依赖的仓储接口。图生成后必须检查类框不重叠、关系线不穿过无关类框、关联 role name 清楚。

## 6. 状态机

### 6.1 图文档状态机

```mermaid
stateDiagram-v2
  [*] --> Active: 创建
  Active --> RecycleBin: 所有者删除
  RecycleBin --> Active: 所有者还原且未到期
  RecycleBin --> [*]: 满 30 天自动清理
  RecycleBin --> [*]: 所有者确认彻底删除
```

约束：

- 新图直接进入 `Active`。
- 只有 Active 图可被编辑、分享或通过协作者访问。
- `RecycleBin` 中图对 Guest、协作者和普通列表不可见。
- 到期清理与彻底删除都进入终止状态。

### 6.2 分享链接状态机

```mermaid
stateDiagram-v2
  [*] --> Active: 所有者生成链接
  Active --> Expired: 到达 expiresAt
  Active --> Revoked: 所有者撤销
  Expired --> [*]: 拒绝访问
  Revoked --> [*]: 拒绝访问
```

约束：

- 无有效期的链接不因时间进入 `Expired`。
- 已撤销或过期链接不得恢复；需要分享时生成新链接。
- 状态判断以数据库当前值和服务端时间为准。
- 分享访问成功后原子递增 `accessCount`。

## 7. 认证、授权与管理边界

### 7.1 认证

- 密码使用 ASP.NET Core 推荐加盐哈希实现。
- 使用服务端可撤销会话或等价机制；登出后立即删除或吊销会话。
- 不把 JWT 仅存在浏览器端作为唯一会话机制，除非实现可验证的即时吊销。
- Cookie 设置 `HttpOnly`、`SameSite`，生产环境启用 `Secure`。

### 7.2 授权

所有操作分为两层：

1. 端点级：角色/权限点是否允许该类操作。
2. 资源级：当前用户是否拥有目标资源，或是具备相应权限的协作者。

管理员边界：

- `admin.metadata_view` 只查询 `diagrams` 元数据投影。
- 不允许连接 `diagram_contents` 或 `diagram_versions`。
- 不允许借助日志、搜索、缩略图、导出、预览或缓存绕过。
- 管理员自己的图仍只获得矩阵中 Admin 列标出的能力。

### 7.3 匿名分享

分享请求允许匿名进入端点，但应用层必须校验：

1. token 哈希存在。
2. 当前时间未超过 `expiresAt`，无有效期时跳过。
3. `revokedAt` 为空。
4. 关联图处于 Active。

验证通过才返回只读内容。所有分享响应使用 `no-store`，且不得记录原 token。

## 8. 核心业务流

### 8.1 并发保存

- 保存必须使用乐观并发检查，不依赖最后写入覆盖。
- `baseVersionNo` 与 `currentVersionNo` 不一致时返回 409。
- 前端提示“放弃当前修改”或“用当前内容覆盖”。
- 覆盖是显式的第二次请求，且仍需重新校验权限。
- 保存和版本快照在同一事务中完成。

### 8.2 版本保留与回滚

- 每次成功保存插入一个不可变快照。
- 保存事务提交前保留最近 20 条，按 `createdAt` 淘汰更早快照。
- 回滚复制目标版本 XML 为新的当前版本，并插入新快照。
- 回滚不修改目标历史记录。
- 历史预览只对有读取权的所有者或协作者开放。

### 8.3 回收站

- 删除只更新图状态和 `deletedAt`、`purgeAt`。
- 30 天内允许所有者还原。
- 后台任务扫描 `purgeAt <= now` 的记录并彻底清理。
- 彻底删除必须二次确认，并记录不含 XML 的审计日志。

### 8.4 文件夹

- 文件夹属于用户，不能跨用户移动图。
- 删除文件夹时先在同一事务中把图移至根目录。
- 图移动只改变 `folderId`，不生成内容版本。

### 8.5 分享与协作者

- 分享链接、协作者管理和所有权转交都只由所有者执行。
- 编辑协作者不能分享、删除、转交或改变协作者。
- 访客无法调用编辑、导出或保存接口。
- 转交在单事务中更新所有者、移除新所有者协作者身份、将旧所有者降为编辑协作者。

## 9. draw.io 集成设计

### 9.1 选定方向

采用“自托管 draw.io 编辑器页面 + iframe + 受控 postMessage”方案。系统的 Vue 页面是唯一业务入口，draw.io iframe 只负责绘图、PNG/SVG 浏览器端导出和 XML 产生。

运行时只开放受控的 `/drawio/index.html`：

- 原始 draw.io 入口仅接受同源 iframe，且 URL 必须包含 `embed=1`。
- `teams.html`、`onedrive3.html`、其他上游 HTML 入口和 `WEB-INF` 文件不得进入运行时产物。
- 生产构建会删除未批准的 HTML 入口和 `WEB-INF`，并给唯一入口注入离线 CSP 与顶层导航防护。
- 上游完整源码仍保留在 `third_party/drawio/source`，源代码交付与运行时暴露范围相互独立。

目标通道：

```text
Vue 页面 → 取得图 XML 和版本元数据
Vue 页面 → postMessage 加载 XML 到 draw.io iframe
draw.io 用户操作 → iframe postMessage 发送 XML 或导出结果
Vue 页面 → 本系统后端保存 XML
```

禁止直接使用 draw.io 官方在线地址、在线存储或其他第三方服务。

### 9.2 技术验证门槛

在开发图业务前必须先证明：

- 断开外网后 draw.io 可加载。
- 能在 iframe 中加载已有 XML。
- 编辑后能取得未改写的 XML。
- 能导出 PNG 和 SVG。
- `.drawio` 能下载原始 XML。
- 无关菜单、帮助、插件、外部站点入口已裁剪。
- 固定版本源码、LICENSE、NOTICE、版权声明齐全。

验证步骤与结果记录在 `docs/02-tech-selection.md`。

## 10. 非功能需求

| 编号 | 质量属性 | 可验证需求 | 验证方式 |
|---|---|---|---|
| NFR-01 | 安全性 | 未登录业务 API 返回 401；Admin 访问他人图内容返回 403/404 | 自动化 API 权限矩阵测试 |
| NFR-02 | 可靠性 | 两名编辑者基于同一版本保存时仅一次成功，另一次 409，且无静默覆盖 | 并发集成测试 |
| NFR-03 | 性能效率 | 预置 1000 张图后，图列表第一页服务端响应不超过 2 秒 | 固定环境重复 20 次，记录 P95 |
| NFR-04 | 兼容性 | 最新版 Chrome、Edge 可完成创建、编辑、保存、分享；1366×768 下页面外层无横向滚动 | Playwright + 手工浏览器矩阵 |
| NFR-05 | 易用性 | 首次进入系统到首图保存完成不超过 5 次主要点击，所有空态有下一步入口 | 演示脚本点击计数 |
| NFR-06 | 可用性 | 内网断开外网时，登录、编辑、保存、分享、导出仍可完成 | 网络隔离验收 |

覆盖安全、可靠、性能、兼容、易用、可用六个方面。

## 11. 设计规范

设计实现必须建立可指认的规范编号。首版规则如下：

| 编号 | 规范 | 指认位置 |
|---|---|---|
| DS-01 | 登录后页面采用顶部栏 + 左侧导航 + 主内容区结构 | `AppShell` 布局组件 |
| DS-02 | 列表页统一为搜索区、操作区、数据表格、分页四段 | 图列表、用户、日志、回收站页面 |
| DS-03 | 数据表格默认每页 20 条 | 列表查询默认参数 |
| DS-04 | 空列表展示原因说明和主操作入口 | 每个列表的空态组件 |
| DS-05 | 加载中显示骨架或明确加载态，失败提供重试 | 页面/组件状态样式 |
| DS-06 | 表单必填项在失焦及提交时校验，错误显示在字段附近 | 表单组件与校验规则 |
| DS-07 | 彻底删除、转交所有权、撤销分享必须二次确认并说明后果 | 对应确认对话框 |
| DS-08 | 时间展示统一为 `yyyy-MM-dd HH:mm`，空值为“—” | 格式化工具 |
| DS-09 | 所有用户可见错误使用中文业务语言，不出现开发细节 | 全局错误映射 |
| DS-10 | draw.io 只保留绘图、保存、导出所需入口 | 编辑器容器和 draw.io 配置 |
| DS-11 | 颜色、字号、间距只使用设计令牌 | `frontend/src/shared/styles/tokens.css` |
| DS-12 | 1366×768 下页面外层不横向滚动，画布在编辑器内部平移 | 布局和编辑器容器 |
| DS-13 | 登录后左侧栏宽度可在 220–480px 间拖动调整并记住设置；长文件夹名称在栏内省略且不得覆盖主内容区；文件夹列表独立纵向滚动，账号区固定在侧栏底部 | `AppShell` 侧栏布局与文件夹列表 |

实现后逐条补充截图或自动化测试证据。不得删除不满足的规范，必须修界面或按变更流程修订。

## 12. 关键约束实现位置

> 当前除基础框架外，下表中的业务路径为计划位置；“实现后更新”表示尚未有代码。

| 约束 | 计划实现位置 | 当前状态 |
|---|---|---|
| 分层依赖 | `backend/tests/FlowPact.ArchitectureTests` | 已建立 |
| 端点权限 | `backend/src/FlowPact.Api/Security/PermissionPolicies.cs` + Controller 策略 | 已落地固定矩阵策略 |
| 资源权限 | `DiagramAccessGuard` + 各用例服务 | 已按 Owner/Edit/View 关系执行所有内容、保存、版本和复制授权 |
| 会话即时失效 | `user_sessions` + `SessionAuthenticationHandler` | 已实现每次请求校验、登出立即撤销 |
| 分享 token 三项校验 | `SharingService.GetSharedDiagramAsync` + 条件访问计数 | 已实现 token 哈希、有效期、撤销和 Active 图校验；成功/失败均 `no-store` |
| 原始 XML | `DiagramContent` + `DiagramRepository` | 已实现 `longtext` 原样保存/返回，无解析路径 |
| 并发保存 | `DiagramService.SaveContentAsync` + 条件更新 | 已实现 `current_version_no` 条件递增和 409 |
| 20 版保留 | `DiagramService` + `DiagramRepository.PruneVersionsAsync` | 已实现保存事务内仅保留最近 20 版 |
| 30 天清理 | `ExpiredDiagramCleanupWorker` + `DiagramMaintenanceService` | 已实现定期物理清理和到期判断 |
| 文件夹删除 | `FolderService.DeleteAsync` 事务 | 已实现图移到根目录后删除文件夹 |
| Admin 内容隔离 | `DiagramAccessGuard` + `AdministrationService.ListAdminDiagramsAsync` | 内容路径拒绝 Admin；全站元数据投影不连接内容/版本表 |
| 用户与角色管理 | `AdministrationService` + `AdminController` | 固定角色、矩阵受限授权、用户授角和最后管理员保护已实现 |
| 审计日志 | `AuditLog`、`AuditLogWriter`、`AdministrationService.ListAuditLogsAsync` | 关键操作写入，敏感键过滤，按操作人/对象/动作/时间筛选 |
| draw.io 自托管 | `third_party/drawio/source` + `DrawioEditor.vue` | 已导入并完成技术验证 |

## 13. 基础框架验收

当前阶段完成标准：

- `dotnet build FlowPact.slnx` 成功。
- `dotnet test FlowPact.slnx` 成功，架构依赖规则被执行。
- `npm run typecheck --prefix frontend` 成功。
- `npm run test --prefix frontend` 成功。
- `npm run build --prefix frontend` 成功。
- 登录、主工作台、编辑器、文件夹、共享列表和回收站的 Mock 交互可运行。
- API `/api/health` 返回 200。
- 文档中边界、测试、验收和许可证要求均可追踪。

draw.io 技术验证已经完成，证据见 `docs/02-tech-selection.md` 和测试报告。

## 14. 第一迭代实际成果

第一迭代完成结果和证据见 `docs/12-iteration-01-plan.md`：

- 领域实体、MySQL 初始迁移与固定角色/权限矩阵已落地。
- 登录、当前用户、登出和旧会话立即失效已通过真实 HTTP 测试。
- 图创建、列表、摘要、详情、原始 XML 读取/保存已通过真实 MySQL 集成测试。
- 保存同时完成条件版本递增、当前内容更新、快照插入和 20 版裁剪。
- Admin 不能读取或保存他人图内容。
- Vue 在 HTTP 模式下通过真实后端完成登录、创建、打开和保存。

第一迭代结束时尚未实现、不得在当时视为已完成的模块：文件夹写操作、版本预览/回滚、回收站、分享与协作者、所有权转交、用户角色管理、审计日志、导入导出业务接线。

## 15. 第二迭代实际成果

第二迭代完成结果和证据见 `docs/13-iteration-02-plan.md`：

- 文件夹新增、重命名、删除和唯一名称约束；删除时在事务内把图移回根目录。
- 图重命名、移动和复制，移动不产生新内容版本。
- 回收站列表、30 天内还原、二次确认彻底删除和到期后台物理清理。
- 版本列表不加载 XML，历史版本预览原样返回，回滚生成新版本并保留最近 20 版。
- Admin 矩阵留空规则保持：Admin 不能还原自己的图，也不能操作他人图。
- 前端增加版本历史弹窗、原始内容预览和回滚操作，并通过真实 HTTP 浏览器链路验证。

随着后续迭代完成，第 14 节中列出的文件夹、版本、回收站、分享、协作者、管理后台和审计日志均已转为已实现；导入导出业务接线和最终验收仍未完成。

## 16. 第三迭代实际成果

第三迭代完成结果和证据见 `docs/14-iteration-03-plan.md`：

- `ShareLink`、`DiagramCollaborator` 领域和迁移；token 仅存 SHA-256 哈希。
- 分享链接生成、有效期、撤销、状态查询、访问次数和 Guest 只读访问。
- 成功、过期、撤销、伪造 token 等分享响应全部禁用缓存。
- View/Edit 协作者 CRUD 和跨所有图用例的资源授权。
- Admin 不能加入他人图协作者；所有他人图内容路径继续返回不可见。
- 所有权转交单事务完成，旧主降为 Edit，新主移除旧协作者关系，图移回根目录。
- 前端新增 Guest 只读页、分享状态、链接管理、协作者管理和所有权转交界面。

至此个人图、分享与协作主链路已经闭环；该迭代结束时尚待管理后台、审计、导入导出和最终验收。

## 17. 第四迭代实际成果

第四迭代完成结果和证据见 `docs/15-iteration-04-plan.md`：

- A1 修改密码：当前会话保留，其他会话撤销，旧密码立即失效。
- A2 用户列表/检索/新增/停用/重置密码和详情。
- A3 三类内置角色只读维护，不允许增删。
- A4 角色授权只能调整原矩阵已授权单元格，任何补满留空请求返回 400。
- A5 用户授角即时生效；Guest 不可作为账号角色；最后管理员不可停用或降级。
- A6 操作日志覆盖账号、图和分享协作关键动作，自动过滤 password/token/xml/content 键。
- 管理员全站图元数据只返回标题、所有者、大小、状态和时间，不加载 XML 或版本。
- 前端新增修改密码入口和统一管理后台，覆盖用户、角色授权、日志和图元数据。

至此题目 A–E 主链路及管理边界均已落地；当时剩余 F 导入导出、最终类图、性能与离线验收。

## 18. 第五迭代交付收尾

第五迭代完成情况见 `docs/16-iteration-05-plan.md`：

- 实现真实 `.drawio` 导入，限制 5 MB，保留原文并生成第 1 版。
- 实现原始 XML 后端导出，Owner/Edit 可下载，View 返回 403，Admin 他人图返回 404。
- 导出按钮由 `canExport` 控制，PNG/SVG 与 `.drawio` 不再绕过角色权限。
- 补齐独立 `/api/search/diagrams`，只返回当前用户有权访问的元数据。
- 前端默认 API 模式改为 HTTP；Mock 仅由显式配置或测试配置启用。
- 生成三张最终 UML 类图 SVG/PNG 及可重复脚本。
- 更新验收、第三方依赖和交付说明。

本轮按要求没有执行或伪造性能、兼容性、物理断网与部署验收；这些仍在测试报告中保持未执行。
