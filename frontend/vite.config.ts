import { createReadStream } from 'node:fs';
import type { ServerResponse } from 'node:http';
import {
  cp,
  readFile,
  readdir,
  rm,
  stat,
  unlink,
  writeFile
} from 'node:fs/promises';
import { extname, join, resolve, sep } from 'node:path';
import { fileURLToPath, URL } from 'node:url';

import vue from '@vitejs/plugin-vue';
import type { Connect, Plugin, ResolvedConfig } from 'vite';
import { defineConfig } from 'vitest/config';

import {
  createDrawioRuntimeIndex,
  DRAWIO_RUNTIME_CSP,
  evaluateDrawioRuntimeRequest
} from './src/features/editor/drawio-runtime-policy';
import { createDevelopmentApiProxy } from './development-api-proxy';

const drawioRoot = fileURLToPath(
  new URL('../third_party/drawio/source/src/main/webapp', import.meta.url)
);

const mimeTypes: Record<string, string> = {
  '.css': 'text/css; charset=utf-8',
  '.gif': 'image/gif',
  '.html': 'text/html; charset=utf-8',
  '.ico': 'image/x-icon',
  '.jpg': 'image/jpeg',
  '.jpeg': 'image/jpeg',
  '.js': 'text/javascript; charset=utf-8',
  '.json': 'application/json; charset=utf-8',
  '.map': 'application/json; charset=utf-8',
  '.png': 'image/png',
  '.svg': 'image/svg+xml',
  '.ttf': 'font/ttf',
  '.txt': 'text/plain; charset=utf-8',
  '.wasm': 'application/wasm',
  '.woff': 'font/woff',
  '.woff2': 'font/woff2',
  '.xml': 'application/xml; charset=utf-8'
};

function createDrawioMiddleware(assetRoot: string): Connect.NextHandleFunction {
  return async (request, response, next) => {
    if (request.method !== 'GET' && request.method !== 'HEAD') {
      response.statusCode = 405;
      response.setHeader('Allow', 'GET, HEAD');
      response.end('Method Not Allowed');
      return;
    }

    try {
      const requestUrl = new URL(request.url ?? '/', 'http://flowpact.local');
      const requestedPath = decodeURIComponent(requestUrl.pathname).replace(/^\/+/, '');
      let relativePath = requestedPath || 'index.html';
      let filePath = resolve(assetRoot, relativePath);

      if (filePath !== assetRoot && !filePath.startsWith(`${assetRoot}${sep}`)) {
        denyDrawioRequest(response);
        return;
      }

      const requestContext = {
        relativePath,
        search: requestUrl.search,
        destination: getHeader(request.headers['sec-fetch-dest']),
        site: getHeader(request.headers['sec-fetch-site'])
      };
      const initialDecision = evaluateDrawioRuntimeRequest(requestContext);

      if (!initialDecision.allowed) {
        denyDrawioRequest(response);
        return;
      }

      let fileStats = await stat(filePath);
      if (fileStats.isDirectory()) {
        relativePath = `${relativePath.replace(/\/+$/, '')}/index.html`;
        filePath = resolve(filePath, 'index.html');
        fileStats = await stat(filePath);

        const directoryDecision = evaluateDrawioRuntimeRequest({
          ...requestContext,
          relativePath
        });

        if (!directoryDecision.allowed) {
          denyDrawioRequest(response);
          return;
        }
      }

      const extension = extname(filePath).toLowerCase();
      const runtimeIndex =
        relativePath === 'index.html'
          ? Buffer.from(
              createDrawioRuntimeIndex(await readFile(filePath, 'utf8')),
              'utf8'
            )
          : undefined;
      response.setHeader(
        'Content-Type',
        mimeTypes[extension] ?? 'application/octet-stream'
      );
      response.setHeader(
        'Cache-Control',
        extension === '.html' ? 'no-store' : 'no-cache'
      );
      response.setHeader('Content-Length', runtimeIndex?.byteLength ?? fileStats.size);
      response.setHeader('X-Content-Type-Options', 'nosniff');

      if (runtimeIndex !== undefined) {
        response.setHeader(
          'Content-Security-Policy',
          `${DRAWIO_RUNTIME_CSP}; frame-ancestors 'self'`
        );
      }

      if (request.method === 'HEAD') {
        response.end();
        return;
      }

      if (runtimeIndex !== undefined) {
        response.end(runtimeIndex);
        return;
      }

      createReadStream(filePath).on('error', next).pipe(response);
    } catch (error) {
      if ((error as NodeJS.ErrnoException).code === 'ENOENT') {
        response.statusCode = 404;
        response.setHeader('Cache-Control', 'no-store');
        response.end('Not Found');
        return;
      }

      next(error);
    }
  };
}

function getHeader(value: string | string[] | undefined): string | undefined {
  return Array.isArray(value) ? value[0] : value;
}

function denyDrawioRequest(response: ServerResponse) {
  response.statusCode = 403;
  response.setHeader('Cache-Control', 'no-store');
  response.setHeader('X-Content-Type-Options', 'nosniff');
  response.end('Forbidden');
}

async function prepareDrawioRuntime(destination: string) {
  await cp(drawioRoot, destination, { recursive: true, force: true });
  await removeUnapprovedRuntimeFiles(destination, destination);

  const runtimeIndexPath = join(destination, 'index.html');
  const runtimeIndex = await readFile(runtimeIndexPath, 'utf8');
  await writeFile(runtimeIndexPath, createDrawioRuntimeIndex(runtimeIndex), 'utf8');
}

async function removeUnapprovedRuntimeFiles(directory: string, root: string) {
  const entries = await readdir(directory, { withFileTypes: true });

  await Promise.all(
    entries.map(async (entry) => {
      const fullPath = join(directory, entry.name);

      if (entry.isDirectory()) {
        if (entry.name.toLowerCase() === 'web-inf') {
          await rm(fullPath, { recursive: true, force: true });
          return;
        }

        await removeUnapprovedRuntimeFiles(fullPath, root);
        return;
      }

      const isRuntimeIndex = fullPath === join(root, 'index.html');
      if (extname(entry.name).toLowerCase() === '.html' && !isRuntimeIndex) {
        await unlink(fullPath);
      }
    })
  );
}

function drawioAssets(): Plugin {
  let config: ResolvedConfig | undefined;

  return {
    name: 'flowpact-drawio-assets',
    configResolved(resolvedConfig) {
      config = resolvedConfig;
    },
    configureServer(server) {
      server.middlewares.use('/drawio', createDrawioMiddleware(drawioRoot));
    },
    configurePreviewServer(server) {
      if (config === undefined) {
        throw new Error('Vite configuration was not resolved.');
      }

      const runtimeRoot = resolve(config.root, config.build.outDir, 'drawio');
      server.middlewares.use('/drawio', createDrawioMiddleware(runtimeRoot));
    },
    async closeBundle() {
      if (config?.command !== 'build') {
        return;
      }

      const destination = resolve(config.root, config.build.outDir, 'drawio');
      await prepareDrawioRuntime(destination);
    }
  };
}

export default defineConfig({
  plugins: [vue(), drawioAssets()],
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url))
    }
  },
  server: {
    host: '127.0.0.1',
    port: 5173,
    proxy: createDevelopmentApiProxy()
  },
  test: {
    environment: 'jsdom',
    globals: true,
    include: ['src/**/*.spec.ts']
  }
});
