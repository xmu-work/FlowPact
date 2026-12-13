import { readFile, stat } from 'node:fs/promises';

import { expect, test } from '@playwright/test';

test('blocks raw draw.io pages, online integrations and server metadata', async ({
  page
}) => {
  const blockedPaths = [
    '/drawio/index.html',
    '/drawio/teams.html',
    '/drawio/onedrive3.html',
    '/drawio/WEB-INF/dropbox_client_secret'
  ];

  for (const path of blockedPaths) {
    const response = await page.request.get(path);
    expect(response.status(), path).toBe(403);
  }

  const directEmbedResponse = await page.goto('/drawio/index.html?embed=1');
  expect(directEmbedResponse?.status()).toBe(403);
});

test('loads self-hosted draw.io, saves XML and exports files offline', async ({
  page
}) => {
  const externalRequests: string[] = [];

  page.on('request', (request) => {
    const url = new URL(request.url());
    const isLocal =
      (url.protocol === 'http:' || url.protocol === 'https:') &&
      (url.hostname === '127.0.0.1' || url.hostname === 'localhost');

    if ((url.protocol === 'http:' || url.protocol === 'https:') && !isLocal) {
      externalRequests.push(request.url());
    }
  });

  await page.goto('/dev/drawio');
  await expect(page.getByTestId('drawio-editor')).toBeVisible();
  await expect(page.getByText('draw.io 已加载，消息通道正常')).toBeVisible({
    timeout: 60_000
  });

  const drawioFrame = page.frameLocator('iframe[title$="draw.io 编辑器"]');
  const menuText = await drawioFrame.locator('.geMenubar').innerText();
  expect(menuText).not.toContain('文件');
  expect(menuText).not.toContain('其它');
  expect(menuText).not.toContain('帮助');

  await page.screenshot({
    path: '../docs/evidence/drawio-editor.png',
    fullPage: true
  });

  const pngDownloadPromise = page.waitForEvent('download');
  await page.getByRole('button', { name: '导出 PNG' }).click();
  const pngDownload = await pngDownloadPromise;
  expect(pngDownload.suggestedFilename()).toBe('flowpact.png');
  const pngPath = await pngDownload.path();
  expect(pngPath).not.toBeNull();
  expect((await stat(pngPath!)).size).toBeGreaterThan(0);

  const svgDownloadPromise = page.waitForEvent('download');
  await page.getByRole('button', { name: '导出 SVG' }).click();
  const svgDownload = await svgDownloadPromise;
  expect(svgDownload.suggestedFilename()).toBe('flowpact.svg');
  const svgPath = await svgDownload.path();
  expect(svgPath).not.toBeNull();
  expect(await readFile(svgPath!, 'utf8')).toContain('<svg');

  const drawioDownloadPromise = page.waitForEvent('download');
  await page.getByRole('button', { name: '下载 .drawio' }).click();
  const drawioDownload = await drawioDownloadPromise;
  expect(drawioDownload.suggestedFilename()).toBe('flowpact.drawio');
  const drawioPath = await drawioDownload.path();
  expect(drawioPath).not.toBeNull();
  const drawioXml = await readFile(drawioPath!, 'utf8');
  expect(drawioXml).toContain('<mxfile');
  expect(drawioXml).toContain('FlowPact');

  expect(externalRequests).toEqual([]);
});
