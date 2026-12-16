# FlowPact

FlowPact 是《.NET 平台技术》期末大作业“在线流程图管理系统”的工程仓库。目标范围、权限边界、业务规则和验收口径来自上级目录中的 `第二题 在线流程图管理系统.md`。

## 当前状态

当前提交已经完成 A–F 全部业务主链路与最终类图；性能、物理断网和生产部署仍需单独验收：

- ASP.NET Core 分层、领域模型、EF Core/MySQL 初始迁移和架构依赖测试
- PBKDF2 加盐密码、服务端可撤销会话、登录/登出/当前用户
- 三类角色与 11 个权限点的固定迁移种子、端点权限策略和自有图资源校验
- 图创建、列表、摘要、详情、原始 XML 读取/保存、409 乐观并发和 20 版保留
- 文件夹 CRUD、图重命名/移动/复制、回收站、30 天清理和版本预览/回滚
- 编辑器历史版本查看与回滚交互
- 只读分享链接、Guest 页面、View/Edit 协作者、所有权转交和禁止缓存
- 分享与协作管理界面，包括链接状态、访问次数、协作者权限和撤销
- 修改密码、用户管理、固定角色与矩阵受限授权、用户授角、审计日志和管理员元数据后台
- `.drawio` 真实导入、原始 XML 后端导出和独立搜索端点
- Vue 3 + TypeScript 前端骨架
- draw.io v32.8.3 完整源码、许可证和同源静态托管
- iframe `postMessage` 保存与 PNG/SVG/.drawio 导出通道
- 登录、主工作台、文件夹、共享列表、编辑器、搜索分页和回收站交互
- TypeScript API 客户端：默认连接真实 HTTP，Mock 仅在显式开发/测试配置启用
- MySQL 本地开发编排文件
- 需求边界、设计、技术选型、测试、验收和 AI 使用文档

## 目录

```text
backend/
├─ src/
│  ├─ FlowPact.Api/
│  ├─ FlowPact.Application/
│  ├─ FlowPact.Domain/
│  └─ FlowPact.Infrastructure/
└─ tests/
   ├─ FlowPact.ArchitectureTests/
   └─ FlowPact.Api.IntegrationTests/
frontend/
docs/
third_party/drawio/
```

## 环境要求

- .NET SDK 10.0.100 或兼容的较新 10.0 特性带
- Node.js 20 以上，当前基线使用 Node.js 24
- npm 10 以上
- MySQL 8.4 或 Docker Desktop
- Microsoft Edge 最新稳定版，用于 Playwright E2E

## 后端

```powershell
docker compose up -d mysql
dotnet restore FlowPact.slnx
dotnet build FlowPact.slnx
dotnet test FlowPact.slnx
dotnet run --project backend/src/FlowPact.Api
```

开发端口默认为 `http://localhost:5080`，健康检查地址为 `GET /api/health`。
开发环境启动时自动应用迁移并创建 `user/user123`、`admin/admin123` 演示账号。真实 HTTP 集成测试连接独立 `flowpact_test` 数据库。

## 前端

```powershell
npm install --prefix frontend
npm run dev --prefix frontend
npm run typecheck --prefix frontend
npm run test --prefix frontend
npm run test:e2e --prefix frontend
npm run build --prefix frontend
```

真实 API 浏览器链路需先启动 ASP.NET Core 后端，再执行：

```powershell
npm run test:e2e:real --prefix frontend
```

API 端点测试矩阵见 `docs/11-api-test-cases.md`。前端 Mock、HTTP 客户端和端点覆盖门禁可通过：

```powershell
npm run test --prefix frontend
```

开发地址默认为 `http://localhost:5173`。

前端默认连接真实 ASP.NET Core 后端，开发演示账号：

```text
账号：user
密码：user123
```

Vite 开发服务器会把同源 `/api` 请求代理到 `http://127.0.0.1:5080`，因此按上面的命令直接启动即可。若本地后端改用了其他地址，可在启动前端前设置 `VITE_API_PROXY_TARGET`；不需要再手动设置 `VITE_API_BASE_URL`。

如需纯前端演示，可在本地环境显式设置 `VITE_API_MODE=mock`。Mock 数据保存在浏览器 `localStorage`，侧边栏可重置。自动化测试通过 `.env.test` 或 Playwright 配置显式启用 Mock。

开发模式下可访问 `http://localhost:5173/dev/drawio` 检查自托管编辑器。该验证页不会出现在生产路由中。

## 数据库

在仓库根目录复制 `.env.example` 为 `.env`，然后运行：

```powershell
docker compose up -d mysql
```

MySQL 首次启动时会同时创建 `flowpact_test` 集成测试库。业务迁移位于 `backend/src/FlowPact.Infrastructure/Persistence/Migrations`，启动配置 `Database:ApplyMigrations=true` 时自动应用；演示账号仅由开发或测试配置显式开启。

## 开工前必读

- [文档索引](docs/README.md)
- [需求边界与不可突破约束](docs/00-requirements-boundaries.md)
- [总体设计](docs/01-design.md)
- [技术选型说明](docs/02-tech-selection.md)
- [测试计划](docs/03-test-plan.md)
- [测试用例](docs/04-test-cases.md)
- [验收演示脚本](docs/06-acceptance-demo.md)

## 第三方代码

draw.io 已固定为上游 `v32.8.3`，完整源码位于 `third_party/drawio/source`。来源、许可证和验证记录见 [draw.io 目录说明](third_party/drawio/README.md) 与 [第三方代码与许可证](docs/08-third-party-licenses.md)。

## AI 使用

AI 参与范围和人工判断记录见 [AI 使用声明](docs/07-ai-usage.md)。该文件必须随开发持续更新。
