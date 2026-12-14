# API 接口测试用例

> 状态：完整契约已实现；全部业务端点在真实 HTTP/MySQL 集成测试中有覆盖
>
> 依据：`docs/10-api-contract.md`、`docs/00-requirements-boundaries.md`

## 1. 执行边界

本文件为 `docs/10-api-contract.md` 中每个 API 端点建立正向与失败用例。失败用例至少覆盖以下类别中的适用项：

- 未登录、会话失效、停用账号：401。
- 角色或权限点缺失：403。
- 非所有者、非协作者、Admin 读取他人内容：403 或 404，不能泄露资源存在性。
- 字段缺失、格式错误、非法枚举：400。
- 资源不存在、不可见、已删除：404。
- 并发版本冲突：409。
- 分享链接过期、撤销或无效：410 或 404。
- 内容超过 5 MB：413。
- 可缓存响应、开发细节泄露、XML 被解析或重写：安全断言失败。

当前完整契约端点均通过 `FlowPact.Api.IntegrationTests` 执行真实 HTTP/MySQL 验证；Mock 结果仍不得代替后端证据。可执行的 Mock API 和 HTTP 客户端测试位于：

- `frontend/src/api/mock-api.spec.ts`
- `frontend/src/api/http-api.spec.ts`
- `frontend/src/api/api-contract-coverage.spec.ts`

## 2. 通用与认证

| 用例 | 端点 | 正向用例 | 失败用例 |
|---|---|---|---|
| API-GEN-01 | `GET /api/health` | 返回 200、稳定服务标识 | 非 GET 返回 405；响应不包含版本、连接串、端口或堆栈 |
| API-AUTH-01 | `POST /api/auth/login` | 正确账号建立可撤销会话；响应仅含用户、角色、权限点 | 错误密码/停用账号/不存在账号均稳定拒绝且不泄露账号存在性；缺字段 400；已有会话策略正确 |
| API-AUTH-02 | `POST /api/auth/logout` | 登出成功；后续请求旧 Cookie 立即失效 | 未登录 401；登出后重放旧会话 401；重复登出不产生有效会话 |
| API-AUTH-03 | `PUT /api/auth/password` | 正确旧密码修改成功；旧密码失效、新密码可登录 | 未登录 401；旧密码错误 400；弱密码 400；不得返回密码哈希 |
| API-AUTH-04 | `GET /api/auth/me` | 返回当前用户、三类角色之一和矩阵内权限点 | 无会话/伪造会话/登出后 401；响应不得含密码哈希、敏感配置 |

## 3. 管理接口

| 用例 | 端点 | 正向用例 | 失败用例 |
|---|---|---|---|
| API-ADM-01 | `GET /api/admin/users` | Admin 按用户名检索、分页、空态正确 | 未登录 401；User 403；非法分页 400；不返回密码哈希 |
| API-ADM-02 | `POST /api/admin/users` | Admin 新增有效用户并授予单一角色 | User 403；重复用户名 400；非法角色/弱密码 400；事务失败不产生半成品 |
| API-ADM-03 | `GET /api/admin/users/{id}` | Admin 查看目标用户元数据和角色 | User 403；不存在 404；响应不得含密码哈希 |
| API-ADM-04 | `PUT /api/admin/users/{id}/status` | Admin 停用/启用用户；停用后旧会话失效 | User 403；不存在 404；非法状态 400；不能产生未定义状态 |
| API-ADM-05 | `POST /api/admin/users/{id}/reset-password` | Admin 重置密码；目标旧密码和既有会话失效 | User 403；不存在 404；弱密码 400；日志不得记录明文或新密码 |
| API-ADM-06 | `GET /api/admin/roles` | 只返回 Guest、User、Admin 三类内置角色 | 未登录 401；User 403；不存在任何新增/删除角色入口；角色名称不得变化 |
| API-ADM-07 | `PUT /api/admin/roles/{id}/permissions` | 仅能在 11 个权限点内调整合法角色授权 | User 403；非法角色 404；矩阵外权限 400；不得补满留空格；不得增删权限点 |
| API-ADM-08 | `PUT /api/admin/users/{id}/role` | Admin 为用户授予 User/Admin 角色之一，并即时影响权限 | User 403；不存在用户 404；Guest/非法角色 400；不得产生多角色或 Guest 账号 |
| API-ADM-09 | `GET /api/admin/diagrams` | Admin 只得到标题、创建者、大小、创建/更新时间等元数据 | 未登录 401；User 403；响应和查询计划不得连接 XML/版本表；不得含缩略图、分享 token、XML |
| API-ADM-10 | `GET /api/admin/logs` | Admin 按操作人、对象、时间筛选；分页正确 | User 403；非法时间范围 400；响应不含密码、Cookie、分享原 token、完整 XML、连接串 |

## 4. 图文档

| 用例 | 端点 | 正向用例 | 失败用例 |
|---|---|---|---|
| API-DIA-01 | `GET /api/diagrams` | 仅返回当前用户拥有或获授权的 Active 图；scope、搜索、时间、文件夹、排序、分页正确 | 未登录 401；非法 page/pageSize/date/sort 400；不得泄露他人私有图；列表不得加载或返回 XML |
| API-DIA-02 | `GET /api/diagrams/summary` | 统计当前用户有权 Active 图的数量和最近更新时间 | 未登录 401；不得统计他人私有图或回收站图 |
| API-DIA-03 | `POST /api/diagrams` | 用户创建私有图，版本为 1，可进入编辑器 | 未登录 401；缺少 `diagram.create` 403；空/超长标题 400；不存在或他人文件夹 404 |
| API-DIA-04 | `GET /api/diagrams/{id}` | 所有者、View/Edit 协作者取得元数据和能力标记 | 未登录 401；无关用户/Admin 403 或 404；已删除/不存在 404；不得含 XML |
| API-DIA-05 | `GET /api/diagrams/{id}/content` | 所有者、View/Edit 协作者取回原样 XML 和当前版本 | 未登录 401；无关用户/Admin 403 或 404；回收站图 404；响应不得被缓存 |
| API-DIA-06 | `PUT /api/diagrams/{id}/content` | 所有者或 Edit 协作者基于当前版本保存；XML 字节原样存储；生成新快照 | 未登录 401；View 协作者、无关用户、Admin 他人图 403/404；旧 baseVersion 409；超过 5 MB 413；不得解析/格式化/裁剪 XML |
| API-DIA-07 | `PATCH /api/diagrams/{id}` | 所有者重命名或移动；移动不生成内容版本 | 未登录 401；Edit 协作者、Admin 他人图 403/404；空标题 400；不存在/他人文件夹 404；删除图 404 |
| API-DIA-08 | `POST /api/diagrams/{id}/copy` | 有读取权用户复制；副本归操作者、独立 ID 和版本 | 未登录 401；无关用户/Admin 他人图 403/404；已删除 404；原图内容和所有者关系不被改变 |
| API-DIA-09 | `DELETE /api/diagrams/{id}` | 所有者删除进入回收站，记录 30 天 `purgeAt` | 未登录 401；Edit/View 协作者、Admin 他人图 403/404；重复删除 404；不得物理删除 |
| API-DIA-10 | `POST /api/diagrams/import` | 有创建权限用户导入 `.drawio`，内容原样保存，归属操作者 | 未登录 401；缺少 `diagram.create` 403；空内容 400；超过 5 MB 413；非法文件夹 404；不得解析或重写 XML |
| API-DIA-11 | `GET /api/diagrams/{id}/export/drawio` | 所有者或 Edit 协作者下载原始 XML | 未登录 401；View 协作者、Guest、Admin 他人图按权限拒绝；已删除 404；下载内容与保存字节一致 |

## 5. 文件夹与搜索

| 用例 | 端点 | 正向用例 | 失败用例 |
|---|---|---|---|
| API-FLD-01 | `GET /api/folders` | 只返回当前用户文件夹及 Active 图数量 | 未登录 401；不得返回他人文件夹或已删除图计数 |
| API-FLD-02 | `POST /api/folders` | 当前用户创建文件夹，名称去首尾空格 | 未登录 401；空/超长/同名名称 400；不得跨用户判重或写入 |
| API-FLD-03 | `PATCH /api/folders/{id}` | 所有者重命名自己的文件夹 | 未登录 401；操作他人文件夹 403/404；不存在 404；同名 400 |
| API-FLD-04 | `DELETE /api/folders/{id}` | 所有者删除文件夹，并在同一事务把图移至根目录 | 未登录 401；操作他人文件夹 403/404；不存在 404；任一步失败全部回滚，图不得删除 |
| API-SEA-01 | `GET /api/search/diagrams` | 按标题、创建时间范围、文件夹组合搜索，仅返回当前用户有权 Active 图 | 未登录 401；非法日期/分页 400；搜索他人私有图不可见；Admin 不得搜索内容；响应不含 XML |

## 6. 版本与回收站

| 用例 | 端点 | 正向用例 | 失败用例 |
|---|---|---|---|
| API-VER-01 | `GET /api/diagrams/{id}/versions` | 所有者/协作者取得最近至多 20 个快照元数据 | 未登录 401；非协作者 403/404；已删除 404；列表不得含完整 XML |
| API-VER-02 | `GET /api/diagrams/{id}/versions/{versionNo}/preview` | 所有者/协作者预览目标历史版本原样 XML | 未登录 401；非协作者 403/404；版本不存在 404；不得把预览结果写回当前内容 |
| API-VER-03 | `POST /api/diagrams/{id}/versions/{versionNo}/restore` | 所有者/Edit 协作者回滚，生成新版本和快照 | 未登录 401；View 协作者、非协作者 403/404；版本不存在 404；旧快照不得被改写；不得跳过 20 版保留策略 |
| API-REC-01 | `GET /api/recycle-bin` | 只返回当前用户回收站图及删除/清理时间 | 未登录 401；不得包含协作者、访客或他人图；不得返回 XML |
| API-REC-02 | `POST /api/recycle-bin/{id}/restore` | 所有者在 30 天内还原图并恢复编辑 | 未登录 401；非所有者 403/404；不存在/已到期清理 404/410；Admin 矩阵留空 403；重复还原 404/400 |
| API-REC-03 | `DELETE /api/recycle-bin/{id}` | 所有者二次确认后物理删除并返回 204 | 未登录 401；非所有者 403/404；确认标题不匹配 400；不存在 404；失败时图仍保留 |

## 7. 分享、协作者与所有权

| 用例 | 端点 | 正向用例 | 失败用例 |
|---|---|---|---|
| API-SHR-01 | `POST /api/diagrams/{id}/share-links` | 所有者生成只读链接；可设/不设有效期；原 token 只返回一次，数据库只存哈希 | 未登录 401；Edit 协作者 403；Admin 矩阵留空 403；无效过期时间 400；响应不得缓存或记录原 token |
| API-SHR-02 | `DELETE /api/diagrams/{id}/share-links/{linkId}` | 所有者撤销自己的链接；撤销后立即拒绝访问 | 未登录 401；Edit 协作者、Admin 403；链接不属于该图/不存在 404；撤销后不得恢复 |
| API-SHR-03 | `GET /api/diagrams/{id}/sharing` | 所有者查看链接状态、协作者清单和访问次数 | 未登录 401；Edit 协作者/Admin 403；响应不含 token 原值或 XML |
| API-SHR-04 | `GET /api/shared/{token}` | 有效、未过期、未撤销链接匿名只读返回图和 XML；访问次数原子递增 | 不存在 token 404；过期/撤销/删除图拒绝；所有成功和失败响应均 `no-store`；不得泄露资源存在性；不得提供写操作 |
| API-COL-01 | `GET /api/diagrams/{id}/collaborators` | 所有者查看 view/edit 协作者清单 | 未登录 401；Edit/View 协作者 403；已删除图 404；不得返回他人私有协作者数据 |
| API-COL-02 | `POST /api/diagrams/{id}/collaborators` | 所有者添加有效用户为 view 或 edit 协作者 | 未登录 401；Edit 协作者/Admin 403；用户不存在/停用 400/404；所有者本人 400；重复关系 409/400 |
| API-COL-03 | `PATCH /api/diagrams/{id}/collaborators/{userId}` | 所有者把协作者权限改为 view 或 edit | 未登录 401；Edit 协作者/Admin 403；非法权限 400；关系不存在 404 |
| API-COL-04 | `DELETE /api/diagrams/{id}/collaborators/{userId}` | 所有者移除协作者，权限立即失效 | 未登录 401；Edit 协作者/Admin 403；关系不存在 404；不得误删所有者 |
| API-TRF-01 | `POST /api/diagrams/{id}/transfer` | 所有者转交给有效用户；新所有者唯一；旧所有者变 Edit 协作者，单事务完成 | 未登录 401；Edit 协作者/Admin 矩阵留空 403；目标不存在/停用 400/404；目标已是所有者 400；任一步失败全部回滚 |

## 8. 自动化覆盖映射

| 自动化测试 | 覆盖范围 | 说明 |
|---|---|---|
| `mock-api.spec.ts` | 前端已声明的 21 个 API 方法 | 覆盖正常、401、403、404、400、409、413、文件夹原子移动和回收站二次确认 |
| `http-api.spec.ts` | HTTP 方法、路径、查询参数、请求体、204 和 Problem Details | 使用 `fetch` 假服务验证客户端契约，不证明后端业务正确 |
| `api-contract-coverage.spec.ts` | 本文件与 `docs/10-api-contract.md` 的端点一一对应 | 任一 API 端点缺少本文件中的测试行时测试失败 |
| `FlowPact.Api.IntegrationTests` | 第一迭代认证与图文档核心端点 | 真实 MySQL 8.4 + WebApplicationFactory；当前 13 个测试通过，覆盖登录/登出、统一拒绝、权限矩阵、创建/列表/详情/读取、保存、5 MB 原文、409、并发、20 版保留、输入校验和 Admin 越权 |

## 9. 第一迭代执行映射

| 用例 | 端点 | 当前执行结果 | 证据/说明 |
|---|---|---|---|
| API-GEN-01 | `GET /api/health` | 通过 | 非 GET 返回 405；故障响应不返回堆栈或连接信息 |
| API-AUTH-01 | `POST /api/auth/login` | 通过 | 错误密码、未知账号、停用账号统一返回 401 |
| API-AUTH-02 | `POST /api/auth/logout` | 通过 | 登出后重放旧 Cookie 返回 401 |
| API-AUTH-04 | `GET /api/auth/me` | 通过 | 伪造或撤销会话返回 401；不得泄露密码哈希 |
| API-DIA-01 | `POST /api/diagrams` | 通过 | 空标题返回 400；非所有者返回 404 |
| API-DIA-02 | `PUT /api/diagrams/{id}/content` | 通过 | 409、并发、5 MB、413 和 20 版裁剪均通过 |
| API-FLD-01 | `POST /api/folders` | 第二迭代通过 | 重名返回 400；跨所有者操作返回 404 |
| API-DIA-03 | `PATCH/DELETE /api/diagrams/{id}` | 第二迭代通过 | 非所有者返回 404；非法状态不得写入 |
| API-DIA-04 | `POST /api/diagrams/{id}/copy` | 第二迭代通过 | 源内容不变；非所有者返回 404 |
| API-VER-01 | `GET /api/diagrams/{id}/versions` | 第二迭代通过 | 列表不加载 XML；非所有者返回 404 |
| API-VER-02 | `GET /api/diagrams/{id}/versions/{versionNo}/preview` | 第二迭代通过 | 历史版本不存在返回 404；不得改写当前内容 |
| API-VER-03 | `POST /api/diagrams/{id}/versions/{versionNo}/restore` | 第二迭代通过 | 非所有者返回 404；不得改写目标快照或跳过 20 版限制 |
| API-REC-01 | `GET /api/recycle-bin` | 第二迭代通过 | 只返回本人回收站；不得暴露 XML 或他人图 |
| API-REC-02 | `POST /api/recycle-bin/{id}/restore` | 第二迭代通过 | Admin 返回 403；过期/越权返回 404 |
| API-REC-03 | `DELETE /api/recycle-bin/{id}` | 第二迭代通过 | 确认不匹配返回 400；不存在返回 404 |
| API-SHR-01 | `POST /api/diagrams/{id}/share-links` | 第三迭代通过 | 非所有者/Admin 返回 403 或 404；原 token 只返回一次且数据库仅存哈希 |
| API-SHR-02 | `DELETE /api/diagrams/{id}/share-links/{linkId}` | 第三迭代通过 | 非所有者 404；撤销后立即返回 410 |
| API-SHR-03 | `GET /api/diagrams/{id}/sharing` | 第三迭代通过 | 非所有者 404；响应不含 token 原值或 XML |
| API-SHR-04 | `GET /api/shared/{token}` | 第三迭代通过 | 伪造 404、过期/撤销/回收站 410；成功失败均 `no-store` |
| API-COL-01 | `GET /api/diagrams/{id}/collaborators` | 第三迭代通过 | 非所有者 404 |
| API-COL-02 | `POST /api/diagrams/{id}/collaborators` | 第三迭代通过 | Admin/停用/本人/重复均返回 400 |
| API-COL-03 | `PATCH /api/diagrams/{id}/collaborators/{userId}` | 第三迭代通过 | 非所有者 404；非法权限返回 400 |
| API-COL-04 | `DELETE /api/diagrams/{id}/collaborators/{userId}` | 第三迭代通过 | 非所有者 404；移除后内容路径立即不可见 |
| API-TRF-01 | `POST /api/diagrams/{id}/transfer` | 第三迭代通过 | 非所有者 404；Admin/停用/本人目标返回 400 |
| API-AUTH-03 | `PUT /api/auth/password` | 第四迭代通过 | 当前密码错误或新密码不合规返回 400；旧密码和其他会话失效 |
| API-ADM-01/03 | `GET /api/admin/users` | 第四迭代通过 | 未登录 401；User 403；分页与搜索正确且不返回密码哈希 |
| API-ADM-02 | `POST /api/admin/users` | 第四迭代通过 | User 403；重复用户名、弱密码和非法角色返回 400 |
| API-ADM-04/05 | `PUT /api/admin/users/{id}/status` | 第四迭代通过 | 停用/重置密码后旧会话 401；User 403 |
| API-ADM-06/07 | `PUT /api/admin/roles/{id}/permissions` | 第四迭代通过 | User 403；矩阵外权限或留空格授予返回 400 |
| API-ADM-08 | `PUT /api/admin/users/{id}/role` | 第四迭代通过 | Guest 返回 400；角色变化在下一次请求即时生效 |
| API-ADM-09 | `GET /api/admin/diagrams` | 第四迭代通过 | User 403；响应不得含 XML/版本；Admin 直接读内容仍 404 |
| API-ADM-10 | `GET /api/admin/logs` | 第四迭代通过 | User 403；日志不含密码/XML/token；按动作和对象筛选正确 |
| API-DIA-10 | `POST /api/diagrams/import` | 第五迭代通过 | 非法后缀/空内容 400；超过 5 MB 413；原文与第 1 版快照一致 |
| API-DIA-11 | `GET /api/diagrams/{id}/export/drawio` | 第五迭代通过 | Owner/Edit 下载原文；View 403；Admin 他人图 404；匿名 401 |
| API-SEA-01 | `GET /api/search/diagrams` | 第五迭代通过 | 未登录 401、User 非法参数 400；Admin 搜索他人图返回不可见结果且不得含 XML |

## 10. 第三迭代 M4 专项结论

匿名分享直接判零红线已有自动化证据：`SharingTests` 对不存在、过期、撤销和回收站图分别执行匿名访问，并断言 404/410、`Cache-Control: no-store` 及稳定错误码；成功访问同时断言数据库没有原 token。协作者和所有权测试覆盖 View/Edit、Admin 隔离、旧主人降级、新主人协作者移除和文件夹归位。

## 11. 第四迭代 M5 专项结论

`AdminAndSecurityTests` 覆盖 A1–A6 与管理员元数据边界：

- 修改密码后当前会话保留，另一会话与旧密码立即失效。
- 停用账号和重置密码均撤销目标既有会话。
- 角色权限只允许原矩阵已授权单元格，Admin 补填 `diagram.share` 得到 400。
- 角色权限和用户授角在下一次请求立即反映到 Claims。
- 日志查询按动作和对象过滤，响应与数据库详情均不含密码或完整 XML。
- 管理员全站元数据响应不含 XML/版本，Admin 直接读取他人内容仍返回 404。

## 12. 第五迭代契约补齐结论

`ImportExportSearchTests` 补齐设计契约最后三个真实端点：

- `.drawio` 导入保留原始字符串并生成第 1 版快照，超限返回 413。
- 原始 XML 导出按 Owner/Edit 资源权限判断，View 返回 403、Admin 他人图返回 404、匿名返回 401。
- 独立搜索端点复用当前用户可见范围，响应只包含元数据。

每个后续端点在实现时必须把本文件对应行从“契约”推进为“真实集成测试通过”，并同步更新测试报告。
