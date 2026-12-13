export const DRAWIO_EDITOR_PATH = '/drawio/index.html';

export type DrawioExportFormat = 'png' | 'svg' | 'xml';

export const DRAWIO_CONFIG = {
  enableAi: false,
  enableChatGpt: false,
  enablePlantUml: false,
  hideMenus: ['file', 'extras', 'help'],
  hideMenuItems: [
    'about',
    'ai',
    'chatGpt',
    'claude',
    'embed',
    'exportAs',
    'fromText',
    'generate',
    'gemini',
    'help',
    'keyboardShortcuts',
    'language',
    'lastExport',
    'newWindow',
    'open',
    'openFrom',
    'plantUml',
    'plugins',
    'preferences',
    'publish',
    'saveAs',
    'settings',
    'share'
  ]
} as const;

export interface DrawioEditorMessage {
  event?: string;
  xml?: string;
  data?: string;
  format?: string;
  error?: string;
  href?: string;
}

export interface DrawioEditorUrlOptions {
  readOnly?: boolean;
}

export function createDrawioEditorUrl(options: DrawioEditorUrlOptions = {}): string {
  const parameters = new URLSearchParams({
    embed: '1',
    proto: 'json',
    configure: '1',
    spin: '1',
    modified: '1',
    keepmodified: '1',
    saveAndExit: '0',
    noExitBtn: '1',
    returnbounds: '1',
    lang: 'zh'
  });

  if (options.readOnly) {
    parameters.set('noSaveBtn', '1');
  }

  return `${DRAWIO_EDITOR_PATH}?${parameters.toString()}`;
}

export function parseDrawioMessage(raw: unknown): DrawioEditorMessage | null {
  if (typeof raw !== 'string') {
    return null;
  }

  try {
    const parsed: unknown = JSON.parse(raw);

    if (parsed === null || typeof parsed !== 'object') {
      return null;
    }

    return parsed as DrawioEditorMessage;
  } catch {
    return null;
  }
}

export function isTrustedDrawioMessage(
  event: Pick<MessageEvent, 'origin' | 'source'>,
  expectedSource: Window | null | undefined,
  expectedOrigin: string
): boolean {
  return (
    expectedSource !== null &&
    expectedSource !== undefined &&
    event.source === expectedSource &&
    event.origin === expectedOrigin
  );
}
