import { expect, test } from '@playwright/test';
import { readFile } from 'node:fs/promises';

test('uses the real API to log in, create, open and save a diagram', async ({
  page
}, testInfo) => {
  test.skip(
    testInfo.config.metadata.realApi !== true,
    '仅在 playwright.real.config.ts 的真实 API 模式下运行。'
  );
  const title = `真实链路 ${Date.now()}`;

  await page.goto('/login');
  await page.getByPlaceholder('请输入账号').fill('user');
  await page.getByPlaceholder('请输入密码').fill('user123');
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await page.waitForURL('**/diagrams');
  await expect(page.getByRole('heading', { name: '我的图' })).toBeVisible();

  await page.getByRole('button', { name: '新建流程图' }).click();
  await page.getByPlaceholder('例如：订单支付流程').fill(title);
  await page.getByRole('button', { name: '创建并打开' }).click();
  await expect(page).toHaveURL(/\/diagrams\/[^/]+\/edit$/);
  await expect(page.getByRole('heading', { name: title })).toBeVisible();

  const saveButton = page.getByRole('button', { name: '保存', exact: true });
  await expect(saveButton).toBeEnabled();
  await saveButton.click();
  await expect(page.getByText('保存成功，当前为第 2 版')).toBeVisible();

  await page.getByRole('button', { name: '历史版本', exact: true }).click();
  await expect(page.getByRole('dialog')).toContainText('第 2 版');
  await page.getByRole('button', { name: /第 1 版/ }).click();
  await expect(page.getByText('第 1 版原始内容')).toBeVisible();
  await page.getByRole('button', { name: '回滚到此版本' }).click();
  await page.getByRole('button', { name: '确认回滚' }).click();
  await expect(page.getByText('已回滚，并生成第 3 版')).toBeVisible();

  await page.getByTitle('返回图列表').click();
  await page.waitForURL('**/diagrams');
  await page.getByPlaceholder('搜索图标题').fill(title);
  await expect(page.getByText(title)).toBeVisible();
});

test('creates a real read-only link, opens it as Guest and revokes it', async ({
  page,
  browser
}, testInfo) => {
  test.skip(
    testInfo.config.metadata.realApi !== true,
    '仅在 playwright.real.config.ts 的真实 API 模式下运行。'
  );
  const title = `真实分享 ${Date.now()}`;

  await page.goto('/login');
  await page.getByPlaceholder('请输入账号').fill('user');
  await page.getByPlaceholder('请输入密码').fill('user123');
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await page.waitForURL('**/diagrams');

  await page.getByRole('button', { name: '新建流程图' }).click();
  await page.getByPlaceholder('例如：订单支付流程').fill(title);
  await page.getByRole('button', { name: '创建并打开' }).click();
  await expect(page.getByRole('heading', { name: title })).toBeVisible();
  await page.getByRole('button', { name: '分享与协作', exact: true }).click();
  await page.getByRole('button', { name: '生成只读链接' }).click();
  const guestUrl = await page.getByLabel('新生成的分享链接').inputValue();

  const guestContext = await browser.newContext({
    baseURL: 'http://127.0.0.1:5173'
  });
  const guestPage = await guestContext.newPage();
  try {
    await guestPage.goto(guestUrl);
    await expect(guestPage.getByText('只读查看', { exact: true })).toBeVisible();
    await expect(guestPage.getByRole('heading', { name: title })).toBeVisible();
    await expect(guestPage.getByTestId('drawio-editor')).toBeVisible();
    await expect(
      guestPage.getByRole('button', { name: '保存', exact: true })
    ).toHaveCount(0);

    await page.getByRole('button', { name: '撤销', exact: true }).click();
    await page.getByRole('button', { name: '确认撤销' }).click();
    await guestPage.reload();
    await expect(
      guestPage.getByRole('heading', { name: '无法查看这张图' })
    ).toBeVisible();
  } finally {
    await guestContext.close();
  }
});

test('administers a real user and browses protected roles, logs and metadata', async ({
  page
}, testInfo) => {
  test.skip(
    testInfo.config.metadata.realApi !== true,
    '仅在 playwright.real.config.ts 的真实 API 模式下运行。'
  );
  const username = `realadmin${Date.now()}`.slice(0, 26);

  await page.goto('/login');
  await page.getByPlaceholder('请输入账号').fill('admin');
  await page.getByPlaceholder('请输入密码').fill('admin123');
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await page.waitForURL('**/diagrams');

  await page.getByRole('link', { name: '用户管理' }).click();
  await page.getByRole('button', { name: '新增用户' }).click();
  await page.getByPlaceholder('3-64 位字母数字或 ._-').fill(username);
  await page.getByLabel('显示名称').fill('真实受管用户');
  await page.getByPlaceholder('至少 8 个字符').fill('initial-password-123');
  await page.getByRole('button', { name: '创建用户' }).click();
  await expect(page.getByText('用户已创建')).toBeVisible();
  await page.getByPlaceholder('搜索用户名或显示名').fill(username);
  await page.getByRole('button', { name: '查询' }).click();
  await expect(page.getByText('真实受管用户')).toBeVisible();

  await page.getByRole('link', { name: '角色授权' }).click();
  await expect(page.getByText('矩阵留空 · 锁定').first()).toBeVisible();

  await page.getByRole('link', { name: '操作日志' }).click();
  await expect(page.getByText('user.create').first()).toBeVisible();
  const logText = await page.locator('table').innerText();
  expect(logText).not.toContain('initial-password-123');

  await page.getByRole('link', { name: '全站图元数据' }).click();
  await page.getByPlaceholder('搜索图标题或所有者').fill('真实链路');
  await page.getByRole('button', { name: '查询' }).click();
  await expect(page.getByText(/真实链路 \d+/).first()).toBeVisible();
  expect(await page.locator('main').innerText()).not.toContain('<mxfile');
});

test('imports a real drawio file and exports the original XML through the backend', async ({
  page
}, testInfo) => {
  test.skip(
    testInfo.config.metadata.realApi !== true,
    '仅在 playwright.real.config.ts 的真实 API 模式下运行。'
  );
  const title = `导入导出-${Date.now()}`;
  const content =
    '  <mxfile host="FlowPact">\r\n<diagram id="roundtrip">原始内容</diagram>\n</mxfile>  ';

  await page.goto('/login');
  await page.getByPlaceholder('请输入账号').fill('user');
  await page.getByPlaceholder('请输入密码').fill('user123');
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await page.waitForURL('**/diagrams');

  await page.locator('input[type="file"]').setInputFiles({
    name: `${title}.drawio`,
    mimeType: 'application/vnd.jgraph.mxfile',
    buffer: Buffer.from(content, 'utf8')
  });
  await expect(page).toHaveURL(/\/diagrams\/[^/]+\/edit$/);
  await expect(page.getByRole('heading', { name: title })).toBeVisible();

  const downloadPromise = page.waitForEvent('download');
  await page.getByRole('button', { name: '.drawio', exact: true }).click();
  const download = await downloadPromise;
  const path = await download.path();
  expect(path).not.toBeNull();
  expect(await readFile(path!, 'utf8')).toBe(content);
});
