import {
  createDevelopmentApiProxy,
  defaultDevelopmentApiTarget
} from '../../development-api-proxy';

describe('development API proxy', () => {
  it('proxies API requests to the local backend by default', () => {
    const proxy = createDevelopmentApiProxy();

    expect(proxy['/api']?.target).toBe(defaultDevelopmentApiTarget);
    expect(proxy['/api']?.changeOrigin).toBe(false);
  });

  it('allows the local backend target to be overridden', () => {
    const proxy = createDevelopmentApiProxy('http://127.0.0.1:5081');

    expect(proxy['/api']?.target).toBe('http://127.0.0.1:5081');
  });
});
