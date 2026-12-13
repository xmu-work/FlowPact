# 第三方代码与许可证清单

> 状态：draw.io 已导入，许可证交付文件已补齐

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

最终提交前从锁文件和项目文件生成完整依赖清单，至少包括：

- NuGet 包及其许可证
- npm 包及其许可证
- 自托管 draw.io 的构建依赖与运行时产物

当前基础依赖：

| 类型 | 包 |
|---|---|
| NuGet | xUnit、Microsoft.NET.Test.Sdk、coverlet.collector |
| npm | Vue、Vue Router、Element Plus、Vite、TypeScript、Vitest、Playwright |

版本以 `Directory.Packages.props`、`frontend/package-lock.json` 和最终构建结果为准。

## 4. 发布前检查

- [x] draw.io 上游地址和提交号已固定
- [x] draw.io 源码完整
- [x] LICENSE 存在
- [x] NOTICE 存在
- [x] 版权/所有权声明存在
- [ ] 构建产物来源可复现
- [ ] 所有依赖许可证已核对
- [ ] 未包含破解或无授权组件
- [ ] 本文件与 `third_party/drawio/README.md` 一致

缺少 draw.io 许可证文件属于题目直接判零情形。
