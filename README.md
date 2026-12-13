# FlowPact

FlowPact 是《.NET 平台技术》期末大作业“在线流程图管理系统”的工程仓库。目标范围、权限边界、业务规则和验收口径来自上级目录中的 `第二题 在线流程图管理系统.md`。

## 当前状态

当前提交包含基础工程骨架、draw.io 自托管集成、用户端前端 Mock 和 API 契约，不包含 ASP.NET Core 业务端点与数据库持久化：

- ASP.NET Core 分层解决方案与架构依赖测试
- Vue 3 + TypeScript 前端骨架
- draw.io v32.8.3 完整源码、许可证和同源静态托管
- iframe `postMessage` 保存与 PNG/SVG/.drawio 导出通道
- 登录、主工作台、文件夹、共享列表、编辑器、搜索分页和回收站交互
- 可切换的 TypeScript API 客户端：默认浏览器内 Mock，配置后接真实 HTTP API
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
   └─ FlowPact.ArchitectureTests/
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
dotnet restore FlowPact.slnx
dotnet build FlowPact.slnx
dotnet test FlowPact.slnx
dotnet run --project backend/src/FlowPact.Api
```

开发端口默认为 `http://localhost:5080`，健康检查地址为 `GET /api/health`。

## 前端

```powershell
npm install --prefix frontend
npm run dev --prefix frontend
npm run typecheck --prefix frontend
npm run test --prefix frontend
npm run test:e2e --prefix frontend
npm run build --prefix frontend
```

API 端点测试矩阵见 `docs/11-api-test-cases.md`。前端 Mock、HTTP 客户端和端点覆盖门禁可通过：

```powershell
npm run test --prefix frontend
```

开发地址默认为 `http://localhost:5173`。

前端默认启用 Mock API，演示账号：

```text
账号：user
密码：user123
```

Mock 数据保存在浏览器 `localStorage`，侧边栏可重置。若要连接 ASP.NET Core 后端，将 `frontend/.env.example` 中的 `VITE_API_MODE` 改为 `http`。

开发模式下可访问 `http://localhost:5173/dev/drawio` 检查自托管编辑器。该验证页不会出现在生产路由中。

## 数据库

在仓库根目录复制 `.env.example` 为 `.env`，然后运行：

```powershell
docker compose up -d mysql
```

当前仅启动本地 MySQL，不包含数据库迁移或种子数据。后续迁移必须在 `backend/src/FlowPact.Infrastructure` 中实现，并遵守 `docs/09-database.md`。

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
