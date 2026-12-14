<script setup lang="ts">
import {
  ElButton,
  ElDialog,
  ElDropdown,
  ElDropdownItem,
  ElDropdownMenu,
  ElInput,
  ElMessage,
  ElMessageBox,
  ElOption,
  ElPagination,
  ElSelect
} from 'element-plus';
import { computed, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';

import { flowPactApi, isMockApi } from '@/api';
import type {
  DiagramScope,
  DiagramSort,
  DiagramSummary,
  FolderSummary,
  WorkspaceSummary
} from '@/api/contracts';
import {
  notifyWorkspaceChanged,
  WORKSPACE_CHANGED_EVENT
} from '@/app/events';
import { authenticatedUser } from '@/app/auth';
import AppIcon from '@/components/AppIcon.vue';
import AppShell from '@/components/AppShell.vue';
import DiagramSharingDialog from '@/components/DiagramSharingDialog.vue';
import { formatBytes, formatDateTime } from '@/shared/format';

const route = useRoute();
const router = useRouter();
const diagrams = ref<DiagramSummary[]>([]);
const folders = ref<FolderSummary[]>([]);
const summary = ref<WorkspaceSummary>({
  ownedCount: 0,
  sharedCount: 0,
  updatedTodayCount: 0,
  lastUpdatedAt: null
});
const total = ref(0);
const loading = ref(false);
const creating = ref(false);
const createDialogVisible = ref(false);
const createTitle = ref('');
const createFolderId = ref('root');
const actionDialogVisible = ref(false);
const sharingDialogVisible = ref(false);
const sharingDiagram = ref<DiagramSummary | null>(null);
const actionMode = ref<'rename' | 'move'>('rename');
const actionDiagram = ref<DiagramSummary | null>(null);
const actionTitle = ref('');
const actionFolderId = ref('root');
const actionSubmitting = ref(false);
const importInput = ref<HTMLInputElement | null>(null);
let searchTimer: number | undefined;

const filters = reactive<{
  search: string;
  folderId: string;
  createdRange: '' | '7d' | '30d';
  sort: DiagramSort;
  page: number;
  pageSize: number;
}>({
  search: '',
  folderId: '',
  createdRange: '',
  sort: 'updated_desc',
  page: 1,
  pageSize: 20
});

const isSharedView = computed(() => route.name === 'shared-diagrams');
const scope = computed<DiagramScope>(() => (isSharedView.value ? 'shared' : 'all'));
const currentUserId = computed(() => authenticatedUser.value?.userId);
const pageTitle = computed(() => (isSharedView.value ? '与我共享' : '我的图'));
const pageSubtitle = computed(() =>
  isSharedView.value
    ? '查看他人分享给你的图；可编辑权限会在编辑器中开放保存。'
    : '管理你拥有的图，以及被授予查看或编辑权限的共享图。'
);
const selectedFolder = computed(() => {
  const folderId =
    typeof route.query.folder === 'string' ? route.query.folder : null;
  return folders.value.find((folder) => folder.id === folderId) ?? null;
});
const lastUpdatedLabel = computed(() =>
  summary.value.lastUpdatedAt
    ? `最近 ${formatDateTime(summary.value.lastUpdatedAt).slice(5)}`
    : '暂无记录'
);

async function loadWorkspace() {
  loading.value = true;
  try {
    const routeFolderId =
      typeof route.query.folder === 'string' ? route.query.folder : undefined;
    const folderId =
      routeFolderId !== undefined
        ? routeFolderId
        : filters.folderId === ''
          ? undefined
          : filters.folderId;
    const createdFrom =
      filters.createdRange === ''
        ? undefined
        : new Date(
            Date.now() -
              (filters.createdRange === '7d' ? 7 : 30) * 24 * 60 * 60 * 1000
          )
            .toISOString()
            .slice(0, 10);

    const [folderResult, summaryResult, diagramResult] = await Promise.all([
      flowPactApi.listFolders(),
      flowPactApi.getWorkspaceSummary(),
      flowPactApi.listDiagrams({
        scope: scope.value,
        search: filters.search || undefined,
        folderId,
        createdFrom,
        sort: filters.sort,
        page: filters.page,
        pageSize: filters.pageSize
      })
    ]);

    folders.value = folderResult;
    summary.value = summaryResult;
    diagrams.value = diagramResult.items;
    total.value = diagramResult.total;
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '加载图列表失败');
  } finally {
    loading.value = false;
  }
}

function queueSearch() {
  if (searchTimer !== undefined) {
    window.clearTimeout(searchTimer);
  }
  searchTimer = window.setTimeout(() => {
    filters.page = 1;
    void loadWorkspace();
  }, 260);
}

function resetFilters() {
  filters.search = '';
  filters.folderId = '';
  filters.createdRange = '';
  filters.sort = 'updated_desc';
  filters.page = 1;
  if (route.query.folder !== undefined) {
    void router.push({
      name: isSharedView.value ? 'shared-diagrams' : 'my-diagrams',
      query: {}
    });
  } else {
    void loadWorkspace();
  }
}

function openCreateDialog() {
  createTitle.value = '';
  createFolderId.value =
    typeof route.query.folder === 'string' ? route.query.folder : 'root';
  createDialogVisible.value = true;
}

async function createDiagram() {
  if (!createTitle.value.trim()) {
    ElMessage.warning('请输入图名称');
    return;
  }

  creating.value = true;
  try {
    const diagram = await flowPactApi.createDiagram({
      title: createTitle.value,
      folderId: createFolderId.value === 'root' ? null : createFolderId.value
    });
    createDialogVisible.value = false;
    notifyWorkspaceChanged();
    await router.push({ name: 'diagram-editor', params: { id: diagram.id } });
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '新建图失败');
  } finally {
    creating.value = false;
  }
}

function selectImportFile() {
  importInput.value?.click();
}

async function importDiagram(event: Event) {
  const input = event.target as HTMLInputElement;
  const file = input.files?.[0];
  input.value = '';

  if (!file) {
    return;
  }

  if (!file.name.toLocaleLowerCase().endsWith('.drawio')) {
    ElMessage.warning('请选择 .drawio 文件');
    return;
  }

  if (file.size > 5 * 1024 * 1024) {
    ElMessage.warning('图内容不能超过 5 MB');
    return;
  }

  try {
    const diagram = await flowPactApi.importDiagram({
      fileName: file.name,
      content: await file.text(),
      folderId:
        typeof route.query.folder === 'string' ? route.query.folder : null
    });
    notifyWorkspaceChanged();
    ElMessage.success('导入成功');
    await router.push({ name: 'diagram-editor', params: { id: diagram.id } });
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '导入失败');
  }
}

async function openDiagram(diagram: DiagramSummary) {
  await router.push({ name: 'diagram-editor', params: { id: diagram.id } });
}

function openActionDialog(diagram: DiagramSummary, mode: 'rename' | 'move') {
  actionDiagram.value = diagram;
  actionMode.value = mode;
  actionTitle.value = diagram.title;
  actionFolderId.value = diagram.folderId ?? 'root';
  actionDialogVisible.value = true;
}

async function submitAction() {
  if (actionDiagram.value === null) {
    return;
  }

  actionSubmitting.value = true;
  try {
    if (actionMode.value === 'rename') {
      await flowPactApi.updateDiagram(actionDiagram.value.id, {
        title: actionTitle.value
      });
      ElMessage.success('图已重命名');
    } else {
      await flowPactApi.updateDiagram(actionDiagram.value.id, {
        folderId: actionFolderId.value === 'root' ? null : actionFolderId.value
      });
      ElMessage.success('图已移动');
    }
    actionDialogVisible.value = false;
    notifyWorkspaceChanged();
    await loadWorkspace();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '操作失败');
  } finally {
    actionSubmitting.value = false;
  }
}

async function copyDiagram(diagram: DiagramSummary) {
  try {
    const copy = await flowPactApi.copyDiagram(diagram.id);
    ElMessage.success('已创建副本');
    notifyWorkspaceChanged();
    await router.push({ name: 'diagram-editor', params: { id: copy.id } });
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '复制失败');
  }
}

async function deleteDiagram(diagram: DiagramSummary) {
  try {
    await ElMessageBox.confirm(
      `“${diagram.title}”将移入回收站并保留 30 天，期间可以还原。`,
      '删除图',
      {
        confirmButtonText: '移入回收站',
        cancelButtonText: '取消',
        type: 'warning'
      }
    );
    await flowPactApi.deleteDiagram(diagram.id);
    ElMessage.success('图已移入回收站');
    notifyWorkspaceChanged();
    await loadWorkspace();
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(error instanceof Error ? error.message : '删除失败');
    }
  }
}

function handleRowCommand(command: string, diagram: DiagramSummary) {
  if (command === 'share') {
    sharingDiagram.value = diagram;
    sharingDialogVisible.value = true;
  } else if (command === 'rename') {
    openActionDialog(diagram, 'rename');
  } else if (command === 'move') {
    openActionDialog(diagram, 'move');
  } else if (command === 'copy') {
    void copyDiagram(diagram);
  } else if (command === 'delete') {
    void deleteDiagram(diagram);
  }
}

function accessLabel(access: DiagramSummary['access']) {
  return access === 'Owner'
    ? '所有者'
    : access === 'Edit'
      ? '编辑协作者'
      : '查看协作者';
}

function handleWorkspaceChanged() {
  void loadWorkspace();
}

watch(
  () => `${String(route.name)}:${String(route.query.folder ?? '')}`,
  () => {
    filters.search = '';
    filters.folderId = '';
    filters.createdRange = '';
    filters.sort = 'updated_desc';
    filters.page = 1;
    void loadWorkspace();
  }
);

watch(
  () => [filters.folderId, filters.createdRange, filters.sort] as const,
  () => {
    filters.page = 1;
    void loadWorkspace();
  }
);

onMounted(() => {
  void loadWorkspace();
  window.addEventListener(WORKSPACE_CHANGED_EVENT, handleWorkspaceChanged);
});

onBeforeUnmount(() => {
  window.removeEventListener(WORKSPACE_CHANGED_EVENT, handleWorkspaceChanged);
  if (searchTimer !== undefined) {
    window.clearTimeout(searchTimer);
  }
});
</script>

<template>
  <AppShell>
    <div class="topbar">
      <div class="breadcrumb">
        {{ pageTitle }}
        <span>/</span>
        <strong>{{ selectedFolder?.name ?? '全部图' }}</strong>
      </div>
      <div class="topbar__actions">
        <span class="status-pill">
          <span class="status-dot" />
          {{ isMockApi ? 'Mock 数据已同步' : '数据已同步' }}
        </span>
      </div>
    </div>

    <header class="page-heading">
      <div>
        <h1>{{ pageTitle }}</h1>
        <p>{{ pageSubtitle }}</p>
      </div>
      <div v-if="!isSharedView" class="heading-actions">
        <input
          ref="importInput"
          class="hidden-file-input"
          type="file"
          accept=".drawio,application/vnd.jgraph.mxfile,application/xml,text/xml"
          @change="importDiagram"
        />
        <el-button @click="selectImportFile">
          <AppIcon name="upload" :size="15" />
          导入 .drawio
        </el-button>
        <el-button type="primary" @click="openCreateDialog">
          <AppIcon name="plus" :size="15" />
          新建流程图
        </el-button>
      </div>
    </header>

    <section class="stats">
      <article class="stat-card">
        <span class="stat-icon">
          <AppIcon name="diagram" :size="20" />
        </span>
        <span>
          <strong>{{ summary.ownedCount }}</strong>
          <small>我拥有的图</small>
        </span>
        <em>最多保留 20 个历史版本</em>
      </article>
      <article class="stat-card">
        <span class="stat-icon stat-icon--green">
          <AppIcon name="users" :size="20" />
        </span>
        <span>
          <strong>{{ summary.sharedCount }}</strong>
          <small>与我共享</small>
        </span>
        <em>按授予权限访问</em>
      </article>
      <article class="stat-card">
        <span class="stat-icon stat-icon--amber">
          <AppIcon name="clock" :size="20" />
        </span>
        <span>
          <strong>{{ summary.updatedTodayCount }}</strong>
          <small>今天更新</small>
        </span>
        <em>{{ lastUpdatedLabel }}</em>
      </article>
    </section>

    <section class="panel">
      <div class="filters">
        <el-input
          v-model="filters.search"
          class="search-input"
          clearable
          placeholder="搜索图标题"
          @input="queueSearch"
        >
          <template #prefix>
            <AppIcon name="search" :size="15" />
          </template>
        </el-input>

        <el-select v-model="filters.folderId" class="filter-select" placeholder="文件夹">
          <el-option label="全部文件夹" value="" />
          <el-option label="根目录" value="root" />
          <el-option
            v-for="folder in folders"
            :key="folder.id"
            :label="folder.name"
            :value="folder.id"
          />
        </el-select>

        <el-select
          v-model="filters.createdRange"
          class="filter-select filter-select--date"
          placeholder="创建时间：不限"
        >
          <el-option label="创建时间：不限" value="" />
          <el-option label="最近 7 天" value="7d" />
          <el-option label="最近 30 天" value="30d" />
        </el-select>

        <el-select v-model="filters.sort" class="filter-select filter-select--sort">
          <el-option label="排序：最近更新" value="updated_desc" />
          <el-option label="创建时间从新到旧" value="created_desc" />
          <el-option label="图名称 A–Z" value="title_asc" />
        </el-select>

        <button type="button" class="reset-filters" @click="resetFilters">
          重置
        </button>
      </div>

      <div v-if="loading" class="loading-state">
        <span v-for="index in 5" :key="index" class="loading-row">
          <i />
          <i />
          <i />
          <i />
        </span>
      </div>

      <div v-else-if="diagrams.length === 0" class="empty-state">
        <span class="empty-state__icon">
          <AppIcon name="diagram" :size="30" />
        </span>
        <h2>{{ filters.search ? '没有找到匹配的图' : '这里还没有图' }}</h2>
        <p>
          {{
            filters.search
              ? '尝试更换关键词或清除筛选条件。'
              : isSharedView
                ? '当其他用户把你添加为协作者后，共享图会出现在这里。'
                : '新建一张流程图，或导入已有的 .drawio 文件。'
          }}
        </p>
        <div v-if="!isSharedView" class="empty-state__actions">
          <el-button v-if="filters.search" @click="resetFilters">清除筛选</el-button>
          <el-button v-else type="primary" @click="openCreateDialog">
            <AppIcon name="plus" :size="14" />
            新建第一张图
          </el-button>
        </div>
      </div>

      <template v-else>
        <div class="table-wrap">
          <table>
            <colgroup>
              <col style="width: 34%" />
              <col style="width: 15%" />
              <col style="width: 14%" />
              <col style="width: 9%" />
              <col style="width: 17%" />
              <col style="width: 11%" />
            </colgroup>
            <thead>
              <tr>
                <th>名称</th>
                <th>所属文件夹</th>
                <th>我的权限</th>
                <th>大小</th>
                <th>最近更新</th>
                <th>操作</th>
              </tr>
            </thead>
            <tbody>
              <tr v-for="diagram in diagrams" :key="diagram.id" @dblclick="openDiagram(diagram)">
                <td>
                  <button type="button" class="name-cell" @click="openDiagram(diagram)">
                    <span class="thumb">
                      <AppIcon name="diagram" :size="20" />
                    </span>
                    <span>
                      <strong>{{ diagram.title }}</strong>
                      <small v-if="diagram.ownerId !== currentUserId">
                        所有者：{{ diagram.ownerName }}
                      </small>
                    </span>
                  </button>
                </td>
                <td>
                  <span class="folder-cell">
                    <AppIcon name="folder" :size="14" />
                    {{ diagram.folderName ?? '根目录' }}
                  </span>
                </td>
                <td>
                  <span
                    class="access-badge"
                    :class="{
                      'access-badge--owner': diagram.access === 'Owner',
                      'access-badge--view': diagram.access === 'View'
                    }"
                  >
                    <i />
                    {{ accessLabel(diagram.access) }}
                  </span>
                </td>
                <td>{{ formatBytes(diagram.sizeBytes) }}</td>
                <td>{{ formatDateTime(diagram.updatedAt) }}</td>
                <td>
                  <div class="row-actions">
                    <button type="button" class="open-action" @click="openDiagram(diagram)">
                      打开
                    </button>
                    <el-dropdown
                      trigger="click"
                      @command="(command: string) => handleRowCommand(command, diagram)"
                    >
                      <button type="button" class="more-action" title="更多操作">
                        <AppIcon name="more" :size="16" />
                      </button>
                      <template #dropdown>
                        <el-dropdown-menu>
                          <el-dropdown-item command="copy">复制为副本</el-dropdown-item>
                          <el-dropdown-item
                            v-if="diagram.access === 'Owner'"
                            command="share"
                          >
                            分享与协作
                          </el-dropdown-item>
                          <el-dropdown-item
                            v-if="diagram.access === 'Owner'"
                            command="rename"
                          >
                            重命名
                          </el-dropdown-item>
                          <el-dropdown-item
                            v-if="diagram.access === 'Owner'"
                            command="move"
                          >
                            移动到文件夹
                          </el-dropdown-item>
                          <el-dropdown-item
                            v-if="diagram.access === 'Owner'"
                            command="delete"
                            divided
                          >
                            移入回收站
                          </el-dropdown-item>
                        </el-dropdown-menu>
                      </template>
                    </el-dropdown>
                  </div>
                </td>
              </tr>
            </tbody>
          </table>
        </div>

        <footer class="pagination">
          <span>共 {{ total }} 张图 · 每页 {{ filters.pageSize }} 条</span>
          <el-pagination
            v-model:current-page="filters.page"
            :page-size="filters.pageSize"
            :total="total"
            layout="prev, pager, next"
            background
            @current-change="loadWorkspace"
          />
        </footer>
      </template>
    </section>

    <el-dialog v-model="createDialogVisible" title="新建流程图" width="460px" append-to-body>
      <div class="dialog-field">
        <label for="new-diagram-title">图名称</label>
        <el-input
          id="new-diagram-title"
          v-model="createTitle"
          maxlength="200"
          show-word-limit
          autofocus
          placeholder="例如：订单支付流程"
          @keyup.enter="createDiagram"
        />
      </div>
      <div class="dialog-field">
        <label for="new-diagram-folder">归属文件夹</label>
        <el-select
          id="new-diagram-folder"
          v-model="createFolderId"
          style="width: 100%"
          placeholder="选择文件夹"
        >
          <el-option label="根目录" value="root" />
          <el-option
            v-for="folder in folders"
            :key="folder.id"
            :label="folder.name"
            :value="folder.id"
          />
        </el-select>
      </div>
      <template #footer>
        <el-button @click="createDialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="creating" @click="createDiagram">
          创建并打开
        </el-button>
      </template>
    </el-dialog>

    <el-dialog
      v-model="actionDialogVisible"
      :title="actionMode === 'rename' ? '重命名图' : '移动到文件夹'"
      width="460px"
      append-to-body
    >
      <div v-if="actionMode === 'rename'" class="dialog-field">
        <label for="rename-diagram-title">图名称</label>
        <el-input
          id="rename-diagram-title"
          v-model="actionTitle"
          maxlength="200"
          show-word-limit
          @keyup.enter="submitAction"
        />
      </div>
      <div v-else class="dialog-field">
        <label for="move-diagram-folder">目标文件夹</label>
        <el-select
          id="move-diagram-folder"
          v-model="actionFolderId"
          style="width: 100%"
        >
          <el-option label="根目录" value="root" />
          <el-option
            v-for="folder in folders"
            :key="folder.id"
            :label="folder.name"
            :value="folder.id"
          />
        </el-select>
      </div>
      <template #footer>
        <el-button @click="actionDialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="actionSubmitting" @click="submitAction">
          保存
        </el-button>
      </template>
    </el-dialog>

    <DiagramSharingDialog
      v-model="sharingDialogVisible"
      :diagram-id="sharingDiagram?.id ?? null"
      :title="sharingDiagram?.title ?? ''"
      @changed="loadWorkspace"
    />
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

.topbar__actions {
  display: flex;
  align-items: center;
  gap: 10px;
}

.status-pill {
  display: flex;
  align-items: center;
  gap: 7px;
  padding: 7px 11px;
  border: 1px solid var(--color-border);
  border-radius: 99px;
  color: var(--color-text-secondary);
  background: rgb(255 255 255 / 72%);
  font-size: 11px;
}

.status-dot {
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: #22c55e;
  box-shadow: 0 0 0 4px rgb(34 197 94 / 12%);
}

.page-heading {
  display: flex;
  align-items: flex-end;
  justify-content: space-between;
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

.heading-actions {
  display: flex;
  gap: 9px;
}

.heading-actions :deep(.el-button) {
  display: inline-flex;
  height: 36px;
  align-items: center;
  gap: 7px;
  border-radius: 8px;
  font-size: 12px;
}

.hidden-file-input {
  display: none;
}

.stats {
  display: grid;
  grid-template-columns: repeat(3, minmax(0, 1fr));
  gap: 12px;
  margin-bottom: 15px;
}

.stat-card {
  display: flex;
  min-height: 76px;
  align-items: center;
  gap: 13px;
  padding: 13px 15px;
  border: 1px solid var(--color-border);
  border-radius: 11px;
  background: #fff;
  box-shadow: 0 4px 15px rgb(26 48 89 / 4%);
}

.stat-icon {
  display: grid;
  width: 40px;
  height: 40px;
  flex: none;
  place-items: center;
  border-radius: 10px;
  color: #2459c8;
  background: #edf3ff;
}

.stat-icon--green {
  color: #0f766e;
  background: #ecfdf5;
}

.stat-icon--amber {
  color: #a16207;
  background: #fffbeb;
}

.stat-card strong,
.stat-card small {
  display: block;
}

.stat-card strong {
  font-size: 21px;
  line-height: 1;
}

.stat-card small {
  margin-top: 5px;
  color: var(--color-text-secondary);
  font-size: 11px;
}

.stat-card em {
  margin-left: auto;
  align-self: flex-start;
  color: #7a8799;
  font-size: 10px;
  font-style: normal;
}

.panel {
  display: flex;
  min-height: 470px;
  flex-direction: column;
  overflow: hidden;
  border: 1px solid var(--color-border);
  border-radius: 12px;
  background: #fff;
  box-shadow: 0 8px 24px rgb(25 47 89 / 5%);
}

.filters {
  display: flex;
  align-items: center;
  gap: 9px;
  padding: 12px 14px;
  border-bottom: 1px solid #edf1f6;
}

.search-input {
  width: 284px;
}

.filter-select {
  width: 150px;
}

.filter-select--date {
  width: 160px;
}

.filter-select--sort {
  width: 176px;
}

.filters :deep(.el-input__wrapper),
.filters :deep(.el-select__wrapper) {
  min-height: 34px;
  border-radius: 7px;
  box-shadow: 0 0 0 1px #dfe6f0 inset;
}

.reset-filters {
  margin-left: auto;
  padding: 7px 9px;
  border: 0;
  color: #64748b;
  background: transparent;
  cursor: pointer;
  font-size: 11px;
}

.table-wrap {
  min-height: 0;
  flex: 1;
}

table {
  width: 100%;
  border-collapse: collapse;
  table-layout: fixed;
  font-size: 11px;
}

th {
  height: 38px;
  padding: 0 14px;
  color: #8995a8;
  background: #fafbfd;
  font-size: 10px;
  font-weight: 650;
  text-align: left;
}

td {
  height: 56px;
  padding: 0 14px;
  border-top: 1px solid #eef2f7;
  color: #465267;
}

tbody tr {
  transition: background 120ms ease;
}

tbody tr:hover {
  background: #f8fbff;
}

.name-cell {
  display: flex;
  width: 100%;
  align-items: center;
  gap: 11px;
  padding: 0;
  border: 0;
  color: var(--color-text);
  background: transparent;
  cursor: pointer;
  text-align: left;
}

.name-cell strong,
.name-cell small {
  display: block;
}

.name-cell strong {
  overflow: hidden;
  font-size: 12px;
  font-weight: 650;
  text-overflow: ellipsis;
  white-space: nowrap;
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
  flex: none;
  place-items: center;
  border: 1px solid #dce6f4;
  border-radius: 7px;
  color: #3972e7;
  background:
    linear-gradient(#e9eff8 1px, transparent 1px),
    linear-gradient(90deg, #e9eff8 1px, transparent 1px),
    #f8fbff;
  background-size: 8px 8px;
}

.folder-cell {
  display: flex;
  align-items: center;
  gap: 6px;
  color: #647087;
}

.access-badge {
  display: inline-flex;
  align-items: center;
  gap: 5px;
  padding: 4px 8px;
  border-radius: 99px;
  color: #3158a8;
  background: #eef4ff;
  font-size: 10px;
  font-weight: 650;
}

.access-badge i {
  width: 5px;
  height: 5px;
  border-radius: 50%;
  background: currentColor;
}

.access-badge--owner {
  color: #2459c8;
}

.access-badge--view {
  color: #6b7280;
  background: #f1f4f8;
}

.row-actions {
  display: flex;
  align-items: center;
  gap: 9px;
}

.open-action,
.more-action {
  padding: 0;
  border: 0;
  color: #546176;
  background: transparent;
  cursor: pointer;
  font-size: 11px;
}

.open-action:hover {
  color: #2459c8;
}

.more-action {
  display: grid;
  width: 25px;
  height: 25px;
  place-items: center;
  border-radius: 6px;
  background: #f5f7fa;
}

.pagination {
  display: flex;
  min-height: 47px;
  align-items: center;
  justify-content: space-between;
  padding: 0 14px;
  border-top: 1px solid #eef2f7;
  color: #8793a5;
  font-size: 10px;
}

.pagination :deep(.el-pagination) {
  --el-pagination-button-width: 27px;
  --el-pagination-button-height: 27px;
  font-size: 10px;
}

.empty-state {
  display: grid;
  min-height: 390px;
  place-items: center;
  align-content: center;
  padding: 40px;
  text-align: center;
}

.empty-state__icon {
  display: grid;
  width: 64px;
  height: 64px;
  place-items: center;
  border-radius: 18px;
  color: #5b82d4;
  background: #edf3ff;
}

.empty-state h2 {
  margin: 18px 0 7px;
  font-size: 17px;
}

.empty-state p {
  max-width: 420px;
  margin: 0;
  color: var(--color-text-secondary);
  font-size: 12px;
  line-height: 1.7;
}

.empty-state__actions {
  margin-top: 18px;
}

.loading-state {
  display: grid;
  flex: 1;
  padding: 10px 14px;
}

.loading-row {
  display: grid;
  grid-template-columns: 2fr 1fr 1fr 0.8fr;
  align-items: center;
  gap: 30px;
  border-bottom: 1px solid #eef2f7;
}

.loading-row i {
  height: 10px;
  border-radius: 99px;
  background: linear-gradient(90deg, #edf1f7, #f7f9fc, #edf1f7);
  background-size: 200% 100%;
  animation: loading 1.2s infinite linear;
}

@keyframes loading {
  to {
    background-position: -200% 0;
  }
}

.dialog-field + .dialog-field {
  margin-top: 18px;
}

.dialog-field label {
  display: block;
  margin-bottom: 8px;
  color: #3f4b5f;
  font-size: 12px;
  font-weight: 650;
}
</style>
