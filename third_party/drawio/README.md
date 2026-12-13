# draw.io 第三方源码目录

## 导入状态

已导入并固定 draw.io `v32.8.3` 完整源码。

| 项目 | 值 |
|---|---|
| 上游仓库 | <https://github.com/jgraph/drawio> |
| 标签 | `v32.8.3` |
| 标签提交 | `9d42d1cbb3b3043971f8fbebf5b2e932db154897` |
| 导入日期 | 2026-12-13 |
| 源码目录 | `source/` |
| 许可证 | Apache License 2.0，另有图标、模板和模具条款 |

完整来源、许可证和验证记录见：

- `UPSTREAM.md`
- `NOTICE`
- `source/LICENSE`
- `source/README.md`
- `docs/02-tech-selection.md`
- `docs/08-third-party-licenses.md`

## 运行时接入

- 前端 Vite 将 `source/src/main/webapp` 映射为同源 `/drawio/`。
- 生产构建把完整 webapp 复制到 `frontend/dist/drawio/`。
- Vue 容器通过 iframe 和 `postMessage` 加载、保存、导出原始 XML。
- 父页面严格校验消息来源和 origin。
- 配置隐藏文件、其它、帮助及在线集成入口。
- 不使用 draw.io 官方在线地址、在线存储或 CDN。

## 上游约束

- 不得只保留构建产物而删除 `source/`。
- 不得遗漏 `source/LICENSE`。
- 不得移除 `source/README.md` 中关于图标、模具、模板和商标的条款。
- 升级版本必须同时更新来源记录、NOTICE、测试报告和所有集成验收。
