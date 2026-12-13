## 变更目标

<!-- 说明本次变更对应的功能编号、业务规则或缺陷。 -->

## 需求边界检查

- [ ] 未新增题目明确排除的功能
- [ ] 未改变三类角色或 11 个权限点
- [ ] 未补满权限矩阵中的留空格
- [ ] 未让 Admin 读取、导出或预览他人图内容
- [ ] 未增加公开可见性入口
- [ ] 未解析或改写 XML 内容
- [ ] 分享端点同时校验 token、有效期和撤销状态
- [ ] 图数据只经本系统后端读写
- [ ] 未引入在线 CDN、在线字体或第三方在线存储依赖

## 验证

- [ ] `dotnet build FlowPact.slnx`
- [ ] `dotnet test FlowPact.slnx`
- [ ] `npm run typecheck --prefix frontend`
- [ ] `npm run test --prefix frontend`
- [ ] `npm run build --prefix frontend`
- [ ] 涉及功能时已更新测试用例与测试报告
- [ ] 涉及 AI 参与时已更新 `docs/07-ai-usage.md`

## 风险与回滚

<!-- 写出数据、权限、兼容性或许可证风险，以及回滚方式。 -->
