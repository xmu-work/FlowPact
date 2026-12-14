import { expect, test, type Page } from '@playwright/test';

async function login(page: Page) {
  await page.goto('/login');
  await page.getByPlaceholder('请输入账号').fill('user');
  await page.getByPlaceholder('请输入密码').fill('user123');
  await page.getByRole('button', { name: '登录', exact: true }).click();
  await page.waitForURL('**/diagrams');
}

async function openSharing(page: Page, title: string) {
  await page.getByPlaceholder('搜索图标题').fill(title);
  const row = page.locator('tbody tr', { hasText: title });
  await expect(row).toBeVisible();
  await row.getByTitle('更多操作').click();
  await page.getByRole('menuitem', { name: '分享与协作' }).click();
  await expect(page.getByRole('dialog')).toContainText(`分享与协作 · ${title}`);
}

test('creates and revokes a read-only guest link', async ({ page }) => {
  await login(page);
  await openSharing(page, '订单支付流程');

  await page.getByRole('button', { name: '生成只读链接' }).click();
  const guestUrl = await page.getByLabel('新生成的分享链接').inputValue();
  expect(guestUrl).toContain('/share/');

  const guestPage = await page.context().newPage();
  try {
    await guestPage.goto(guestUrl);
    await expect(guestPage.getByText('只读查看', { exact: true })).toBeVisible();
    await expect(
      guestPage.getByRole('heading', { name: '订单支付流程' })
    ).toBeVisible();
    await expect(guestPage.getByTestId('drawio-editor')).toBeVisible();
    await expect(guestPage.getByRole('button', { name: '保存', exact: true })).toHaveCount(0);
    await expect(guestPage.getByRole('button', { name: 'PNG' })).toHaveCount(0);

    await page.getByRole('button', { name: '撤销', exact: true }).click();
    await page.getByRole('button', { name: '确认撤销' }).click();
    await expect(page.getByText('分享链接已撤销')).toBeVisible();

    await guestPage.reload();
    await expect(guestPage.getByRole('heading', { name: '无法查看这张图' })).toBeVisible();
  } finally {
    await guestPage.close();
  }
});

test('adds, changes and removes a collaborator', async ({ page }) => {
  await login(page);
  await openSharing(page, '用户登录状态机');

  await page.getByLabel('协作者用户名').fill('chen');
  await page.getByRole('button', { name: '添加协作者' }).click();
  await expect(page.getByText('协作者已添加')).toBeVisible();
  await expect(page.getByRole('dialog')).toContainText('@chen');

  await page
    .getByRole('combobox', { name: '调整协作者权限' })
    .click({ force: true });
  await page.getByRole('option', { name: '可编辑' }).click();
  await expect(page.getByText('协作者权限已更新')).toBeVisible();
  await page.getByRole('button', { name: '移除', exact: true }).click();
  await page.getByRole('button', { name: '确认移除' }).click();
  await expect(page.getByText('协作者已移除')).toBeVisible();
});
