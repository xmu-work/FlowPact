# 最终 UML 类图

> 状态：已从当前 Domain / Application / Infrastructure 类型生成并完成自动与目视检查

## 输出

| 文件 | 中心服务 | 覆盖范围 |
|---|---|---|
| `class-diagram.svg` / `.png` | `DiagramService` | User、Folder、Diagram、内容、版本、仓储接口、事务与基础设施适配器 |
| `class-diagram-sharing.svg` / `.png` | `SharingService` | Diagram、用户、协作者、分享链接、安全令牌和资源权限 |
| `class-diagram-administration.svg` / `.png` | `AdministrationService` | User、Role、Permission、UserRole、Session、AuditLog、密码与仓储接口 |

生成脚本：`scripts/generate-class-diagram.mjs`

```powershell
node scripts/generate-class-diagram.mjs
```

脚本直接读取项目已安装的 Edge/Playwright 将 SVG 渲染为 PNG；不依赖外部在线服务。

## 展示约定

- 每个模块的服务类位于该图几何与视觉中心。
- 接口类使用 `«interface»`；实现类标有 `«implements»`。
- 领域关联使用实线和 cardinal / role 文本；依赖与实现使用无文字虚线，避免把字段名重复画在线旁。
- 只展示与当前模块有关的字段和方法，方法体内部细节不进入类图。

## 自动检查

生成脚本在写出文件前执行：

- `assertNoOverlap`：任意两个类框不得重叠。
- `assertEdgesClear`：任意连线不得穿过非端点类框。
- `assertTextFits`：类名和方法文本不得明显超出类框宽度。

自动检查失败时脚本直接退出，不生成与代码或布局不一致的产物。

## 目视检查

已实际打开三张 PNG 检查：

- 服务类位于中心，周边接口和实现层次清楚。
- 类框无重叠，依赖/实现线不穿过类框。
- 关联标签和 cardinal 位于留白区域。
- 长类名、方法签名未裁切。
- 三张图共同覆盖所有题目要求的领域概念；未加入不存在于当前代码的管理类。

顺序图不是题目强制交付物，因此本次不额外提交；保存、分享和转交行为由真实 HTTP 集成测试与状态机文档验证。
