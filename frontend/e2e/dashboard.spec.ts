import { expect, test, type Page } from '@playwright/test';

async function login(page: Page) {
  await page.goto('/login');
  await page.evaluate(() => window.localStorage.clear());
  await page.reload();
  await page.getByPlaceholder('请输入账号').fill('user');
  await page.getByPlaceholder('请输入密码').fill('user123');
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await page.waitForURL('**/diagrams');
  await expect(page.getByRole('heading', { name: '我的图' })).toBeVisible();
}

test('logs in, filters diagrams and opens the shared view', async ({ page }) => {
  await login(page);

  await expect(page.getByText('订单支付流程')).toBeVisible();
  await page.getByPlaceholder('搜索图标题').fill('权限');
  await expect(page.getByText('权限校验时序')).toBeVisible();
  await expect(page.getByText('权限模型总览')).toBeVisible();

  await page.getByRole('link', { name: '与我共享' }).click();
  await expect(page.getByRole('heading', { name: '与我共享' })).toBeVisible();
  await expect(page.getByText('数据分析平台架构')).toBeVisible();
  await expect(page.getByText('客服工单状态机')).toBeVisible();
});

test('creates a diagram and finds it after returning from the editor', async ({
  page
}) => {
  await login(page);

  await page.getByRole('button', { name: '新建流程图' }).click();
  await page.getByPlaceholder('例如：订单支付流程').fill('交付测试流程');
  await page.getByRole('button', { name: '创建并打开' }).click();
  await expect(page).toHaveURL(/\/diagrams\/[^/]+\/edit$/);
  await expect(page.getByRole('heading', { name: '交付测试流程' })).toBeVisible();

  await page.getByTitle('返回图列表').click();
  await page.waitForURL('**/diagrams');
  await page.getByPlaceholder('搜索图标题').fill('交付测试流程');
  await expect(page.getByText('交付测试流程')).toBeVisible();
});

test('saves, previews and rolls back a diagram version', async ({ page }) => {
  await login(page);

  await page.getByRole('button', { name: '新建流程图' }).click();
  await page.getByPlaceholder('例如：订单支付流程').fill('版本回滚演示');
  await page.getByRole('button', { name: '创建并打开' }).click();
  await expect(page.getByRole('heading', { name: '版本回滚演示' })).toBeVisible();

  const saveButton = page.getByRole('button', { name: '保存', exact: true });
  await expect(saveButton).toBeEnabled();
  await saveButton.click();
  await expect(page.getByText('保存成功，当前为第 2 版')).toBeVisible();

  await page.getByRole('button', { name: '历史版本', exact: true }).click();
  await page.getByRole('button', { name: /第 1 版/ }).click();
  await expect(page.getByText('第 1 版原始内容')).toBeVisible();
  await page.getByRole('button', { name: '回滚到此版本' }).click();
  await page.getByRole('button', { name: '确认回滚' }).click();
  await expect(page.getByText('已回滚，并生成第 3 版')).toBeVisible();
});
