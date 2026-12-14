import { expect, test, type Page } from '@playwright/test';

async function login(page: Page, username: string, password: string) {
  await page.goto('/login');
  await page.getByPlaceholder('请输入账号').fill(username);
  await page.getByPlaceholder('请输入密码').fill(password);
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await page.waitForURL('**/diagrams');
}

test('changes the current user password', async ({ page }) => {
  await login(page, 'user', 'user123');
  await page.locator('.account').click();
  await page.getByRole('menuitem', { name: '修改密码' }).click();
  await page.getByLabel('当前密码').fill('user123');
  await page.getByLabel('新密码', { exact: true }).fill('new-password-123');
  await page.getByLabel('确认新密码').fill('new-password-123');
  await page.getByRole('button', { name: '确认修改' }).click();
  await expect(page.getByText('密码已修改，其他设备上的会话已失效')).toBeVisible();

  await page.locator('.account').click();
  await page.getByRole('menuitem', { name: '退出登录' }).click();
  await page.waitForURL('**/login');
  await page.getByPlaceholder('请输入账号').fill('user');
  await page.getByPlaceholder('请输入密码').fill('user123');
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await expect(page.getByText(/账号或密码不正确/)).toBeVisible();
  await page.getByPlaceholder('请输入密码').fill('new-password-123');
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await page.waitForURL('**/diagrams');
});

test('administers users and shows protected roles, logs and metadata only', async ({
  page
}) => {
  await login(page, 'admin', 'admin123');
  const username = `managed${Date.now()}`.slice(0, 24);

  await page.getByRole('link', { name: '用户管理' }).click();
  await expect(page.getByRole('heading', { name: '管理后台' })).toBeVisible();
  await page.getByRole('button', { name: '新增用户' }).click();
  await page.getByPlaceholder('3-64 位字母数字或 ._-').fill(username);
  await page.getByLabel('显示名称').fill('E2E 受管用户');
  await page.getByPlaceholder('至少 8 个字符').fill('initial-password-123');
  await page.getByRole('button', { name: '创建用户' }).click();
  await expect(page.getByText('用户已创建')).toBeVisible();
  await page.getByPlaceholder('搜索用户名或显示名').fill(username);
  await page.getByRole('button', { name: '查询' }).click();
  await expect(page.getByText('E2E 受管用户')).toBeVisible();

  await page.getByRole('link', { name: '角色授权' }).click();
  await expect(page.getByText('矩阵留空 · 锁定').first()).toBeVisible();

  await page.getByRole('link', { name: '操作日志' }).click();
  await expect(page.getByText('user.create').first()).toBeVisible();
  const logText = await page.locator('table').innerText();
  expect(logText).not.toContain('initial-password-123');

  await page.getByRole('link', { name: '全站图元数据' }).click();
  await page.getByPlaceholder('搜索图标题或所有者').fill('订单支付流程');
  await page.getByRole('button', { name: '查询' }).click();
  await expect(page.getByText('订单支付流程')).toBeVisible();
  expect(await page.locator('main').innerText()).not.toContain('<mxfile');
});
