# FlowPact 测试报告

> 状态：A–F 功能契约、自动化回归和交付物收尾完成；非功能实测与部署按用户要求未执行

## 1. 构建信息

| 项目 | 实际值 |
|---|---|
| 测试日期 | 2026-12-15；开发代理增量验证 2026-12-16 |
| .NET SDK | 10.0.402 |
| Node.js / npm | 24.14.1 / 11.11.0 |
| MySQL | 8.4（Docker，测试库 `flowpact_test`） |
| 浏览器 | Playwright 1.66.0 + 本机 Microsoft Edge |
| 操作系统 | Windows 11 开发环境 |

## 2. 自动化结果

| 命令 | 通过 | 失败 | 跳过 | 备注 |
|---|---:|---:|---:|---|
| `dotnet build FlowPact.slnx` | 1 个解决方案 | 0 | 0 | 通过，无警告 |
| `dotnet test FlowPact.slnx` | 35 | 0 | 0 | 4 个架构测试 + 31 个真实 MySQL HTTP 集成测试 |
| `npm run typecheck --prefix frontend` | 1 个工程 | 0 | 0 | 通过 |
| `npm run test --prefix frontend` | 40 | 0 | 0 | API、Mock、分享、管理、导入导出、draw.io 和开发代理配置测试通过 |
| `npm run build --prefix frontend` | 1 | 0 | 0 | 生产构建通过，默认 HTTP 模式 |
| `npm run test:e2e --prefix frontend` | 9 | 0 | 4 | 显式 Mock 回归；四个真实 API 用例跳过 |
| `npm run test:e2e:real --prefix frontend` | 4 | 0 | 0 | 真实版本、分享 Guest、管理后台、导入导出 |
| `node scripts/generate-class-diagram.mjs` | 3 张图 | 0 | 0 | SVG/PNG 生成，自动重叠/穿框/文字检查通过 |
| `node scripts/audit-third-party-licenses.mjs` | 全部解析 | 0 | 0 | NuGet/npm 许可证无未解析项 |

真实集成测试默认连接本机 `flowpact_test`，也可通过 `FLOWPACT_TEST_MYSQL` 覆盖。测试工厂拒绝连接名称不以 `flowpact_test` 开头的数据库。

## 3. 已通过范围

| 范围 | 测试结果 | 证据 |
|---|---|---|
| A 基础与权限 | 通过 | 登录/登出、修改密码、用户、固定角色、受限授权、授角、日志 |
| B 图文档 | 通过 | 创建、加载、并发保存、重命名、复制、删除和列表 |
| C 组织与检索 | 通过 | 文件夹、移动和独立搜索端点 |
| D 版本与回收 | 通过 | 20 版、预览、回滚、回收站、永久删除和到期清理 |
| E 分享与授权 | 通过 | 分享链接、Guest、协作者、转交、状态和计数 |
| F1 导出 | 通过 | Owner/Edit 后端原始 XML 导出；View/Admin 他人/Guest 拒绝 |
| F2 导入 | 通过 | `.drawio`、5 MB、原文、文件夹归属和第 1 版快照 |
| 默认真实 API | 通过 | 未配置时使用 HTTP；Mock 仅在 `.env.test` 或显式配置启用 |
| 默认开发启动 | 通过 | 未设置 `VITE_API_BASE_URL` 时，Vite 将 `/api` 代理到后端；未登录 401 跳转登录页，登录后工作台正常加载 |
| UML 类图 | 通过 | 三张图自动几何检查与实际打开 PNG 目视检查 |
| 第三方许可证 | 通过 | 直接/传递 NuGet 与 npm 许可证机器审计无未解析项 |

## 4. 按用户要求未执行，不得标记为通过

| 专项 | 状态 | 原因 |
|---|---|---|
| 1000 图性能 P95 | 未执行 | 本轮明确排除实测 |
| Chrome/Edge 扩展兼容矩阵 | 未执行 | 本轮明确排除实测 |
| 1366×768 外层无横向滚动 | 未执行 | 本轮明确排除实测 |
| 首次到首图保存点击路径计数 | 未执行 | 本轮明确排除人工实测 |
| 物理断网最终验收 | 未执行 | 本轮明确排除离线实测 |
| 生产部署、HTTPS 反代与镜像 | 未执行 | 本轮明确排除部署 |
| 最终答辩人工执行 | 未执行 | 需提交者现场完成 |

## 5. 结论

题目 26 项功能与设计契约端点均已实现。自动化真实 MySQL HTTP 测试覆盖权限、并发、版本、回收、分享、管理、日志、导入和导出；前端默认真实 API，最终类图、许可证和交付文档已收尾。

剩余项目只包括用户明确排除的实测、部署与现场答辩，不应把未执行的性能或离线结果写成通过。
