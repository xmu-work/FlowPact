export interface DrawioRuntimeRequest {
  relativePath: string;
  search: string;
  destination?: string;
  site?: string;
}

export type DrawioRuntimeDecision =
  | { allowed: true }
  | {
      allowed: false;
      reason: 'RAW_RUNTIME_PATH_BLOCKED' | 'TRUSTED_IFRAME_REQUIRED';
    };

export const DRAWIO_RUNTIME_CSP = [
  "default-src 'self' data: blob:",
  "connect-src 'self'",
  "img-src 'self' data: blob:",
  "media-src 'self' data: blob:",
  "font-src 'self' data:",
  "style-src 'self' 'unsafe-inline'",
  "script-src 'self' 'unsafe-eval' 'unsafe-inline' blob:",
  "worker-src 'self' blob:",
  "frame-src 'self'",
  "child-src 'self' blob:",
  "object-src 'none'",
  "base-uri 'none'",
  "form-action 'none'"
].join('; ');

const DRAWIO_RUNTIME_BOOTSTRAP = `<meta http-equiv="Content-Security-Policy" content="${DRAWIO_RUNTIME_CSP}">
    <script>
      (function () {
        var isTrustedEmbed = false;
        try {
          isTrustedEmbed =
            window.top !== window.self &&
            window.top.location.origin === window.location.origin &&
            new URLSearchParams(window.location.search).get('embed') === '1';
        } catch (error) {
          isTrustedEmbed = false;
        }

        if (!isTrustedEmbed) {
          document.documentElement.innerHTML =
            '<head><meta charset="utf-8"><title>FlowPact</title></head>' +
            '<body style="margin:0;display:grid;place-items:center;min-height:100vh;' +
            'font-family:sans-serif;color:#172033;background:#f4f7fb">' +
            '<main style="padding:32px;border:1px solid #dce3ee;border-radius:12px;' +
            'background:#fff">请从 FlowPact 工作台打开编辑器。</main></body>';
          window.stop();
        }
      })();
    </script>`;

export function createDrawioRuntimeIndex(source: string): string {
  if (!source.includes('<head>')) {
    throw new Error('draw.io runtime index is missing a head element.');
  }

  return source.replace('<head>', `<head>\n    ${DRAWIO_RUNTIME_BOOTSTRAP}`);
}

export function evaluateDrawioRuntimeRequest({
  relativePath,
  search,
  destination,
  site
}: DrawioRuntimeRequest): DrawioRuntimeDecision {
  const normalizedPath = normalizeRuntimePath(relativePath);
  const pathSegments = normalizedPath.split('/');

  if (
    pathSegments.some(
      (segment) =>
        segment === '..' ||
        segment.startsWith('.') ||
        segment.toLowerCase() === 'web-inf'
    )
  ) {
    return { allowed: false, reason: 'RAW_RUNTIME_PATH_BLOCKED' };
  }

  if (!normalizedPath.toLowerCase().endsWith('.html')) {
    return { allowed: true };
  }

  if (normalizedPath !== 'index.html') {
    return { allowed: false, reason: 'RAW_RUNTIME_PATH_BLOCKED' };
  }

  const parameters = new URLSearchParams(
    search.startsWith('?') ? search.slice(1) : search
  );
  const isTrustedEmbed =
    parameters.get('embed') === '1' &&
    destination?.toLowerCase() === 'iframe' &&
    site?.toLowerCase() === 'same-origin';

  return isTrustedEmbed
    ? { allowed: true }
    : { allowed: false, reason: 'TRUSTED_IFRAME_REQUIRED' };
}

function normalizeRuntimePath(relativePath: string): string {
  const normalized = relativePath.replaceAll('\\', '/').replace(/^\/+/, '');

  return normalized === '' || normalized.endsWith('/')
    ? `${normalized}index.html`
    : normalized;
}
