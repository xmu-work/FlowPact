import { expect, test } from '@playwright/test';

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
