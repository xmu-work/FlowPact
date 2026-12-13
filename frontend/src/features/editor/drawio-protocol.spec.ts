import {
  createDrawioEditorUrl,
  DRAWIO_CONFIG,
  DRAWIO_EDITOR_PATH,
  isTrustedDrawioMessage,
  parseDrawioMessage
} from './drawio-protocol';

describe('draw.io message protocol', () => {
  it('creates a same-origin embedded editor URL without an exit button', () => {
    const url = new URL(createDrawioEditorUrl(), 'http://localhost:5173');

    expect(url.pathname).toBe(DRAWIO_EDITOR_PATH);
    expect(url.origin).toBe('http://localhost:5173');
    expect(url.searchParams.get('embed')).toBe('1');
    expect(url.searchParams.get('proto')).toBe('json');
    expect(url.searchParams.get('configure')).toBe('1');
    expect(url.searchParams.get('noExitBtn')).toBe('1');
    expect(url.searchParams.get('noSaveBtn')).toBeNull();
  });

  it('disables saving in read-only mode', () => {
    const url = new URL(
      createDrawioEditorUrl({ readOnly: true }),
      'http://localhost:5173'
    );

    expect(url.searchParams.get('noSaveBtn')).toBe('1');
  });

  it('removes unrelated and online-only menu entries', () => {
    expect(DRAWIO_CONFIG.hideMenus).toEqual(expect.arrayContaining(['file', 'extras', 'help']));
    expect(DRAWIO_CONFIG.hideMenuItems).toEqual(
      expect.arrayContaining(['share', 'plugins', 'generate', 'about'])
    );
    expect(DRAWIO_CONFIG.enableAi).toBe(false);
  });

  it('accepts only messages from the iframe and expected origin', () => {
    const frameWindow = {} as Window;

    expect(
      isTrustedDrawioMessage(
        { source: frameWindow, origin: 'http://localhost:5173' },
        frameWindow,
        'http://localhost:5173'
      )
    ).toBe(true);

    expect(
      isTrustedDrawioMessage(
        { source: frameWindow, origin: 'https://example.com' },
        frameWindow,
        'http://localhost:5173'
      )
    ).toBe(false);
  });

  it('rejects malformed draw.io messages', () => {
    expect(parseDrawioMessage('not-json')).toBeNull();
    expect(parseDrawioMessage(JSON.stringify({ event: 'init' }))).toEqual({
      event: 'init'
    });
  });
});
