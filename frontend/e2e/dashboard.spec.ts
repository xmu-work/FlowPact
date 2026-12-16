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

async function createFolder(page: Page, name: string) {
  await page.getByTitle('新建文件夹').first().click();
  const dialog = page.getByRole('dialog', { name: '新建文件夹' });
  await dialog.getByPlaceholder('例如：产品流程').fill(name);
  await dialog.getByRole('button', { name: '保存', exact: true }).click();
  await expect(dialog).toBeHidden();
  await expect(page.locator('.folder-row__name', { hasText: name })).toBeVisible();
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

test('keeps long folder names inside a resizable sidebar', async ({ page }) => {
  await login(page);
  const longName =
    '很长很长的文件夹名称-用于验证左侧栏省略与伸缩行为-0123456789-ABCDEFGHIJKLMNOPQRSTUVWXYZ';
  await createFolder(page, longName);

  const sidebar = page.locator('aside.sidebar');
  const folderRow = page.locator('.folder-row', { hasText: longName });
  const folderName = folderRow.locator('.folder-row__name');
  const main = page.locator('main.shell-main');

  const before = await Promise.all([
    sidebar.boundingBox(),
    folderRow.boundingBox(),
    folderName.evaluate((element) => {
      const style = window.getComputedStyle(element);
      return {
        overflow: style.overflow,
        textOverflow: style.textOverflow,
        whiteSpace: style.whiteSpace
      };
    }),
    main.boundingBox()
  ]);
  const [sidebarBefore, rowBefore, nameStyle, mainBefore] = before;
  expect(sidebarBefore).not.toBeNull();
  expect(rowBefore).not.toBeNull();
  expect(mainBefore).not.toBeNull();
  expect(rowBefore!.x + rowBefore!.width).toBeLessThanOrEqual(
    sidebarBefore!.x + sidebarBefore!.width + 1
  );
  expect(mainBefore!.x).toBeGreaterThanOrEqual(
    sidebarBefore!.x + sidebarBefore!.width - 1
  );
  expect(nameStyle).toEqual({
    overflow: 'hidden',
    textOverflow: 'ellipsis',
    whiteSpace: 'nowrap'
  });

  const resizer = page.getByRole('separator', { name: '调整左侧栏宽度' });
  await expect(resizer).toHaveCount(1);
  const resizerBox = await resizer.boundingBox();
  expect(resizerBox).not.toBeNull();

  await page.mouse.move(
    resizerBox!.x + resizerBox!.width / 2,
    resizerBox!.y + resizerBox!.height / 2
  );
  await page.mouse.down();
  await page.mouse.move(
    resizerBox!.x + resizerBox!.width / 2 + 120,
    resizerBox!.y + resizerBox!.height / 2
  );
  await page.mouse.up();

  const sidebarAfter = await sidebar.boundingBox();
  const mainAfter = await main.boundingBox();
  expect(sidebarAfter).not.toBeNull();
  expect(mainAfter).not.toBeNull();
  expect(sidebarAfter!.width).toBeGreaterThan(sidebarBefore!.width + 100);
  expect(mainAfter!.x).toBeGreaterThan(mainBefore!.x + 100);

  const resizedWidth = sidebarAfter!.width;
  await page.reload();
  await expect(page.getByRole('heading', { name: '我的图' })).toBeVisible();
  const sidebarReloaded = await page.locator('aside.sidebar').boundingBox();
  expect(sidebarReloaded).not.toBeNull();
  expect(sidebarReloaded!.width).toBeCloseTo(resizedWidth, 0);
});

test('scrolls many folders inside the fixed sidebar', async ({ page }) => {
  await page.setViewportSize({ width: 1366, height: 640 });
  await login(page);
  for (let index = 0; index < 18; index += 1) {
    await createFolder(page, `滚动目录-${String(index + 1).padStart(2, '0')}`);
  }

  const sidebar = page.locator('aside.sidebar');
  const folderList = page.locator('.folder-list');
  const account = page.locator('button.account');
  const metrics = await folderList.evaluate((element) => {
    const style = window.getComputedStyle(element);
    return {
      clientHeight: element.clientHeight,
      scrollHeight: element.scrollHeight,
      overflowY: style.overflowY
    };
  });

  expect(['auto', 'scroll']).toContain(metrics.overflowY);
  expect(metrics.scrollHeight).toBeGreaterThan(metrics.clientHeight);
  expect((await sidebar.boundingBox())!.height).toBeLessThanOrEqual(640);
  const accountBox = await account.boundingBox();
  expect(accountBox).not.toBeNull();
  expect(accountBox!.y + accountBox!.height).toBeLessThanOrEqual(640);

  await folderList.evaluate((element) => {
    element.scrollTop = element.scrollHeight;
  });
  const lastFolder = page.locator('.folder-row__name', {
    hasText: '滚动目录-18'
  });
  await expect(lastFolder).toBeVisible();
  const [listBox, lastFolderBox] = await Promise.all([
    folderList.boundingBox(),
    lastFolder.boundingBox()
  ]);
  expect(listBox).not.toBeNull();
  expect(lastFolderBox).not.toBeNull();
  expect(lastFolderBox!.y + lastFolderBox!.height).toBeLessThanOrEqual(
    listBox!.y + listBox!.height + 1
  );
});
