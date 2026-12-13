# draw.io 上游来源记录

## 固定版本

- 仓库：`https://github.com/jgraph/drawio`
- 标签：`v32.8.3`
- 标签解引用后的提交：`9d42d1cbb3b3043971f8fbebf5b2e932db154897`
- 导入日期：`2026-12-13`
- 导入方式：浅克隆固定标签，移除嵌套 `.git` 后将完整工作树纳入 FlowPact
- 上游版本文件：`source/VERSION` 内容为 `32.8.3`
- 源码文件数：3377
- webapp 文件数：3324

## 关键文件校验

| 文件 | SHA-256 |
|---|---|
| `source/LICENSE` | `5AD8C213095C573921D7388EDF93F6A9F54490B8EBF3B165AE8EF1947CF70846` |
| `source/README.md` | `F1F51A396210AB63676FF4C660A6A8F7D702AD787D5B863EE6B84B6F51A26E59` |
| `source/VERSION` | `9812607F405DA2C69C5A05721BDBE16AACE0E5F41629693922663646921913D2` |
| `source/src/main/webapp/index.html` | `58C55AB42D775552A4C497098402BAE87F4618A81C29074FD415ED803B1DE78A` |
| `source/src/main/webapp/js/app.min.js` | `661370271A907BF4924FDE6F0BD2A69DD408FD2DDC891E5DBBC4A760557DCF70` |

## 本地集成范围

- 使用标签中完整 `source/src/main/webapp` 静态资源，通过同源 `/drawio/` 自托管。
- 未使用 `https://app.diagrams.net`、`https://embed.diagrams.net` 或任何远程存储。
- 通过 `embed=1&proto=json&configure=1` 启动嵌入模式。
- FlowPact 在 configure 消息中关闭 AI、PlantUML 和外部集成入口，并隐藏文件、其它、帮助菜单。

## 未执行的上游构建

上游测试版仓库在 `source/src/main/webapp` 中提供该标签对应的 webapp 资源。本次直接自托管这些资源，因此当前环境不需要 Java 或 Maven。

如后续修改 draw.io 源码，必须建立可复现的上游构建流程，重新验证消息协议、许可证和所有 E2E 用例，不得在未记录构建方法的情况下替换 `app.min.js`。

本次仅对上游 `.gitignore` 追加包装例外，使标签中已存在但被上游忽略规则排除的四个文件能够随完整源码进入 FlowPact。未修改 draw.io 运行时代码、许可证或 webapp 资源。

## 验证状态

- Edge 无头浏览器加载成功。
- 原始 XML 经 `postMessage` 加载和保存。
- PNG、SVG、`.drawio` 导出成功。
- 文件、其它、帮助菜单不可见。
- 浏览器运行期请求检查未发现外部主机请求。
- 详细结果和截图见 `docs/05-test-report.md` 与 `docs/evidence/drawio-editor.png`。
