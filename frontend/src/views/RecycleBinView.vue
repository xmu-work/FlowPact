<script setup lang="ts">
import { ElButton, ElInput, ElMessage, ElMessageBox } from 'element-plus';
import { onBeforeUnmount, onMounted, ref } from 'vue';

import { flowPactApi } from '@/api';
import type { DiagramSummary } from '@/api/contracts';
import {
  notifyWorkspaceChanged,
  WORKSPACE_CHANGED_EVENT
} from '@/app/events';
import AppIcon from '@/components/AppIcon.vue';
import AppShell from '@/components/AppShell.vue';
import { daysUntil, formatBytes, formatDateTime } from '@/shared/format';

const diagrams = ref<DiagramSummary[]>([]);
const loading = ref(true);

async function loadRecycleBin() {
  loading.value = true;
  try {
    diagrams.value = await flowPactApi.listRecycleBin();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '加载回收站失败');
  } finally {
    loading.value = false;
  }
}

async function restoreDiagram(diagram: DiagramSummary) {
  try {
    await flowPactApi.restoreDiagram(diagram.id);
    ElMessage.success('图已还原到“我的图”');
    notifyWorkspaceChanged();
    await loadRecycleBin();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '还原失败');
  }
}

async function purgeDiagram(diagram: DiagramSummary) {
  try {
    await ElMessageBox.confirm(
      `“${diagram.title}”将被永久删除，图内容、历史版本、分享链接和协作者关系均不可恢复。`,
      '彻底删除图',
      {
        confirmButtonText: '继续确认',
        cancelButtonText: '取消',
        type: 'error'
      }
    );
    const confirmation = await ElMessageBox.prompt(
      `请输入完整图标题“${diagram.title}”以完成二次确认。`,
      '二次确认',
      {
        confirmButtonText: '彻底删除',
        cancelButtonText: '取消',
        inputPlaceholder: diagram.title,
        inputValidator: (value) =>
          value === diagram.title || '输入的图标题不一致'
      }
    );
    await flowPactApi.purgeDiagram(diagram.id, {
      confirmation: confirmation.value
    });
    ElMessage.success('图已彻底删除');
    notifyWorkspaceChanged();
    await loadRecycleBin();
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(error instanceof Error ? error.message : '彻底删除失败');
    }
  }
}

function handleWorkspaceChanged() {
  void loadRecycleBin();
}

onMounted(() => {
  void loadRecycleBin();
  window.addEventListener(WORKSPACE_CHANGED_EVENT, handleWorkspaceChanged);
});

onBeforeUnmount(() => {
  window.removeEventListener(WORKSPACE_CHANGED_EVENT, handleWorkspaceChanged);
});
</script>

<template>
  <AppShell>
    <div class="topbar">
      <div class="breadcrumb">我的图 <span>/</span> <strong>回收站</strong></div>
      <span class="retention-pill">删除后保留 30 天</span>
    </div>

    <header class="page-heading">
      <div>
        <h1>回收站</h1>
        <p>删除的图会在这里保留 30 天，期间可以还原；彻底删除后不可恢复。</p>
      </div>
    </header>

    <section class="panel">
      <div class="panel-heading">
        <span>已删除的图</span>
        <strong>{{ diagrams.length }}</strong>
      </div>

      <div v-if="loading" class="loading-state">
        <span class="loading-state__spinner" />
        正在读取回收站…
      </div>

      <div v-else-if="diagrams.length === 0" class="empty-state">
        <span class="empty-state__icon">
          <AppIcon name="trash" :size="30" />
        </span>
        <h2>回收站是空的</h2>
        <p>从“我的图”删除的图会出现在这里，并保留 30 天。</p>
        <RouterLink class="back-link" :to="{ name: 'my-diagrams' }">返回我的图</RouterLink>
      </div>

      <table v-else>
        <colgroup>
          <col style="width: 35%" />
          <col style="width: 13%" />
          <col style="width: 18%" />
          <col style="width: 17%" />
          <col style="width: 17%" />
        </colgroup>
        <thead>
          <tr>
            <th>名称</th>
            <th>大小</th>
            <th>删除时间</th>
            <th>剩余保留时间</th>
            <th>操作</th>
          </tr>
        </thead>
        <tbody>
          <tr v-for="diagram in diagrams" :key="diagram.id">
            <td>
              <div class="name-cell">
                <span class="thumb"><AppIcon name="diagram" :size="19" /></span>
                <span>
                  <strong>{{ diagram.title }}</strong>
                  <small>{{ diagram.folderName ?? '根目录' }}</small>
                </span>
              </div>
            </td>
            <td>{{ formatBytes(diagram.sizeBytes) }}</td>
            <td>{{ formatDateTime(diagram.deletedAt) }}</td>
            <td>
              <span class="retention">
                剩 {{ daysUntil(diagram.purgeAt) ?? 0 }} 天
              </span>
            </td>
            <td>
              <div class="row-actions">
                <button type="button" class="restore-action" @click="restoreDiagram(diagram)">
                  <AppIcon name="restore" :size="13" />
                  还原
                </button>
                <button type="button" class="purge-action" @click="purgeDiagram(diagram)">
                  彻底删除
                </button>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
    </section>
  </AppShell>
</template>

<style scoped>
.topbar {
  display: flex;
  align-items: center;
  justify-content: space-between;
  margin-bottom: 19px;
}

.breadcrumb {
  color: var(--color-text-secondary);
  font-size: 12px;
}

.breadcrumb span {
  margin: 0 6px;
  color: #a7b1c1;
}

.breadcrumb strong {
  color: var(--color-text);
}

.retention-pill {
  padding: 7px 11px;
  border: 1px solid var(--color-border);
  border-radius: 99px;
  color: #8b640c;
  background: #fffbeb;
  font-size: 10px;
  font-weight: 650;
}

.page-heading {
  margin-bottom: 18px;
}

.page-heading h1 {
  margin: 0;
  font-size: 28px;
  letter-spacing: -0.03em;
}

.page-heading p {
  margin: 7px 0 0;
  color: var(--color-text-secondary);
  font-size: 12px;
}

.panel {
  min-height: 560px;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: #fff;
  box-shadow: 0 8px 24px rgb(25 47 89 / 5%);
}

.panel-heading {
  display: flex;
  height: 48px;
  align-items: center;
  gap: 8px;
  padding: 0 16px;
  border-bottom: 1px solid #eef2f7;
  color: #5b687b;
  font-size: 12px;
  font-weight: 650;
}

.panel-heading strong {
  padding: 2px 7px;
  border-radius: 99px;
  color: #5b687b;
  background: #f1f4f8;
  font-size: 10px;
}

table {
  width: 100%;
  border-collapse: collapse;
  table-layout: fixed;
  font-size: 11px;
}

th {
  height: 38px;
  padding: 0 16px;
  color: #8995a8;
  background: #fafbfd;
  font-size: 10px;
  text-align: left;
}

td {
  height: 60px;
  padding: 0 16px;
  border-top: 1px solid #eef2f7;
  color: #465267;
}

.name-cell {
  display: flex;
  align-items: center;
  gap: 11px;
}

.name-cell strong,
.name-cell small {
  display: block;
}

.name-cell strong {
  color: var(--color-text);
  font-size: 12px;
}

.name-cell small {
  margin-top: 3px;
  color: #8c98aa;
  font-size: 9px;
}

.thumb {
  display: grid;
  width: 38px;
  height: 34px;
  place-items: center;
  border: 1px solid #dce6f4;
  border-radius: 7px;
  color: #3972e7;
  background: #f8fbff;
}

.retention {
  padding: 4px 8px;
  border-radius: 99px;
  color: #9a6700;
  background: #fffbeb;
  font-size: 10px;
  font-weight: 650;
}

.row-actions {
  display: flex;
  align-items: center;
  gap: 12px;
}

.restore-action,
.purge-action {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 0;
  border: 0;
  background: transparent;
  cursor: pointer;
  font-size: 11px;
}

.restore-action {
  color: #2459c8;
}

.purge-action {
  color: #b42318;
}

.empty-state,
.loading-state {
  display: grid;
  min-height: 480px;
  place-items: center;
  align-content: center;
  text-align: center;
}

.loading-state {
  gap: 14px;
  color: #778397;
  font-size: 12px;
}

.loading-state__spinner {
  width: 28px;
  height: 28px;
  border: 3px solid #dfe7f2;
  border-top-color: #2563eb;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

.empty-state__icon {
  display: grid;
  width: 64px;
  height: 64px;
  place-items: center;
  border-radius: 18px;
  color: #6f7f97;
  background: #f0f3f8;
}

.empty-state h2 {
  margin: 18px 0 7px;
  font-size: 17px;
}

.empty-state p {
  margin: 0;
  color: var(--color-text-secondary);
  font-size: 12px;
}

.back-link {
  margin-top: 18px;
  color: #2459c8;
  font-size: 12px;
  font-weight: 650;
  text-decoration: none;
}

@keyframes spin {
  to {
    transform: rotate(360deg);
  }
}
</style>
