<script setup lang="ts">
import {
  ElButton,
  ElDialog,
  ElInput,
  ElMessage,
  ElMessageBox,
  ElOption,
  ElSelect
} from 'element-plus';
import { computed, ref, watch } from 'vue';

import { flowPactApi } from '@/api';
import type {
  CollaboratorPermission,
  CollaboratorSummary,
  DiagramSharing,
  ShareLinkSummary
} from '@/api/contracts';
import { formatDateTime } from '@/shared/format';

const props = defineProps<{
  modelValue: boolean;
  diagramId: string | null;
  title: string;
}>();

const emit = defineEmits<{
  'update:modelValue': [value: boolean];
  changed: [];
}>();

const visible = computed({
  get: () => props.modelValue,
  set: (value: boolean) => emit('update:modelValue', value)
});
const loading = ref(false);
const sharing = ref<DiagramSharing>({ links: [], collaborators: [] });
const expiryDays = ref(0);
const creatingLink = ref(false);
const latestLinkUrl = ref('');
const collaboratorUsername = ref('');
const collaboratorPermission = ref<CollaboratorPermission>('View');
const addingCollaborator = ref(false);
const newOwnerUsername = ref('');
const transferring = ref(false);

watch(
  () => [props.modelValue, props.diagramId] as const,
  ([opened, diagramId]) => {
    if (opened && diagramId !== null) {
      void loadSharing();
    }
  }
);

async function loadSharing() {
  if (props.diagramId === null) {
    return;
  }

  loading.value = true;
  try {
    sharing.value = await flowPactApi.getDiagramSharing(props.diagramId);
  } catch (error) {
    ElMessage.error(
      error instanceof Error ? error.message : '加载分享状态失败'
    );
  } finally {
    loading.value = false;
  }
}

async function createShareLink() {
  if (props.diagramId === null) {
    return;
  }

  creatingLink.value = true;
  try {
    const expiresAt =
      expiryDays.value === 0
        ? null
        : new Date(
            Date.now() + expiryDays.value * 24 * 60 * 60 * 1000
          ).toISOString();
    const created = await flowPactApi.createShareLink(props.diagramId, {
      expiresAt
    });
    latestLinkUrl.value = `${window.location.origin}/share/${encodeURIComponent(created.token)}`;
    ElMessage.success('只读分享链接已生成，请及时复制');
    await loadSharing();
    emit('changed');
  } catch (error) {
    ElMessage.error(
      error instanceof Error ? error.message : '生成分享链接失败'
    );
  } finally {
    creatingLink.value = false;
  }
}

async function copyLatestLink() {
  if (!latestLinkUrl.value) {
    return;
  }

  try {
    await navigator.clipboard.writeText(latestLinkUrl.value);
    ElMessage.success('分享链接已复制');
  } catch {
    ElMessage.error('复制失败，请手动选择链接');
  }
}

async function revokeLink(link: ShareLinkSummary) {
  if (props.diagramId === null) {
    return;
  }

  try {
    await ElMessageBox.confirm(
      '撤销后，此链接立即失效，访客刷新也无法继续查看。',
      '撤销分享链接',
      {
        confirmButtonText: '确认撤销',
        cancelButtonText: '取消',
        type: 'warning'
      }
    );
    await flowPactApi.revokeShareLink(props.diagramId, link.id);
    ElMessage.success('分享链接已撤销');
    await loadSharing();
    emit('changed');
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(
        error instanceof Error ? error.message : '撤销分享链接失败'
      );
    }
  }
}

async function addCollaborator() {
  if (props.diagramId === null || !collaboratorUsername.value.trim()) {
    ElMessage.warning('请输入协作者用户名');
    return;
  }

  addingCollaborator.value = true;
  try {
    await flowPactApi.addDiagramCollaborator(props.diagramId, {
      username: collaboratorUsername.value.trim(),
      permission: collaboratorPermission.value
    });
    collaboratorUsername.value = '';
    ElMessage.success('协作者已添加');
    await loadSharing();
    emit('changed');
  } catch (error) {
    ElMessage.error(
      error instanceof Error ? error.message : '添加协作者失败'
    );
  } finally {
    addingCollaborator.value = false;
  }
}

async function updateCollaborator(
  collaborator: CollaboratorSummary,
  value: string | number | boolean | undefined
) {
  if (props.diagramId === null) {
    return;
  }

  const permission = value as CollaboratorPermission;
  try {
    await flowPactApi.updateDiagramCollaborator(
      props.diagramId,
      collaborator.userId,
      { permission }
    );
    ElMessage.success('协作者权限已更新');
    await loadSharing();
    emit('changed');
  } catch (error) {
    ElMessage.error(
      error instanceof Error ? error.message : '更新协作者权限失败'
    );
    await loadSharing();
  }
}

async function removeCollaborator(collaborator: CollaboratorSummary) {
  if (props.diagramId === null) {
    return;
  }

  try {
    await ElMessageBox.confirm(
      `移除“${collaborator.displayName}”后，对方将立即无法查看此图。`,
      '移除协作者',
      {
        confirmButtonText: '确认移除',
        cancelButtonText: '取消',
        type: 'warning'
      }
    );
    await flowPactApi.removeDiagramCollaborator(
      props.diagramId,
      collaborator.userId
    );
    ElMessage.success('协作者已移除');
    await loadSharing();
    emit('changed');
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(
        error instanceof Error ? error.message : '移除协作者失败'
      );
    }
  }
}

async function transferOwnership() {
  if (props.diagramId === null || !newOwnerUsername.value.trim()) {
    ElMessage.warning('请输入新所有者用户名');
    return;
  }

  const username = newOwnerUsername.value.trim();
  try {
    await ElMessageBox.confirm(
      `转交给“${username}”后，你将变为编辑协作者，不能再删除、分享、改名、移动或转交此图；图会移到根目录。`,
      '转交所有权',
      {
        confirmButtonText: '确认转交',
        cancelButtonText: '取消',
        type: 'error'
      }
    );
    transferring.value = true;
    await flowPactApi.transferDiagramOwnership(props.diagramId, {
      newOwnerUsername: username
    });
    newOwnerUsername.value = '';
    ElMessage.success('图所有权已转交');
    emit('changed');
    visible.value = false;
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(
        error instanceof Error ? error.message : '转交所有权失败'
      );
    }
  } finally {
    transferring.value = false;
  }
}

function linkStatusLabel(status: ShareLinkSummary['status']) {
  return status === 'Active'
    ? '有效'
    : status === 'Expired'
      ? '已过期'
      : '已撤销';
}
</script>

<template>
  <el-dialog
    v-model="visible"
    :title="`分享与协作 · ${title}`"
    width="720px"
    append-to-body
  >
    <div v-if="loading" class="sharing-state">正在读取分享状态…</div>
    <div v-else class="sharing-content">
      <section class="sharing-section">
        <div class="section-heading">
          <div>
            <h3>只读分享链接</h3>
            <p>访客无需登录；链接撤销或过期后立即失效。</p>
          </div>
          <span>当前有效 {{ sharing.links.filter((link) => link.status === 'Active').length }} 条</span>
        </div>

        <div class="inline-form">
          <el-select v-model="expiryDays" aria-label="分享有效期">
            <el-option label="不设有效期" :value="0" />
            <el-option label="1 天有效" :value="1" />
            <el-option label="7 天有效" :value="7" />
            <el-option label="30 天有效" :value="30" />
          </el-select>
          <el-button
            type="primary"
            :loading="creatingLink"
            @click="createShareLink"
          >
            生成只读链接
          </el-button>
        </div>

        <div v-if="latestLinkUrl" class="created-link">
          <el-input
            :model-value="latestLinkUrl"
            readonly
            aria-label="新生成的分享链接"
          />
          <el-button @click="copyLatestLink">复制链接</el-button>
          <small>原链接仅在本次生成后显示，请立即保存。</small>
        </div>

        <div v-if="sharing.links.length === 0" class="empty-row">
          还没有分享链接。
        </div>
        <ul v-else class="link-list">
          <li v-for="link in sharing.links" :key="link.id">
            <span class="status-dot" :class="`status-dot--${link.status.toLowerCase()}`" />
            <span>
              <strong>{{ linkStatusLabel(link.status) }}</strong>
              <small>
                {{ link.expiresAt ? `到期 ${formatDateTime(link.expiresAt)}` : '长期有效' }}
                · 已访问 {{ link.accessCount }} 次
              </small>
            </span>
            <el-button
              v-if="link.status === 'Active'"
              text
              type="danger"
              @click="revokeLink(link)"
            >
              撤销
            </el-button>
          </li>
        </ul>
      </section>

      <section class="sharing-section">
        <div class="section-heading">
          <div>
            <h3>协作者</h3>
            <p>编辑者可以保存和回滚，但不能删除、分享或转交。</p>
          </div>
          <span>{{ sharing.collaborators.length }} 人</span>
        </div>

        <div class="inline-form">
          <el-input
            v-model="collaboratorUsername"
            placeholder="输入普通用户用户名"
            aria-label="协作者用户名"
            @keyup.enter="addCollaborator"
          />
          <el-select
            v-model="collaboratorPermission"
            aria-label="协作者权限"
          >
            <el-option label="仅查看" value="View" />
            <el-option label="可编辑" value="Edit" />
          </el-select>
          <el-button
            :loading="addingCollaborator"
            @click="addCollaborator"
          >
            添加协作者
          </el-button>
        </div>

        <div v-if="sharing.collaborators.length === 0" class="empty-row">
          还没有协作者。
        </div>
        <ul v-else class="collaborator-list">
          <li v-for="collaborator in sharing.collaborators" :key="collaborator.userId">
            <span class="avatar">{{ collaborator.displayName.slice(0, 1) }}</span>
            <span class="collaborator-name">
              <strong>{{ collaborator.displayName }}</strong>
              <small>@{{ collaborator.username }}</small>
            </span>
            <el-select
              :model-value="collaborator.permission"
              aria-label="调整协作者权限"
              @change="(value) => updateCollaborator(collaborator, value)"
            >
              <el-option label="仅查看" value="View" />
              <el-option label="可编辑" value="Edit" />
            </el-select>
            <el-button text type="danger" @click="removeCollaborator(collaborator)">
              移除
            </el-button>
          </li>
        </ul>
      </section>

      <section class="sharing-section transfer-section">
        <div class="section-heading">
          <div>
            <h3>转交所有权</h3>
            <p>转交后你将成为编辑协作者，图会移到根目录。</p>
          </div>
        </div>
        <div class="inline-form">
          <el-input
            v-model="newOwnerUsername"
            placeholder="新所有者用户名"
            aria-label="新所有者用户名"
          />
          <el-button
            type="danger"
            plain
            :loading="transferring"
            @click="transferOwnership"
          >
            转交所有权
          </el-button>
        </div>
      </section>
    </div>
  </el-dialog>
</template>

<style scoped>
.sharing-content {
  display: grid;
  gap: 16px;
}

.sharing-section {
  padding: 16px;
  border: 1px solid var(--color-border);
  border-radius: 10px;
  background: #fff;
}

.section-heading {
  display: flex;
  align-items: flex-start;
  justify-content: space-between;
  gap: 16px;
  margin-bottom: 12px;
}

.section-heading h3 {
  margin: 0;
  font-size: 14px;
}

.section-heading p {
  margin: 4px 0 0;
  color: var(--color-text-secondary);
  font-size: 11px;
}

.section-heading > span {
  color: #6f7d92;
  font-size: 11px;
}

.inline-form {
  display: grid;
  grid-template-columns: minmax(0, 1fr) 140px auto;
  gap: 8px;
  align-items: center;
}

.sharing-section:first-child .inline-form {
  grid-template-columns: 180px auto;
  justify-content: start;
}

.created-link {
  display: grid;
  grid-template-columns: minmax(0, 1fr) auto;
  gap: 8px;
  margin-top: 12px;
  padding: 10px;
  border-radius: 8px;
  background: #f0f6ff;
}

.created-link small {
  grid-column: 1 / -1;
  color: #6f7d92;
  font-size: 10px;
}

.link-list,
.collaborator-list {
  display: grid;
  gap: 6px;
  margin: 12px 0 0;
  padding: 0;
  list-style: none;
}

.link-list li,
.collaborator-list li {
  display: flex;
  min-height: 48px;
  align-items: center;
  gap: 10px;
  padding: 7px 10px;
  border-radius: 8px;
  background: #f8fafc;
}

.link-list li > span:nth-child(2),
.collaborator-name {
  display: flex;
  min-width: 0;
  flex: 1;
  flex-direction: column;
  gap: 2px;
}

.link-list strong,
.collaborator-name strong {
  font-size: 12px;
}

.link-list small,
.collaborator-name small {
  color: #7c899c;
  font-size: 10px;
}

.status-dot {
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: #98a2b3;
}

.status-dot--active {
  background: #12a150;
}

.status-dot--expired {
  background: #d69e2e;
}

.status-dot--revoked {
  background: #c83f3f;
}

.avatar {
  display: grid;
  width: 30px;
  height: 30px;
  place-items: center;
  border-radius: 50%;
  color: #2757b5;
  background: #e8f0ff;
  font-size: 11px;
  font-weight: 700;
}

.collaborator-list .el-select {
  width: 110px;
}

.empty-row,
.sharing-state {
  padding: 18px;
  color: #7d899b;
  font-size: 11px;
  text-align: center;
}

.transfer-section {
  border-color: #f0d2d2;
  background: #fffafa;
}
</style>
