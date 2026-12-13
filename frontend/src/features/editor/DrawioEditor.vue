<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';

import {
  createDrawioEditorUrl,
  DRAWIO_CONFIG,
  isTrustedDrawioMessage,
  parseDrawioMessage,
  type DrawioEditorMessage,
  type DrawioExportFormat
} from './drawio-protocol';

interface DrawioExportPayload {
  format: string;
  data: string;
}

const props = withDefaults(
  defineProps<{
    xml: string;
    title?: string;
    readOnly?: boolean;
  }>(),
  {
    title: '未命名图',
    readOnly: false
  }
);

const emit = defineEmits<{
  ready: [];
  change: [xml: string];
  save: [xml: string];
  export: [payload: DrawioExportPayload];
  blockedLink: [href: string];
  error: [message: string];
}>();

const iframe = ref<HTMLIFrameElement | null>(null);
const isReady = ref(false);
const editorUrl = computed(() => createDrawioEditorUrl({ readOnly: props.readOnly }));

function postToDrawio(payload: Record<string, unknown>) {
  iframe.value?.contentWindow?.postMessage(JSON.stringify(payload), window.location.origin);
}

function loadDiagram() {
  postToDrawio({
    action: 'load',
    xml: props.xml,
    title: props.title,
    autosave: 0,
    readOnly: props.readOnly
  });
}

function requestSave() {
  postToDrawio({
    action: 'invokeAction',
    actionName: 'save'
  });
}

function exportDiagram(format: DrawioExportFormat) {
  postToDrawio({
    action: 'export',
    format,
    asText: format === 'svg',
    embedImages: true,
    embedFonts: true
  });
}

function handleMessage(event: MessageEvent) {
  if (!isTrustedDrawioMessage(event, iframe.value?.contentWindow, window.location.origin)) {
    return;
  }

  const message = parseDrawioMessage(event.data);
  if (message === null) {
    return;
  }

  handleDrawioEvent(message);
}

function handleDrawioEvent(message: DrawioEditorMessage) {
  switch (message.event) {
    case 'configure':
      postToDrawio({
        action: 'configure',
        config: DRAWIO_CONFIG
      });
      break;
    case 'init':
      loadDiagram();
      break;
    case 'load':
      if (message.error) {
        emit('error', `图加载失败：${message.error}`);
        return;
      }

      isReady.value = true;
      emit('ready');
      break;
    case 'autosave':
      if (message.xml) {
        emit('change', message.xml);
      }
      break;
    case 'save':
      if (message.xml) {
        emit('save', message.xml);
      }
      break;
    case 'export':
      handleExportMessage(message);
      break;
    case 'openLink':
      emit('blockedLink', message.href ?? '未知链接');
      break;
    default:
      if (message.error) {
        emit('error', message.error);
      }
  }
}

function handleExportMessage(message: DrawioEditorMessage) {
  if (message.event !== 'export') {
    return;
  }

  const format = message.format ?? '';
  const data = message.data ?? '';

  if (format === 'xml') {
    emit('export', { format, data: message.xml ?? data });
    return;
  }

  if (data) {
    emit('export', { format, data });
  }
}

function handleIframeLoad() {
  isReady.value = false;
}

watch(
  () => props.xml,
  () => {
    if (isReady.value) {
      loadDiagram();
    }
  }
);

onMounted(() => {
  window.addEventListener('message', handleMessage);
});

onBeforeUnmount(() => {
  window.removeEventListener('message', handleMessage);
});

defineExpose({
  exportDiagram,
  requestSave,
  isReady
});
</script>

<template>
  <div class="drawio-editor" data-testid="drawio-editor">
    <iframe
      ref="iframe"
      class="drawio-editor__frame"
      :src="editorUrl"
      :title="`${title} - draw.io 编辑器`"
      sandbox="allow-downloads allow-forms allow-same-origin allow-scripts"
      referrerpolicy="no-referrer"
      @load="handleIframeLoad"
    />
  </div>
</template>

<style scoped>
.drawio-editor {
  width: 100%;
  min-height: 680px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  background: var(--color-surface);
}

.drawio-editor__frame {
  display: block;
  width: 100%;
  min-height: 680px;
  border: 0;
}
</style>
