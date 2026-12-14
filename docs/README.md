# 文档索引

| 文档 | 用途 | 当前状态 |
|---|---|---|
| `00-requirements-boundaries.md` | 需求、排除项、权限和变更红线 | 有效基线 |
| `01-design.md` | 架构、分层、状态机、NFR、设计规范 | 第四迭代管理审计真实链路已落地 |
| `02-tech-selection.md` | draw.io 方案对比、验证与运行方式 | v32.8.3 集成验证通过 |
| `03-test-plan.md` | 测试范围、环境、门禁和证据要求 | 已建立 |
| `04-test-cases.md` | 功能、规则、安全、NFR 用例 | 已建立；第一迭代执行映射见 API 测试与迭代追踪 |
| `05-test-report.md` | 实际测试结果和缺陷 | 第四迭代真实 MySQL、管理后台、分享与 draw.io 结果已记录 |
| `06-acceptance-demo.md` | 现场答辩和验收脚本 | 已建立 |
| `07-ai-usage.md` | AI 参与范围和人工判断 | 持续更新 |
| `08-third-party-licenses.md` | 第三方源码、版本和许可证 | draw.io 已导入并补齐许可证 |
| `09-database.md` | 表、约束、索引和关键事务 | 账户、图、分享协作者和管理审计表均已迁移 |
| `10-api-contract.md` | 端点、权限和错误语义 | 认证、图生命周期、分享协作和管理审计端点已实现；导入导出待实现 |
| `11-api-test-cases.md` | 每个 API 端点的正向、失败和阻塞用例 | 46 个端点有契约；28 个真实集成测试已执行 |
| `12-iteration-01-plan.md` | 第一迭代范围、测试追踪和进度 | 已完成 |
| `13-iteration-02-plan.md` | 第二迭代范围、测试追踪和进度 | 已完成 |
| `14-iteration-03-plan.md` | 第三迭代范围、测试追踪和进度 | 已完成 |
| `15-iteration-04-plan.md` | 第四迭代范围、测试追踪和进度 | 已完成 |
| `diagrams/README.md` | UML 生成与验收规则 | 等待真实代码 |

文档之间的优先顺序和变更流程以 `00-requirements-boundaries.md` 为准。代码实现必须服从文档，不能反向以已有代码为需求依据。
