import { createReadStream } from 'node:fs';
import { cp, stat } from 'node:fs/promises';
import { extname, resolve, sep } from 'node:path';
import { fileURLToPath, URL } from 'node:url';

import vue from '@vitejs/plugin-vue';
import type { Plugin, ResolvedConfig } from 'vite';
import { defineConfig } from 'vitest/config';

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

function drawioAssets(): Plugin {
  let config: ResolvedConfig | undefined;

  return {
    name: 'flowpact-drawio-assets',
    configResolved(resolvedConfig) {
      config = resolvedConfig;
    },
    configureServer(server) {
      server.middlewares.use('/drawio', async (request, response, next) => {
        if (request.method !== 'GET' && request.method !== 'HEAD') {
          next();
          return;
        }

        try {
          const requestUrl = new URL(request.url ?? '/', 'http://flowpact.local');
          const requestedPath = decodeURIComponent(requestUrl.pathname).replace(/^\/+/, '');
          const relativePath = requestedPath || 'index.html';
          let filePath = resolve(drawioRoot, relativePath);

          if (filePath !== drawioRoot && !filePath.startsWith(`${drawioRoot}${sep}`)) {
            response.statusCode = 403;
            response.end('Forbidden');
            return;
          }

          let fileStats = await stat(filePath);
          if (fileStats.isDirectory()) {
            filePath = resolve(filePath, 'index.html');
            fileStats = await stat(filePath);
          }

          response.setHeader(
            'Content-Type',
            mimeTypes[extname(filePath).toLowerCase()] ?? 'application/octet-stream'
          );
          response.setHeader('Cache-Control', 'no-cache');
          response.setHeader('Content-Length', fileStats.size);
          response.setHeader('X-Content-Type-Options', 'nosniff');

          if (request.method === 'HEAD') {
            response.end();
            return;
          }

          createReadStream(filePath).on('error', next).pipe(response);
        } catch (error) {
          if ((error as NodeJS.ErrnoException).code === 'ENOENT') {
            next();
            return;
          }

          next(error);
        }
      });
    },
    async closeBundle() {
      if (config?.command !== 'build') {
        return;
      }

      const destination = resolve(config.root, config.build.outDir, 'drawio');
      await cp(drawioRoot, destination, { recursive: true, force: true });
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
    port: 5173
  },
  test: {
    environment: 'jsdom',
    globals: true,
    include: ['src/**/*.spec.ts']
  }
});
