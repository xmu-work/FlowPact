export const WORKSPACE_CHANGED_EVENT = 'flowpact:workspace-changed';

export function notifyWorkspaceChanged() {
  window.dispatchEvent(new Event(WORKSPACE_CHANGED_EVENT));
}
