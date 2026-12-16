<script setup lang="ts">
import {
  ElButton,
  ElDialog,
  ElDropdown,
  ElDropdownItem,
  ElDropdownMenu,
  ElInput,
  ElMessage,
  ElMessageBox
} from 'element-plus';
import { computed, onBeforeUnmount, onMounted, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';

import { flowPactApi, isMockApi } from '@/api';
import type { FolderSummary } from '@/api/contracts';
import { authenticatedUser, logout } from '@/app/auth';
import {
  notifyWorkspaceChanged,
  WORKSPACE_CHANGED_EVENT
} from '@/app/events';

import AppIcon from './AppIcon.vue';

const route = useRoute();
const router = useRouter();
const sidebarWidthStorageKey = 'flowpact.sidebar-width';
const sidebarMinWidth = 220;
const sidebarMaxWidthLimit = 480;
const sidebarWidth = ref(loadSidebarWidth());
const sidebarMaximumWidth = ref(calculateSidebarMaximumWidth());
const folders = ref<FolderSummary[]>([]);
const folderDialogVisible = ref(false);
const folderName = ref('');
const folderDialogMode = ref<'create' | 'rename'>('create');
const editingFolder = ref<FolderSummary | null>(null);
const folderSubmitting = ref(false);
const passwordDialogVisible = ref(false);
const currentPassword = ref('');
const newPassword = ref('');
const confirmPassword = ref('');
const changingPassword = ref(false);

const user = computed(() => authenticatedUser.value);
const selectedFolderId = computed(() =>
  typeof route.query.folder === 'string' ? route.query.folder : null
);
const myDiagramsActive = computed(
  () =>
    route.name === 'my-diagrams' &&
    selectedFolderId.value === null
);
const shellStyle = computed(() => ({
  gridTemplateColumns: `${sidebarWidth.value}px minmax(0, 1fr)`
}));

let sidebarResizeStartX = 0;
let sidebarResizeStartWidth = 0;
let sidebarResizing = false;
let previousBodyCursor = '';
let previousBodyUserSelect = '';

function calculateSidebarMaximumWidth() {
  if (typeof window === 'undefined') {
    return sidebarMaxWidthLimit;
  }

  return Math.max(
    sidebarMinWidth,
    Math.min(
      sidebarMaxWidthLimit,
      Math.floor(window.innerWidth * 0.45)
    )
  );
}

function clampSidebarWidth(width: number) {
  return Math.round(
    Math.min(sidebarMaximumWidth.value, Math.max(sidebarMinWidth, width))
  );
}

function loadSidebarWidth() {
  if (typeof window === 'undefined') {
    return sidebarMinWidth;
  }

  try {
    const storedWidth = Number(
      window.localStorage.getItem(sidebarWidthStorageKey)
    );
    return calculateSidebarMaximumWidth() < storedWidth
      ? calculateSidebarMaximumWidth()
      : Math.max(sidebarMinWidth, storedWidth || sidebarMinWidth);
  } catch {
    return sidebarMinWidth;
  }
}

function saveSidebarWidth() {
  try {
    window.localStorage.setItem(
      sidebarWidthStorageKey,
      String(sidebarWidth.value)
    );
  } catch {
    // A blocked localStorage must not prevent layout resizing.
  }
}

function handleSidebarPointerMove(event: PointerEvent) {
  if (!sidebarResizing) {
    return;
  }

  sidebarWidth.value = clampSidebarWidth(
    sidebarResizeStartWidth + event.clientX - sidebarResizeStartX
  );
}

function stopSidebarResize() {
  if (!sidebarResizing) {
    return;
  }

  sidebarResizing = false;
  window.removeEventListener('pointermove', handleSidebarPointerMove);
  window.removeEventListener('pointerup', stopSidebarResize);
  window.removeEventListener('pointercancel', stopSidebarResize);
  document.body.style.cursor = previousBodyCursor;
  document.body.style.userSelect = previousBodyUserSelect;
  saveSidebarWidth();
}

function startSidebarResize(event: PointerEvent) {
  if (event.button !== 0) {
    return;
  }

  event.preventDefault();
  sidebarResizing = true;
  sidebarResizeStartX = event.clientX;
  sidebarResizeStartWidth = sidebarWidth.value;
  previousBodyCursor = document.body.style.cursor;
  previousBodyUserSelect = document.body.style.userSelect;
  document.body.style.cursor = 'col-resize';
  document.body.style.userSelect = 'none';
  window.addEventListener('pointermove', handleSidebarPointerMove);
  window.addEventListener('pointerup', stopSidebarResize);
  window.addEventListener('pointercancel', stopSidebarResize);
}

function handleSidebarResizeKeydown(event: KeyboardEvent) {
  const step = event.shiftKey ? 40 : 16;
  let nextWidth: number | null = null;

  if (event.key === 'ArrowLeft') {
    nextWidth = sidebarWidth.value - step;
  } else if (event.key === 'ArrowRight') {
    nextWidth = sidebarWidth.value + step;
  } else if (event.key === 'Home') {
    nextWidth = sidebarMinWidth;
  } else if (event.key === 'End') {
    nextWidth = sidebarMaximumWidth.value;
  }

  if (nextWidth === null) {
    return;
  }

  event.preventDefault();
  sidebarWidth.value = clampSidebarWidth(nextWidth);
  saveSidebarWidth();
}

function resetSidebarWidth() {
  sidebarWidth.value = sidebarMinWidth;
  saveSidebarWidth();
}

function handleWindowResize() {
  sidebarMaximumWidth.value = calculateSidebarMaximumWidth();
  const nextWidth = clampSidebarWidth(sidebarWidth.value);
  if (nextWidth !== sidebarWidth.value) {
    sidebarWidth.value = nextWidth;
    saveSidebarWidth();
  }
}

async function loadFolders() {
  try {
    folders.value = await flowPactApi.listFolders();
  } catch {
    folders.value = [];
  }
}

function openCreateFolder() {
  folderDialogMode.value = 'create';
  editingFolder.value = null;
  folderName.value = '';
  folderDialogVisible.value = true;
}

function openRenameFolder(folder: FolderSummary) {
  folderDialogMode.value = 'rename';
  editingFolder.value = folder;
  folderName.value = folder.name;
  folderDialogVisible.value = true;
}

async function submitFolder() {
  if (!folderName.value.trim()) {
    ElMessage.warning('请输入文件夹名称');
    return;
  }

  folderSubmitting.value = true;
  try {
    if (folderDialogMode.value === 'create') {
      await flowPactApi.createFolder({ name: folderName.value });
      ElMessage.success('文件夹已创建');
    } else if (editingFolder.value !== null) {
      await flowPactApi.updateFolder(editingFolder.value.id, {
        name: folderName.value
      });
      ElMessage.success('文件夹已重命名');
    }

    folderDialogVisible.value = false;
    await loadFolders();
    notifyWorkspaceChanged();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '保存文件夹失败');
  } finally {
    folderSubmitting.value = false;
  }
}

async function deleteFolder(folder: FolderSummary) {
  try {
    await ElMessageBox.confirm(
      `删除“${folder.name}”后，其中 ${folder.diagramCount} 张图会移至根目录，图内容不会删除。`,
      '删除文件夹',
      {
        confirmButtonText: '删除文件夹',
        cancelButtonText: '取消',
        type: 'warning'
      }
    );
    await flowPactApi.deleteFolder(folder.id);
    ElMessage.success('文件夹已删除，图已移至根目录');
    if (selectedFolderId.value === folder.id) {
      await router.push({ name: 'my-diagrams' });
    }
    await loadFolders();
    notifyWorkspaceChanged();
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(error instanceof Error ? error.message : '删除文件夹失败');
    }
  }
}

async function selectFolder(folderId: string | null) {
  await router.push({
    name: 'my-diagrams',
    query: folderId === null ? {} : { folder: folderId }
  });
}

async function handleLogout() {
  await logout();
  await router.push({ name: 'login' });
}

function openPasswordDialog() {
  currentPassword.value = '';
  newPassword.value = '';
  confirmPassword.value = '';
  passwordDialogVisible.value = true;
}

async function changePassword() {
  if (!currentPassword.value) {
    ElMessage.warning('请输入当前密码');
    return;
  }
  if (newPassword.value.length < 8) {
    ElMessage.warning('新密码至少需要 8 个字符');
    return;
  }
  if (newPassword.value === currentPassword.value) {
    ElMessage.warning('新密码不能与当前密码相同');
    return;
  }
  if (newPassword.value !== confirmPassword.value) {
    ElMessage.warning('两次输入的新密码不一致');
    return;
  }

  changingPassword.value = true;
  try {
    await flowPactApi.changePassword({
      currentPassword: currentPassword.value,
      newPassword: newPassword.value
    });
    passwordDialogVisible.value = false;
    ElMessage.success('密码已修改，其他设备上的会话已失效');
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '修改密码失败');
  } finally {
    changingPassword.value = false;
  }
}

async function resetMockData() {
  try {
    await ElMessageBox.confirm(
      '将恢复初始演示图、文件夹和共享关系，当前 Mock 修改会丢失。',
      '重置演示数据',
      {
        confirmButtonText: '确认重置',
        cancelButtonText: '取消',
        type: 'warning'
      }
    );
    await flowPactApi.resetMockData();
    await loadFolders();
    notifyWorkspaceChanged();
    ElMessage.success('演示数据已重置');
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(error instanceof Error ? error.message : '重置失败');
    }
  }
}

function handleWorkspaceChanged() {
  void loadFolders();
}

onMounted(() => {
  void loadFolders();
  window.addEventListener(WORKSPACE_CHANGED_EVENT, handleWorkspaceChanged);
  window.addEventListener('resize', handleWindowResize);
});

onBeforeUnmount(() => {
  window.removeEventListener(WORKSPACE_CHANGED_EVENT, handleWorkspaceChanged);
  window.removeEventListener('resize', handleWindowResize);
  stopSidebarResize();
});
</script>

<template>
  <div class="shell" :style="shellStyle">
    <aside class="sidebar">
      <RouterLink class="brand" :to="{ name: 'my-diagrams' }">
        <span class="brand__mark">
          <svg width="21" height="21" viewBox="0 0 24 24" fill="none">
            <rect x="3" y="3" width="7" height="6" rx="2" stroke="currentColor" stroke-width="1.8" />
            <rect x="14" y="15" width="7" height="6" rx="2" stroke="currentColor" stroke-width="1.8" />
            <path d="M10 6h4a3 3 0 0 1 3 3v3a3 3 0 0 1-3 3H9a3 3 0 0 1-3-3v-2" stroke="currentColor" stroke-width="1.8" />
          </svg>
        </span>
        <span>
          <strong>FlowPact</strong>
          <small>个人流程图工作台</small>
        </span>
      </RouterLink>

      <nav class="nav" aria-label="主导航">
        <RouterLink
          class="nav-item"
          :class="{ 'nav-item--active': myDiagramsActive }"
          :to="{ name: 'my-diagrams' }"
        >
          <AppIcon name="diagram" />
          <span>我的图</span>
        </RouterLink>
        <RouterLink
          class="nav-item"
          :class="{ 'nav-item--active': route.name === 'shared-diagrams' }"
          :to="{ name: 'shared-diagrams' }"
        >
          <AppIcon name="users" />
          <span>与我共享</span>
        </RouterLink>
        <RouterLink
          class="nav-item"
          :class="{ 'nav-item--active': route.name === 'recycle-bin' }"
          :to="{ name: 'recycle-bin' }"
        >
          <AppIcon name="trash" />
          <span>回收站</span>
        </RouterLink>
        <template v-if="user?.role === 'Admin'">
          <div class="admin-nav-label">系统管理</div>
          <RouterLink
            class="nav-item"
            :class="{ 'nav-item--active': route.name === 'admin' && route.query.tab !== 'roles' && route.query.tab !== 'logs' && route.query.tab !== 'diagrams' }"
            :to="{ name: 'admin', query: { tab: 'users' } }"
          >
            <AppIcon name="users" />
            <span>用户管理</span>
          </RouterLink>
          <RouterLink
            class="nav-item"
            :class="{ 'nav-item--active': route.name === 'admin' && route.query.tab === 'roles' }"
            :to="{ name: 'admin', query: { tab: 'roles' } }"
          >
            <AppIcon name="clock" />
            <span>角色授权</span>
          </RouterLink>
          <RouterLink
            class="nav-item"
            :class="{ 'nav-item--active': route.name === 'admin' && route.query.tab === 'diagrams' }"
            :to="{ name: 'admin', query: { tab: 'diagrams' } }"
          >
            <AppIcon name="diagram" />
            <span>全站图元数据</span>
          </RouterLink>
          <RouterLink
            class="nav-item"
            :class="{ 'nav-item--active': route.name === 'admin' && route.query.tab === 'logs' }"
            :to="{ name: 'admin', query: { tab: 'logs' } }"
          >
            <AppIcon name="code" />
            <span>操作日志</span>
          </RouterLink>
        </template>
      </nav>

      <div class="folder-heading">
        <span>文件夹</span>
        <button type="button" title="新建文件夹" @click="openCreateFolder">
          <AppIcon name="plus" :size="14" />
        </button>
      </div>

      <div class="folder-list">
        <button
          type="button"
          class="folder-row folder-row--all"
          :class="{ 'folder-row--active': myDiagramsActive }"
          @click="selectFolder(null)"
        >
          <span class="folder-dot folder-dot--all" />
          <span>全部图</span>
        </button>
        <div
          v-for="(folder, index) in folders"
          :key="folder.id"
          class="folder-row"
          :class="{ 'folder-row--active': selectedFolderId === folder.id }"
        >
          <button type="button" class="folder-row__main" @click="selectFolder(folder.id)">
            <span class="folder-dot" :class="`folder-dot--${index % 3}`" />
            <span class="folder-row__name" :title="folder.name">{{ folder.name }}</span>
            <span class="folder-row__count">{{ folder.diagramCount }}</span>
          </button>
          <el-dropdown trigger="click" @command="(command: string) => command === 'rename' ? openRenameFolder(folder) : deleteFolder(folder)">
            <button type="button" class="folder-row__more" title="文件夹操作">
              <AppIcon name="more" :size="15" />
            </button>
            <template #dropdown>
              <el-dropdown-menu>
                <el-dropdown-item command="rename">重命名</el-dropdown-item>
                <el-dropdown-item command="delete">删除文件夹</el-dropdown-item>
              </el-dropdown-menu>
            </template>
          </el-dropdown>
        </div>
        <button type="button" class="folder-add" @click="openCreateFolder">
          <AppIcon name="plus" :size="14" />
          新建文件夹
        </button>
      </div>

      <div v-if="isMockApi" class="mock-note">
        <span class="mock-note__dot" />
        <span>Mock 演示模式</span>
        <button type="button" title="重置演示数据" @click="resetMockData">
          <AppIcon name="reset" :size="14" />
        </button>
      </div>

      <el-dropdown trigger="click">
        <button type="button" class="account">
          <span class="avatar">{{ user?.displayName.slice(0, 1) ?? '访' }}</span>
          <span class="account__text">
            <strong>{{ user?.displayName ?? '未登录' }}</strong>
            <small>{{ user?.role === 'Admin' ? '系统管理员' : '普通用户' }}</small>
          </span>
          <AppIcon name="more" :size="15" />
        </button>
        <template #dropdown>
          <el-dropdown-menu>
            <el-dropdown-item @click="openPasswordDialog">
              修改密码
            </el-dropdown-item>
            <el-dropdown-item @click="handleLogout">
              退出登录
            </el-dropdown-item>
          </el-dropdown-menu>
        </template>
      </el-dropdown>

      <div
        class="sidebar-resizer"
        role="separator"
        aria-label="调整左侧栏宽度"
        aria-orientation="vertical"
        :aria-valuemin="sidebarMinWidth"
        :aria-valuemax="sidebarMaximumWidth"
        :aria-valuenow="sidebarWidth"
        tabindex="0"
        title="拖动调整左侧栏宽度，双击恢复默认"
        @pointerdown="startSidebarResize"
        @keydown="handleSidebarResizeKeydown"
        @dblclick="resetSidebarWidth"
      />
    </aside>

    <main class="shell-main">
      <slot />
    </main>

    <el-dialog
      v-model="folderDialogVisible"
      :title="folderDialogMode === 'create' ? '新建文件夹' : '重命名文件夹'"
      width="420px"
      append-to-body
    >
      <el-input
        v-model="folderName"
        maxlength="100"
        show-word-limit
        placeholder="例如：产品流程"
        @keyup.enter="submitFolder"
      />
      <template #footer>
        <el-button @click="folderDialogVisible = false">取消</el-button>
        <el-button type="primary" :loading="folderSubmitting" @click="submitFolder">
          保存
        </el-button>
      </template>
    </el-dialog>

    <el-dialog
      v-model="passwordDialogVisible"
      title="修改密码"
      width="420px"
      append-to-body
    >
      <div class="password-form">
        <label>
          <span>当前密码</span>
          <el-input
            v-model="currentPassword"
            type="password"
            show-password
            autocomplete="current-password"
          />
        </label>
        <label>
          <span>新密码</span>
          <el-input
            v-model="newPassword"
            type="password"
            show-password
            autocomplete="new-password"
            placeholder="至少 8 个字符"
          />
        </label>
        <label>
          <span>确认新密码</span>
          <el-input
            v-model="confirmPassword"
            type="password"
            show-password
            autocomplete="new-password"
          />
        </label>
        <p>修改后旧密码立即失效，其他设备上的会话会被撤销。</p>
      </div>
      <template #footer>
        <el-button @click="passwordDialogVisible = false">取消</el-button>
        <el-button
          type="primary"
          :loading="changingPassword"
          @click="changePassword"
        >
          确认修改
        </el-button>
      </template>
    </el-dialog>
  </div>
</template>

<style scoped>
.shell {
  display: grid;
  grid-template-columns: 220px minmax(0, 1fr);
  width: 100%;
  min-height: 100vh;
  background: var(--color-background);
}

.sidebar {
  position: sticky;
  top: 0;
  display: flex;
  min-width: 0;
  min-height: 0;
  height: 100vh;
  flex-direction: column;
  padding: 22px 16px 16px;
  overflow: hidden;
  color: #d9e3f4;
  background:
    radial-gradient(circle at 12% 4%, rgb(68 107 190 / 30%), transparent 25%),
    #132038;
}

.brand {
  display: flex;
  flex: none;
  align-items: center;
  gap: 11px;
  padding: 0 8px 24px;
  color: inherit;
  text-decoration: none;
}

.brand__mark {
  display: grid;
  width: 34px;
  height: 34px;
  flex: none;
  place-items: center;
  border-radius: 10px;
  color: #fff;
  background: linear-gradient(145deg, #3b82f6, #1d4ed8);
  box-shadow: 0 8px 18px rgb(37 99 235 / 35%);
}

.brand strong {
  display: block;
  color: #fff;
  font-size: 19px;
  letter-spacing: 0.01em;
}

.brand small {
  display: block;
  margin-top: 2px;
  color: #8fa2bf;
  font-size: 10px;
  letter-spacing: 0.08em;
}

.nav {
  display: grid;
  flex: none;
  gap: 6px;
}

.admin-nav-label {
  margin: 12px 12px 3px;
  color: #8fa2bf;
  font-size: 9px;
  font-weight: 700;
  letter-spacing: 0.08em;
}

.nav-item {
  display: flex;
  height: 40px;
  align-items: center;
  gap: 11px;
  padding: 0 12px;
  border-radius: 9px;
  color: #aebdd2;
  font-size: 13px;
  text-decoration: none;
  transition: 150ms ease;
}

.nav-item:hover {
  color: #fff;
  background: rgb(255 255 255 / 7%);
}

.nav-item--active {
  color: #fff;
  background: linear-gradient(90deg, #2e63d8, #2856bd);
  box-shadow: 0 8px 18px rgb(16 74 190 / 24%);
}

.folder-heading {
  display: flex;
  flex: none;
  align-items: center;
  justify-content: space-between;
  margin: 20px 10px 8px;
  color: #7185a4;
  font-size: 10px;
  font-weight: 700;
  letter-spacing: 0.12em;
}

.folder-heading button,
.folder-row__more,
.folder-add,
.mock-note button {
  display: grid;
  padding: 0;
  border: 0;
  color: inherit;
  background: transparent;
  cursor: pointer;
}

.folder-list {
  display: grid;
  min-width: 0;
  min-height: 0;
  flex: 1 1 auto;
  align-content: start;
  grid-template-columns: minmax(0, 1fr);
  gap: 2px;
  overflow-x: hidden;
  overflow-y: auto;
  padding-right: 2px;
  scrollbar-color: rgb(126 151 190 / 45%) transparent;
  scrollbar-width: thin;
}

.folder-list::-webkit-scrollbar {
  width: 6px;
}

.folder-list::-webkit-scrollbar-thumb {
  border-radius: 999px;
  background: rgb(126 151 190 / 45%);
}

.folder-row {
  display: flex;
  width: 100%;
  min-width: 0;
  min-height: 34px;
  align-items: center;
  overflow: hidden;
  border-radius: 8px;
  color: #9fb0ca;
  font-size: 12px;
}

.folder-row--all {
  width: 100%;
  min-width: 0;
  gap: 9px;
  padding: 0 12px;
  border: 0;
  background: transparent;
  cursor: pointer;
}

.folder-row--active {
  color: #fff;
  background: rgb(255 255 255 / 7%);
}

.folder-row__main {
  display: flex;
  width: 0;
  min-width: 0;
  flex: 1;
  align-items: center;
  gap: 9px;
  height: 34px;
  padding: 0 8px 0 12px;
  border: 0;
  color: inherit;
  background: transparent;
  cursor: pointer;
  overflow: hidden;
  text-align: left;
}

.folder-row__name {
  display: block;
  min-width: 0;
  flex: 1;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.folder-row__count {
  flex: none;
  color: #7185a4;
  font-size: 10px;
  text-align: right;
}

.folder-row__more {
  width: 26px;
  height: 28px;
  flex: none;
  place-items: center;
  opacity: 0;
}

.folder-row:hover .folder-row__more,
.folder-row__more:focus-visible {
  opacity: 1;
}

.folder-dot {
  width: 7px;
  height: 7px;
  flex: none;
  border-radius: 2px;
  background: #58749f;
}

.folder-dot--0 {
  background: #58749f;
}

.folder-dot--1 {
  background: #ca8a04;
}

.folder-dot--2 {
  background: #10b981;
}

.folder-dot--all {
  background: #4f78c8;
}

.folder-add {
  display: flex;
  min-height: 34px;
  align-items: center;
  gap: 9px;
  padding: 0 12px;
  color: #8396b4;
  font-size: 12px;
}

.mock-note {
  display: flex;
  flex: none;
  align-items: center;
  gap: 8px;
  margin: 0 4px 12px;
  padding: 8px 10px;
  border: 1px solid rgb(255 255 255 / 8%);
  border-radius: 8px;
  color: #91a6c5;
  background: rgb(255 255 255 / 4%);
  font-size: 10px;
}

.mock-note__dot {
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: #34d399;
  box-shadow: 0 0 0 4px rgb(52 211 153 / 10%);
}

.mock-note button {
  margin-left: auto;
}

.account {
  display: flex;
  width: 100%;
  min-width: 0;
  flex: none;
  align-items: center;
  gap: 10px;
  padding: 13px 10px 4px;
  border: 0;
  border-top: 1px solid rgb(255 255 255 / 9%);
  color: inherit;
  background: transparent;
  cursor: pointer;
  text-align: left;
}

.avatar {
  display: grid;
  width: 34px;
  height: 34px;
  flex: none;
  place-items: center;
  border-radius: 50%;
  color: #173269;
  background: #d9e7ff;
  font-size: 12px;
  font-weight: 800;
}

.account__text {
  min-width: 0;
  flex: 1;
}

.account__text strong {
  display: block;
  overflow: hidden;
  color: #edf3ff;
  font-size: 12px;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.account__text small {
  display: block;
  overflow: hidden;
  margin-top: 2px;
  color: #7f93b1;
  font-size: 10px;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.sidebar-resizer {
  position: absolute;
  z-index: 5;
  top: 0;
  right: 0;
  width: 8px;
  height: 100%;
  cursor: col-resize;
  outline: none;
  touch-action: none;
}

.sidebar-resizer::after {
  position: absolute;
  top: 0;
  bottom: 0;
  left: 3px;
  width: 2px;
  background: transparent;
  content: '';
  transition: background-color 150ms ease;
}

.sidebar-resizer:hover::after,
.sidebar-resizer:focus-visible::after {
  background: #4f78c8;
}

.shell-main {
  min-width: 0;
  padding: 24px 28px 26px;
}

.password-form {
  display: grid;
  gap: 13px;
}

.password-form label {
  display: grid;
  gap: 6px;
}

.password-form label span {
  color: #536176;
  font-size: 11px;
  font-weight: 650;
}

.password-form p {
  margin: 0;
  color: #7d899c;
  font-size: 11px;
}
</style>
