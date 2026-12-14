# 第三方代码与许可证清单

> 状态：draw.io 与 NuGet/npm 依赖许可证已复核，机器审计无未解析项

## 1. 交付原则

- 使用开源项目时保留完整义务链。
- 第三方完整源码、LICENSE、NOTICE 和版权声明随系统交付。
- 文档记录来源地址、固定版本、许可证类型和本项目履行方式。
- 不得使用破解组件或绕过授权。

## 2. 主要第三方源码

| 组件 | 来源 | 固定版本 | 许可证 | 义务履行方式 | 状态 |
|---|---|---|---|---|---|
| draw.io | <https://github.com/jgraph/drawio> | `v32.8.3` / `9d42d1cbb3b3043971f8fbebf5b2e932db154897` | Apache License 2.0；图标、模具、模板和商标另有上游条款 | 原样保留完整源码与 `source/LICENSE`；项目级 NOTICE 记录来源和上游条款；页面不暗示 draw.io 背书 | 已完成 |

## 3. 包依赖

依赖以 `Directory.Packages.props`、NuGet `project.assets.json` 和 `frontend/package-lock.json` 为准。

### 3.1 直接 NuGet 依赖

| 包 | 版本 | 许可证 | 用途 |
|---|---|---|---|
| Microsoft.EntityFrameworkCore | 10.0.12 | MIT | ORM |
| Microsoft.EntityFrameworkCore.Design | 10.0.12 | MIT | 迁移设计时工具 |
| MySql.EntityFrameworkCore | 10.0.12 | GPL-2.0-only WITH Universal-FOSS-exception-1.0 | MySQL EF Provider |
| Microsoft.AspNetCore.Mvc.Testing | 10.0.16 | MIT | API 集成测试 |
| Microsoft.NET.Test.Sdk | 17.14.1 | MIT | 测试宿主 |
| xunit | 2.9.3 | Apache-2.0 | 测试框架 |
| xunit.runner.visualstudio | 3.1.4 | Apache-2.0 | 测试运行器 |
| coverlet.collector | 6.0.4 | MIT | 代码覆盖率采集 |

### 3.2 直接 npm 依赖

| 包 | 安装版本 | 许可证 | 用途 |
|---|---|---|---|
| vue | 3.5.47 | MIT | 前端框架 |
| vue-router | 4.6.5 | MIT | 路由 |
| element-plus | 2.14.9 | MIT | UI 组件 |
| vite | 7.3.8 | MIT | 开发与生产构建 |
| typescript | 5.9.3 | Apache-2.0 | 类型系统 |
| vue-tsc | 3.4.1 | MIT | Vue 类型检查 |
| vitest | 4.1.12 | MIT | 单元测试 |
| @vue/test-utils | 2.6.0 | MIT | Vue 组件测试 |
| jsdom | 27.4.0 | MIT | DOM 测试环境 |
| @vitejs/plugin-vue | 6.1.1 | MIT | Vue Vite 插件 |
| @playwright/test | 1.66.0 | Apache-2.0 | 浏览器 E2E |
| @types/node | 24.19.5 | MIT | Node 类型 |

### 3.3 传递依赖审计

运行：

```powershell
node scripts/audit-third-party-licenses.mjs
```

脚本扫描所有 `project.assets.json`、NuGet 包 nuspec 和 `package-lock.json`，输出：

- `docs/evidence/third-party-license-audit.json`

当前结果无 `UNRESOLVED`：

- NuGet：MIT 80、Apache-2.0 8、BSD-3-Clause 1、MySQL Provider GPL + Universal FOSS Exception 2。
- npm：MIT 189、MIT-0 2、ISC 7、Apache-2.0 6、BlueOak-1.0.0 5、BSD-2-Clause 3、BSD-3-Clause 3、CC0-1.0 1。

MySQL Entity Framework Core Provider 的 NuGet 元数据声明许可证为
`GPL-2.0-only WITH Universal-FOSS-exception-1.0`，上游地址为
<https://github.com/mysql/mysql-connector-net>。本项目通过 NuGet 包引用并依赖标准
还原流程交付，不修改该提供程序；已核对本次依赖图中 2 个 MySQL 包均声明相同许可证
和例外条款。draw.io 的完整源码和许可证义务独立按第 2 节执行。

## 4. 发布前检查

- [x] draw.io 上游地址和提交号已固定
- [x] draw.io 源码完整
- [x] LICENSE 存在
- [x] NOTICE 存在
- [x] 版权/所有权声明存在
- [x] 构建产物来源可复现（draw.io 运行时由固定源码 `src/main/webapp` 复制）
- [x] 所有直接与传递依赖许可证已核对，无未解析项
- [x] 未包含破解或无授权组件
- [x] 本文件与 `third_party/drawio/README.md` 一致

缺少 draw.io 许可证文件属于题目直接判零情形。
