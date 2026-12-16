# 技术选型说明

> 状态：方案已选；draw.io v32.8.3 自托管集成验证通过

## 1. draw.io 集成方式

**选定方案：** 固定上游版本的 draw.io 源码自托管，由 Vue 编辑器容器通过 iframe 加载，并使用受控 `postMessage` 协议传输原始 XML、保存事件和浏览器端导出结果。系统后端仍是唯一图数据持久化通道。

### 方案对比

| 方案 | 优点 | 主要问题 | 结论 |
|---|---|---|---|
| A. 自托管 draw.io + iframe + `postMessage` | 保留完整绘图能力；版本固定；离线可控；本系统可裁剪菜单；导出位于浏览器端 | 需验证通信协议、消息来源校验、构建产物和许可证；iframe 样式需协调 | 采用 |
| B. 修改 draw.io 源码形成深度定制前端 | 对菜单和生命周期控制最直接 | 升级与维护成本高，容易污染上游源码；仍需实现同样数据通道；许可证与交付复杂度更高 | 不采用 |

选择 A 的原因是它同时满足题目要求的完整源码交付、自托管、后端数据通道和浏览器端 PNG/SVG 导出。iframe 边界也使系统业务界面与第三方编辑器保持清晰分离。

## 2. 版本与验证

当前状态：**已导入并验证 draw.io `v32.8.3`。**

| 项目 | 记录 |
|---|---|
| 上游仓库 | `https://github.com/jgraph/drawio` |
| 标签 | `v32.8.3` |
| 提交 | `9d42d1cbb3b3043971f8fbebf5b2e932db154897` |
| 完整源码 | `third_party/drawio/source/` |
| 许可证 | Apache License 2.0；图标、模具、模板和商标另有上游条款 |
| 运行方式 | Vite 同源映射 `/drawio/`，生产构建复制到 `dist/drawio/` |
| 数据方式 | iframe + JSON `postMessage`，原始 XML 经父页面处理 |

已在 Edge 无头浏览器验证：

1. 自托管 draw.io 可加载。
2. 初始 XML 可加载，保存事件可返回原始 XML。
3. PNG、SVG、`.drawio` 三种导出均产生下载。
4. 文件、其它、帮助菜单不可见。
5. AI、分享、插件、外部站点等入口通过 configure 配置关闭或隐藏。
6. 浏览器运行期请求中没有外部主机请求。
7. 直接访问原始 `index.html`、`teams.html`、`onedrive3.html` 和 `WEB-INF` 文件均被拒绝。
8. 生产构建的 draw.io 运行时只包含一个受控 `index.html`，且注入离线 CSP 与顶层导航防护。

自动化命令：`npm run test:e2e --prefix frontend`。截图位于 `docs/evidence/drawio-editor.png`。

## 3. 已知局限与风险

- iframe 通信必须校验消息来源和消息类型，避免接受任意页面消息。
- 上游 draw.io 的嵌入参数和消息协议可能随版本变化，因此版本已固定为 `v32.8.3`，升级必须重跑全部集成验收。
- 浏览器端 PNG/SVG 导出依赖编辑器前端能力，需验证目标浏览器和复杂图内容。
- draw.io 自托管构建可能包含仅在官方环境支持的可选能力；任何依赖外部服务的功能都必须关闭或移除。
- 上游 webapp 只能作为第三方源码保存，不能将整个目录直接公开；运行时必须使用受限入口和构建裁剪。
- 当前直接使用上游标签中的 webapp 资源，未执行 Java/Maven 构建；如修改上游源码，必须补充可复现构建流程。

## 4. 其他技术选择

| 项目 | 选择 | 理由 |
|---|---|---|
| 服务端 | ASP.NET Core / .NET 10 | 题目要求 ASP.NET Core；当前环境已安装 SDK 与运行时 |
| 前端 | Vue 3 + TypeScript + Vite | 类型约束、组件化与现代构建支持 |
| UI 组件 | Element Plus | 现代组件库，便于统一表单、列表、反馈和空态 |
| 数据库 | MySQL 8.4 | 与 EF Core 配合成熟，Docker 本地环境易复现 |
| 后端测试 | xUnit | 与 ASP.NET Core 测试链兼容 |
| 浏览器测试 | Vitest + Playwright | 分别覆盖组件行为和完整浏览器流程 |

## 5. 运行环境与启动

环境：

- .NET SDK 10.0.100 以上
- Node.js 20 以上
- npm 10 以上
- MySQL 8.4 或 Docker
- Microsoft Edge 最新稳定版，用于当前 Playwright E2E

启动：

```powershell
docker compose up -d mysql
npm install --prefix frontend
dotnet run --project backend/src/FlowPact.Api
npm run dev --prefix frontend
npm run test:e2e:real --prefix frontend
```

后端默认地址 `http://localhost:5080`，健康检查 `GET /api/health`；前端默认地址 `http://localhost:5173`。Vite 开发服务器将同源 `/api` 代理到 `http://127.0.0.1:5080`，可用 `VITE_API_PROXY_TARGET` 覆盖。前端默认使用真实 HTTP 模式，Mock 必须显式设置 `VITE_API_MODE=mock`；Playwright 默认回归配置会自动启用 Mock，真实 E2E 配置使用 HTTP。
