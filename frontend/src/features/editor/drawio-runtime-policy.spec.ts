import {
  createDrawioRuntimeIndex,
  DRAWIO_RUNTIME_CSP,
  evaluateDrawioRuntimeRequest
} from './drawio-runtime-policy';

describe('draw.io runtime policy', () => {
  it('allows only same-origin embedded requests for index.html', () => {
    expect(
      evaluateDrawioRuntimeRequest({
        relativePath: 'index.html',
        search: '?embed=1&proto=json&configure=1',
        destination: 'iframe',
        site: 'same-origin'
      })
    ).toEqual({ allowed: true });
  });

  it('rejects direct navigation even when embed=1 is supplied', () => {
    expect(
      evaluateDrawioRuntimeRequest({
        relativePath: 'index.html',
        search: '?embed=1',
        destination: 'document',
        site: 'same-origin'
      })
    ).toEqual({ allowed: false, reason: 'TRUSTED_IFRAME_REQUIRED' });
  });

  it.each([
    ['teams.html', '?embed=1', 'iframe', 'same-origin'],
    ['onedrive3.html', '', 'document', 'same-origin'],
    ['nested/help.html', '', 'document', 'same-origin'],
    ['WEB-INF/dropbox_client_secret', '', 'document', 'same-origin']
  ])(
    'rejects raw runtime path %s',
    (relativePath, search, destination, site) => {
      expect(
        evaluateDrawioRuntimeRequest({
          relativePath,
          search,
          destination,
          site
        })
      ).toEqual({ allowed: false, reason: 'RAW_RUNTIME_PATH_BLOCKED' });
    }
  );

  it('allows ordinary draw.io static assets', () => {
    expect(
      evaluateDrawioRuntimeRequest({
        relativePath: 'js/app.min.js',
        search: '',
        destination: 'script',
        site: 'same-origin'
      })
    ).toEqual({ allowed: true });
  });

  it('injects an offline CSP and top-level navigation guard into built index.html', () => {
    const runtimeIndex = createDrawioRuntimeIndex(
      '<!DOCTYPE html><html><head><script src="js/bootstrap.js"></script></head><body></body></html>'
    );

    expect(runtimeIndex).toContain('http-equiv="Content-Security-Policy"');
    expect(runtimeIndex).toContain(`content="${DRAWIO_RUNTIME_CSP}"`);
    expect(runtimeIndex).toContain("window.top.location.origin");
    expect(runtimeIndex.indexOf('window.top.location.origin')).toBeLessThan(
      runtimeIndex.indexOf('js/bootstrap.js')
    );
  });
});
