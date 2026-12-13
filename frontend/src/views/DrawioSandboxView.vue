<script setup lang="ts">
import { ElButton } from 'element-plus';
import 'element-plus/es/components/button/style/css';
import { computed, ref } from 'vue';

import DrawioEditor from '@/features/editor/DrawioEditor.vue';

const initialXml = `<mxfile host="FlowPact">
  <diagram id="flowpact-sandbox" name="Page-1">
    <mxGraphModel dx="1200" dy="800" grid="1" gridSize="10" guides="1" tooltips="1" connect="1" arrows="1" fold="1" page="1" pageScale="1" pageWidth="1169" pageHeight="827" math="0" shadow="0">
      <root>
        <mxCell id="0" />
        <mxCell id="1" parent="0" />
        <mxCell id="2" value="FlowPact" style="rounded=1;whiteSpace=wrap;html=1;fillColor=#eaf0ff;strokeColor=#1f5eff;fontColor=#172033;" vertex="1" parent="1">
          <mxGeometry x="120" y="120" width="180" height="70" as="geometry" />
        </mxCell>
      </root>
    </mxGraphModel>
  </diagram>
</mxfile>`;

const currentXml = ref(initialXml);
const status = ref('等待 draw.io 初始化');
const ready = ref(false);
const pendingDownload = ref(false);
const editor = ref<InstanceType<typeof DrawioEditor> | null>(null);
const lastSavedSize = computed(() => new Blob([currentXml.value]).size);

function download(filename: string, content: string, type: string) {
  const link = document.createElement('a');
  link.href = URL.createObjectURL(new Blob([content], { type }));
  link.download = filename;
  link.click();
  URL.revokeObjectURL(link.href);
}

function downloadDataUri(filename: string, dataUri: string) {
  const link = document.createElement('a');
  link.href = dataUri;
  link.download = filename;
  link.click();
}

function handleReady() {
  ready.value = true;
  status.value = 'draw.io 已加载，消息通道正常';
}

function handleSave(xml: string) {
  currentXml.value = xml;
  status.value = `已收到保存事件，${new Blob([xml]).size} 字节`;

  if (pendingDownload.value) {
    pendingDownload.value = false;
    download('flowpact.drawio', xml, 'application/vnd.jgraph.mxfile');
  }
}

function handleExport(payload: { format: string; data: string }) {
  if (payload.format === 'png') {
    downloadDataUri('flowpact.png', payload.data);
  } else if (payload.format === 'svg') {
    download('flowpact.svg', payload.data, 'image/svg+xml');
  } else if (payload.format === 'xml') {
    download('flowpact.drawio', payload.data, 'application/vnd.jgraph.mxfile');
  }
}

function requestDrawioDownload() {
  pendingDownload.value = true;
  editor.value?.requestSave();
}
</script>

<template>
  <main class="sandbox">
    <header class="sandbox__header">
      <div>
        <p class="sandbox__eyebrow">仅开发环境可见</p>
        <h1>draw.io 自托管集成验证</h1>
        <p>
          当前页面不连接数据库，仅验证本地加载、原始 XML 消息和浏览器端导出。
        </p>
      </div>
      <div class="sandbox__actions">
        <el-button :disabled="!ready" @click="editor?.exportDiagram('png')">
          导出 PNG
        </el-button>
        <el-button :disabled="!ready" @click="editor?.exportDiagram('svg')">
          导出 SVG
        </el-button>
        <el-button :disabled="!ready" @click="requestDrawioDownload">
          下载 .drawio
        </el-button>
      </div>
    </header>

    <section class="sandbox__status" aria-live="polite">
      <span :class="['sandbox__dot', { 'sandbox__dot--ready': ready }]" />
      <span>{{ status }}</span>
      <span>当前 XML：{{ lastSavedSize }} 字节</span>
    </section>

    <DrawioEditor
      ref="editor"
      :xml="initialXml"
      title="FlowPact draw.io 技术验证"
      @ready="handleReady"
      @save="handleSave"
      @change="currentXml = $event"
      @export="handleExport"
      @blocked-link="status = `已阻止外部链接：${$event}`"
      @error="status = $event"
    />
  </main>
</template>

<style scoped>
.sandbox {
  display: grid;
  gap: var(--space-4);
  padding: var(--space-6);
}

.sandbox__header {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
  gap: var(--space-6);
}

.sandbox__header h1 {
  margin: 0;
  font-size: var(--font-size-xl);
}

.sandbox__header p {
  max-width: 760px;
  margin: var(--space-2) 0 0;
  color: var(--color-text-secondary);
}

.sandbox__eyebrow {
  color: var(--color-primary) !important;
  font-size: var(--font-size-sm);
  font-weight: 700;
}

.sandbox__actions {
  display: flex;
  flex: none;
  gap: var(--space-2);
}

.sandbox__status {
  display: flex;
  align-items: center;
  gap: var(--space-3);
  padding: var(--space-3) var(--space-4);
  border: 1px solid var(--color-border);
  border-radius: var(--radius-md);
  color: var(--color-text-secondary);
  background: var(--color-surface);
  font-size: var(--font-size-sm);
}

.sandbox__dot {
  width: 8px;
  height: 8px;
  border-radius: 999px;
  background: #d97706;
}

.sandbox__dot--ready {
  background: #059669;
}
</style>
