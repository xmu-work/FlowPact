<script setup lang="ts">
import {
  ElButton,
  ElDialog,
  ElMessage,
  ElMessageBox
} from 'element-plus';
import { computed, onMounted, ref } from 'vue';
import { onBeforeRouteLeave, useRoute, useRouter } from 'vue-router';

import { flowPactApi } from '@/api';
import {
  ApiError,
  type DiagramContent,
  type DiagramDetail,
  type DiagramVersionPreview,
  type DiagramVersionSummary
} from '@/api/contracts';
import AppIcon from '@/components/AppIcon.vue';
import AppShell from '@/components/AppShell.vue';
import DiagramSharingDialog from '@/components/DiagramSharingDialog.vue';
import DrawioEditor from '@/features/editor/DrawioEditor.vue';
import type { DrawioExportFormat } from '@/features/editor/drawio-protocol';
import { formatBytes, formatDateTime } from '@/shared/format';

interface DrawioExportPayload {
  format: string;
  data: string;
}

const route = useRoute();
const router = useRouter();
const diagram = ref<DiagramDetail | null>(null);
const content = ref('');
const currentVersionNo = ref(0);
const loading = ref(true);
const errorMessage = ref('');
const editorReady = ref(false);
const saving = ref(false);
const dirty = ref(false);
const lastSavedAt = ref<string | null>(null);
const editor = ref<InstanceType<typeof DrawioEditor> | null>(null);
const versionDialogVisible = ref(false);
const versions = ref<DiagramVersionSummary[]>([]);
const versionsLoading = ref(false);
const selectedVersionNo = ref<number | null>(null);
const versionPreview = ref<DiagramVersionPreview | null>(null);
const previewLoading = ref(false);
const restoringVersion = ref(false);
const sharingDialogVisible = ref(false);

const diagramId = computed(() => String(route.params.id));
const readOnly = computed(() => diagram.value?.readOnly ?? true);

async function loadDiagram() {
  loading.value = true;
  errorMessage.value = '';
  try {
    const [detail, diagramContent] = await Promise.all([
      flowPactApi.getDiagram(diagramId.value),
      flowPactApi.getDiagramContent(diagramId.value)
    ]);
    diagram.value = detail;
    content.value = diagramContent.content;
    currentVersionNo.value = diagramContent.currentVersionNo;
    lastSavedAt.value = diagramContent.updatedAt;
  } catch (error) {
    errorMessage.value =
      error instanceof Error ? error.message : '图加载失败，请稍后重试';
  } finally {
    loading.value = false;
  }
}

function requestSave() {
  if (!readOnly.value) {
    editor.value?.requestSave();
  }
}

async function saveContent(xml: string, baseVersionNo: number) {
  if (diagram.value === null) {
    return;
  }

  saving.value = true;
  try {
    const saved: DiagramContent = await flowPactApi.saveDiagramContent(
      diagram.value.id,
      {
        content: xml,
        baseVersionNo
      }
    );
    currentVersionNo.value = saved.currentVersionNo;
    content.value = saved.content;
    lastSavedAt.value = saved.updatedAt;
    dirty.value = false;
    ElMessage.success(`保存成功，当前为第 ${saved.currentVersionNo} 版`);
  } catch (error) {
    if (
      error instanceof ApiError &&
      error.code === 'DIAGRAM_VERSION_CONFLICT' &&
      error.details.currentVersionNo !== undefined
    ) {
      await handleVersionConflict(xml, error.details.currentVersionNo);
      return;
    }

    ElMessage.error(error instanceof Error ? error.message : '保存失败');
  } finally {
    saving.value = false;
  }
}

async function handleVersionConflict(xml: string, currentVersion: number) {
  try {
    await ElMessageBox.confirm(
      '这张图已被其他编辑者保存。放弃会丢弃你本次修改；覆盖会用当前画布内容生成一个新版本。',
      '检测到版本冲突',
      {
        confirmButtonText: '覆盖保存',
        cancelButtonText: '放弃本次修改',
        distinguishCancelAndClose: true,
        type: 'warning'
      }
    );
    currentVersionNo.value = currentVersion;
    await saveContent(xml, currentVersion);
  } catch (action) {
    if (action === 'cancel' || action === 'close') {
      void loadDiagram();
    }
  }
}

async function openVersionHistory() {
  versionDialogVisible.value = true;
  versionsLoading.value = true;
  versionPreview.value = null;
  selectedVersionNo.value = null;
  try {
    versions.value = await flowPactApi.listDiagramVersions(diagramId.value);
    const current =
      versions.value.find((version) => version.isCurrent) ??
      versions.value[0];
    if (current !== undefined) {
      await selectVersion(current.versionNo);
    }
  } catch (error) {
    ElMessage.error(
      error instanceof Error ? error.message : '加载历史版本失败'
    );
  } finally {
    versionsLoading.value = false;
  }
}

async function selectVersion(versionNo: number) {
  selectedVersionNo.value = versionNo;
  previewLoading.value = true;
  try {
    versionPreview.value = await flowPactApi.previewDiagramVersion(
      diagramId.value,
      versionNo
    );
  } catch (error) {
    versionPreview.value = null;
    ElMessage.error(
      error instanceof Error ? error.message : '预览历史版本失败'
    );
  } finally {
    previewLoading.value = false;
  }
}

async function restoreSelectedVersion() {
  if (
    selectedVersionNo.value === null ||
    versionPreview.value === null ||
    readOnly.value
  ) {
    return;
  }

  try {
    await ElMessageBox.confirm(
      `将用第 ${selectedVersionNo.value} 版内容生成一个新版本，现有历史记录不会被改写。`,
      '回滚历史版本',
      {
        confirmButtonText: '确认回滚',
        cancelButtonText: '取消',
        type: 'warning'
      }
    );
    restoringVersion.value = true;
    const restored = await flowPactApi.restoreDiagramVersion(
      diagramId.value,
      selectedVersionNo.value
    );
    content.value = restored.content;
    currentVersionNo.value = restored.currentVersionNo;
    lastSavedAt.value = restored.updatedAt;
    dirty.value = false;
    versionDialogVisible.value = false;
    ElMessage.success(
      `已回滚，并生成第 ${restored.currentVersionNo} 版`
    );
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(
        error instanceof Error ? error.message : '回滚历史版本失败'
      );
    }
  } finally {
    restoringVersion.value = false;
  }
}

function handleSave(xml: string) {
  if (readOnly.value) {
    return;
  }
  void saveContent(xml, currentVersionNo.value);
}

function handleChange() {
  if (!readOnly.value) {
    dirty.value = true;
  }
}

function requestExport(format: DrawioExportFormat) {
  if (diagram.value?.canExport) {
    editor.value?.exportDiagram(format);
  }
}

async function downloadRawXml() {
  if (diagram.value === null || !diagram.value.canExport) {
    return;
  }
  try {
    const rawXml = await flowPactApi.exportDiagramDrawio(diagram.value.id);
    downloadFile(
      `${safeFileName(diagram.value.title)}.drawio`,
      rawXml,
      'application/vnd.jgraph.mxfile'
    );
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '导出失败');
  }
}

function handleExport(payload: DrawioExportPayload) {
  if (diagram.value === null) {
    return;
  }

  const baseName = safeFileName(diagram.value.title);
  if (payload.format === 'png') {
    downloadDataUri(`${baseName}.png`, payload.data);
  } else if (payload.format === 'svg') {
    downloadFile(`${baseName}.svg`, payload.data, 'image/svg+xml');
  } else if (payload.format === 'xml') {
    downloadFile(
      `${baseName}.drawio`,
      payload.data,
      'application/vnd.jgraph.mxfile'
    );
  }
}

function handleBlockedLink(href: string) {
  ElMessage.warning(`已阻止离开 FlowPact 的外部链接：${href}`);
}

function downloadFile(filename: string, data: string, type: string) {
  const url = URL.createObjectURL(new Blob([data], { type }));
  const link = document.createElement('a');
  link.href = url;
  link.download = filename;
  link.click();
  URL.revokeObjectURL(url);
}

function downloadDataUri(filename: string, dataUri: string) {
  const link = document.createElement('a');
  link.href = dataUri;
  link.download = filename;
  link.click();
}

function safeFileName(value: string): string {
  return value.replace(/[\\/:*?"<>|]/g, '-').trim() || '未命名图';
}

function goBack() {
  void router.push({ name: 'my-diagrams' });
}

onBeforeRouteLeave(async () => {
  if (!dirty.value) {
    return true;
  }

  try {
    await ElMessageBox.confirm(
      '当前画布有尚未保存的修改，离开后将丢失这些修改。',
      '离开编辑器',
      {
        confirmButtonText: '仍然离开',
        cancelButtonText: '继续编辑',
        type: 'warning'
      }
    );
    return true;
  } catch {
    return false;
  }
});

onMounted(loadDiagram);
</script>

<template>
  <AppShell>
    <div class="editor-topbar">
      <div class="editor-topbar__left">
        <button type="button" class="icon-button" title="返回图列表" @click="goBack">
          <AppIcon name="arrowLeft" :size="18" />
        </button>
        <div class="editor-heading">
          <div class="breadcrumb">我的图 / {{ diagram?.folderName ?? '根目录' }}</div>
          <h1>{{ diagram?.title ?? '正在加载…' }}</h1>
        </div>
        <span v-if="diagram" class="access-badge" :class="{ 'access-badge--readonly': readOnly }">
          {{ readOnly ? '只读查看' : diagram.access === 'Owner' ? '所有者' : '编辑协作者' }}
        </span>
      </div>

      <div v-if="diagram" class="editor-actions">
        <span class="save-status">
          <span :class="['save-status__dot', { 'save-status__dot--dirty': dirty }]" />
          {{ dirty ? '有未保存修改' : `已保存 · 第 ${currentVersionNo} 版` }}
        </span>
        <el-button
          v-if="diagram.canShare"
          @click="sharingDialogVisible = true"
        >
          分享与协作
        </el-button>
        <el-button @click="openVersionHistory">
          历史版本
        </el-button>
        <el-button v-if="diagram.canExport" @click="requestExport('png')">
          <AppIcon name="image" :size="14" />
          PNG
        </el-button>
        <el-button v-if="diagram.canExport" @click="requestExport('svg')">
          <AppIcon name="image" :size="14" />
          SVG
        </el-button>
        <el-button v-if="diagram.canExport" @click="downloadRawXml">
          <AppIcon name="code" :size="14" />
          .drawio
        </el-button>
        <el-button
          v-if="!readOnly"
          type="primary"
          :loading="saving"
          :disabled="!editorReady"
          @click="requestSave"
        >
          <AppIcon name="save" :size="14" />
          保存
        </el-button>
      </div>
    </div>

    <section class="editor-meta">
      <span>大小 {{ formatBytes(diagram?.sizeBytes ?? 0) }}</span>
      <span>最近保存 {{ formatDateTime(lastSavedAt) }}</span>
      <span>原始 XML 由服务端存储，不在内容层解释</span>
    </section>

    <section v-if="loading" class="editor-loading">
      <span class="editor-loading__spinner" />
      <p>正在加载 draw.io 编辑器…</p>
    </section>

    <section v-else-if="errorMessage" class="editor-error">
      <span class="editor-error__icon">
        <AppIcon name="diagram" :size="28" />
      </span>
      <h2>无法打开这张图</h2>
      <p>{{ errorMessage }}</p>
      <el-button type="primary" @click="goBack">返回我的图</el-button>
    </section>

    <DrawioEditor
      v-else
      ref="editor"
      :xml="content"
      :title="diagram?.title"
      :read-only="readOnly"
      @ready="editorReady = true"
      @change="handleChange"
      @save="handleSave"
      @export="handleExport"
      @blocked-link="handleBlockedLink"
      @error="ElMessage.error"
    />

    <el-dialog
      v-model="versionDialogVisible"
      title="历史版本"
      width="760px"
      append-to-body
    >
      <div class="version-history">
        <aside class="version-history__list">
          <div v-if="versionsLoading" class="version-history__state">
            正在读取版本…
          </div>
          <div v-else-if="versions.length === 0" class="version-history__state">
            暂无历史版本
          </div>
          <template v-else>
            <button
              v-for="version in versions"
              :key="version.versionNo"
              type="button"
              class="version-item"
              :class="{ 'version-item--selected': selectedVersionNo === version.versionNo }"
              @click="selectVersion(version.versionNo)"
            >
              <span>
                <strong>第 {{ version.versionNo }} 版</strong>
                <small v-if="version.isCurrent">当前版本</small>
                <small v-else-if="version.sourceVersionNo !== null">
                  回滚自第 {{ version.sourceVersionNo }} 版
                </small>
              </span>
              <span class="version-item__meta">
                {{ formatDateTime(version.createdAt) }}
                · {{ formatBytes(version.sizeBytes) }}
              </span>
            </button>
          </template>
        </aside>

        <section class="version-history__preview">
          <div v-if="previewLoading" class="version-history__state">
            正在加载版本内容…
          </div>
          <template v-else-if="versionPreview">
            <header>
              <div>
                <strong>第 {{ versionPreview.versionNo }} 版原始内容</strong>
                <span>{{ versionPreview.createdAt ? formatDateTime(versionPreview.createdAt) : '' }}</span>
              </div>
              <span>{{ formatBytes(versionPreview.sizeBytes) }}</span>
            </header>
            <pre>{{ versionPreview.content }}</pre>
            <footer>
              <span>回滚会生成新版本，不改写所选快照。</span>
              <el-button
                v-if="!readOnly"
                type="primary"
                :loading="restoringVersion"
                :disabled="
                  versionPreview.versionNo === currentVersionNo
                "
                @click="restoreSelectedVersion"
              >
                回滚到此版本
              </el-button>
            </footer>
          </template>
          <div v-else class="version-history__state">
            请选择左侧版本查看原始 XML
          </div>
        </section>
      </div>
    </el-dialog>

    <DiagramSharingDialog
      v-if="diagram"
      v-model="sharingDialogVisible"
      :diagram-id="diagram.id"
      :title="diagram.title"
      @changed="loadDiagram"
    />
  </AppShell>
</template>

<style scoped>
.editor-topbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 24px;
  margin-bottom: 12px;
}

.editor-topbar__left,
.editor-actions {
  display: flex;
  align-items: center;
}

.editor-topbar__left {
  min-width: 0;
  gap: 12px;
}

.editor-actions {
  flex: none;
  gap: 7px;
}

.editor-actions :deep(.el-button) {
  display: inline-flex;
  height: 34px;
  align-items: center;
  gap: 6px;
  border-radius: 7px;
  font-size: 11px;
}

.icon-button {
  display: grid;
  width: 34px;
  height: 34px;
  flex: none;
  place-items: center;
  border: 1px solid var(--color-border);
  border-radius: 8px;
  color: #556277;
  background: #fff;
  cursor: pointer;
}

.editor-heading {
  min-width: 0;
}

.editor-heading h1 {
  max-width: 420px;
  margin: 3px 0 0;
  overflow: hidden;
  font-size: 18px;
  letter-spacing: -0.02em;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.breadcrumb {
  color: #7c899c;
  font-size: 10px;
}

.access-badge {
  flex: none;
  padding: 5px 8px;
  border-radius: 99px;
  color: #2459c8;
  background: #edf3ff;
  font-size: 10px;
  font-weight: 650;
}

.access-badge--readonly {
  color: #667085;
  background: #f1f4f8;
}

.save-status {
  display: flex;
  align-items: center;
  gap: 6px;
  margin-right: 4px;
  color: #778397;
  font-size: 10px;
  white-space: nowrap;
}

.save-status__dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: #22c55e;
}

.save-status__dot--dirty {
  background: #f59e0b;
}

.editor-meta {
  display: flex;
  align-items: center;
  gap: 18px;
  margin-bottom: 10px;
  color: #8995a8;
  font-size: 10px;
}

.editor-meta span + span {
  position: relative;
}

.editor-meta span + span::before {
  position: absolute;
  top: 50%;
  left: -10px;
  width: 3px;
  height: 3px;
  border-radius: 50%;
  background: #bcc5d2;
  content: "";
}

.editor-loading,
.editor-error {
  display: grid;
  min-height: 680px;
  place-items: center;
  align-content: center;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: #fff;
  text-align: center;
}

.editor-loading__spinner {
  width: 30px;
  height: 30px;
  border: 3px solid #dfe7f2;
  border-top-color: #2563eb;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

.editor-loading p {
  margin: 14px 0 0;
  color: #778397;
  font-size: 12px;
}

.editor-error__icon {
  display: grid;
  width: 62px;
  height: 62px;
  place-items: center;
  border-radius: 16px;
  color: #5478c8;
  background: #edf3ff;
}

.editor-error h2 {
  margin: 17px 0 7px;
  font-size: 18px;
}

.editor-error p {
  margin: 0 0 18px;
  color: #778397;
  font-size: 12px;
}

.version-history {
  display: grid;
  min-height: 440px;
  grid-template-columns: 220px 1fr;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 10px;
}

.version-history__list {
  max-height: 440px;
  padding: 8px;
  overflow-y: auto;
  border-right: 1px solid var(--color-border);
  background: #f8fafc;
}

.version-item {
  display: flex;
  width: 100%;
  flex-direction: column;
  gap: 6px;
  margin-bottom: 5px;
  padding: 10px;
  border: 1px solid transparent;
  border-radius: 8px;
  color: var(--color-text);
  background: transparent;
  cursor: pointer;
  text-align: left;
}

.version-item:hover,
.version-item--selected {
  border-color: #cbd8f5;
  background: #edf3ff;
}

.version-item strong,
.version-item small {
  display: inline-block;
}

.version-item strong {
  font-size: 12px;
}

.version-item small {
  margin-left: 6px;
  color: #5170af;
  font-size: 10px;
}

.version-item__meta {
  color: #8290a5;
  font-size: 10px;
}

.version-history__preview {
  display: flex;
  min-width: 0;
  flex-direction: column;
  background: #fff;
}

.version-history__preview header,
.version-history__preview footer {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  padding: 12px 14px;
}

.version-history__preview header {
  border-bottom: 1px solid var(--color-border);
}

.version-history__preview header div {
  display: flex;
  flex-direction: column;
  gap: 3px;
}

.version-history__preview header strong {
  font-size: 12px;
}

.version-history__preview header span,
.version-history__preview footer span {
  color: #7b8799;
  font-size: 10px;
}

.version-history__preview pre {
  min-height: 0;
  flex: 1;
  margin: 0;
  padding: 14px;
  overflow: auto;
  color: #344054;
  background: #fbfcfe;
  font-family: Consolas, "Courier New", monospace;
  font-size: 11px;
  line-height: 1.55;
  white-space: pre-wrap;
  word-break: break-all;
}

.version-history__preview footer {
  border-top: 1px solid var(--color-border);
}

.version-history__state {
  display: grid;
  min-height: 180px;
  flex: 1;
  place-items: center;
  padding: 20px;
  color: #7b8799;
  font-size: 12px;
  text-align: center;
}

@keyframes spin {
  to {
    transform: rotate(360deg);
  }
}
</style>
