<script setup lang="ts">
import {
  ElButton,
  ElCheckbox,
  ElDialog,
  ElInput,
  ElMessage,
  ElMessageBox,
  ElOption,
  ElPagination,
  ElSelect
} from 'element-plus';
import { computed, reactive, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';

import { flowPactApi } from '@/api';
import type {
  AccountRole,
  AdminDiagramMetadata,
  AuditLogEntry,
  PermissionCode,
  RoleSummary
} from '@/api/contracts';
import AppShell from '@/components/AppShell.vue';
import { formatBytes, formatDateTime } from '@/shared/format';

type AdminTab = 'users' | 'roles' | 'logs' | 'diagrams';

const permissionOptions: Array<{ code: PermissionCode; label: string }> = [
  { code: 'diagram.view_shared', label: '访客查看分享图' },
  { code: 'diagram.create', label: '创建图' },
  { code: 'diagram.edit_own', label: '编辑自己的图' },
  { code: 'diagram.delete_own', label: '删除自己的图' },
  { code: 'diagram.share', label: '管理分享与协作者' },
  { code: 'diagram.transfer', label: '转交所有权' },
  { code: 'diagram.restore', label: '还原回收站图' },
  { code: 'diagram.edit_shared', label: '编辑共享图' },
  { code: 'admin.user_manage', label: '管理用户与角色' },
  { code: 'admin.metadata_view', label: '查看全站元数据' },
  { code: 'admin.log_view', label: '查看操作日志' }
];
const baselinePermissions: Record<RoleSummary['code'], PermissionCode[]> = {
  Guest: ['diagram.view_shared'],
  User: [
    'diagram.create',
    'diagram.edit_own',
    'diagram.delete_own',
    'diagram.share',
    'diagram.transfer',
    'diagram.restore',
    'diagram.edit_shared'
  ],
  Admin: [
    'diagram.create',
    'diagram.edit_own',
    'diagram.delete_own',
    'admin.user_manage',
    'admin.metadata_view',
    'admin.log_view'
  ]
};

const route = useRoute();
const router = useRouter();
const activeTab = computed<AdminTab>(() => {
  const value = String(route.query.tab ?? 'users');
  return ['users', 'roles', 'logs', 'diagrams'].includes(value)
    ? (value as AdminTab)
    : 'users';
});

const userLoading = ref(false);
const users = ref<Awaited<ReturnType<typeof flowPactApi.listAdminUsers>>['items']>([]);
const userTotal = ref(0);
const userFilters = reactive({ search: '', role: '', status: '', page: 1, pageSize: 20 });
const createUserVisible = ref(false);
const createUserSubmitting = ref(false);
const createUserForm = reactive({
  username: '',
  displayName: '',
  password: '',
  role: 'User' as AccountRole
});
const resetPasswordVisible = ref(false);
const resetPasswordSubmitting = ref(false);
const resetPasswordTarget = ref<(typeof users.value)[number] | null>(null);
const resetPasswordValue = ref('');

const rolesLoading = ref(false);
const roles = ref<RoleSummary[]>([]);
const roleDraft = ref<Record<string, PermissionCode[]>>({});
const savingRole = ref<string | null>(null);

const logsLoading = ref(false);
const logs = ref<AuditLogEntry[]>([]);
const logTotal = ref(0);
const logFilters = reactive({
  actor: '',
  objectType: '',
  action: '',
  search: '',
  from: '',
  to: '',
  page: 1,
  pageSize: 20
});

const diagramLoading = ref(false);
const adminDiagrams = ref<AdminDiagramMetadata[]>([]);
const diagramTotal = ref(0);
const diagramFilters = reactive({ search: '', page: 1, pageSize: 20 });

watch(
  activeTab,
  (tab) => {
    if (tab === 'users') void loadUsers();
    if (tab === 'roles') void loadRoles();
    if (tab === 'logs') void loadLogs();
    if (tab === 'diagrams') void loadDiagrams();
  },
  { immediate: true }
);

function switchTab(tab: AdminTab) {
  void router.replace({ name: 'admin', query: { tab } });
}

async function loadUsers() {
  userLoading.value = true;
  try {
    const result = await flowPactApi.listAdminUsers({
      search: userFilters.search,
      role: userFilters.role as '' | 'Guest' | AccountRole,
      status: userFilters.status as '' | 'Active' | 'Disabled',
      page: userFilters.page,
      pageSize: userFilters.pageSize
    });
    users.value = result.items;
    userTotal.value = result.total;
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '加载用户失败');
  } finally {
    userLoading.value = false;
  }
}

function searchUsers() {
  userFilters.page = 1;
  void loadUsers();
}

function openCreateUser() {
  Object.assign(createUserForm, {
    username: '',
    displayName: '',
    password: '',
    role: 'User'
  });
  createUserVisible.value = true;
}

async function submitCreateUser() {
  if (
    createUserForm.username.trim().length < 3 ||
    !createUserForm.displayName.trim() ||
    createUserForm.password.length < 8
  ) {
    ElMessage.warning('请完整填写用户名、显示名称和至少 8 位密码');
    return;
  }

  createUserSubmitting.value = true;
  try {
    await flowPactApi.createAdminUser({ ...createUserForm });
    createUserVisible.value = false;
    ElMessage.success('用户已创建');
    await loadUsers();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '创建用户失败');
  } finally {
    createUserSubmitting.value = false;
  }
}

async function toggleUserStatus(target: (typeof users.value)[number]) {
  const nextStatus = target.status === 'Active' ? 'Disabled' : 'Active';
  try {
    if (nextStatus === 'Disabled') {
      await ElMessageBox.confirm(
        `停用“${target.displayName}”后，其所有会话会立即失效。`,
        '停用用户',
        { confirmButtonText: '确认停用', cancelButtonText: '取消', type: 'warning' }
      );
    }
    await flowPactApi.updateAdminUserStatus(target.id, nextStatus);
    ElMessage.success(nextStatus === 'Active' ? '用户已启用' : '用户已停用');
    await loadUsers();
  } catch (error) {
    if (error !== 'cancel' && error !== 'close') {
      ElMessage.error(error instanceof Error ? error.message : '更新状态失败');
    }
  }
}

function openResetPassword(target: (typeof users.value)[number]) {
  resetPasswordTarget.value = target;
  resetPasswordValue.value = '';
  resetPasswordVisible.value = true;
}

async function submitResetPassword() {
  if (resetPasswordTarget.value === null || resetPasswordValue.value.length < 8) {
    ElMessage.warning('请输入至少 8 位临时密码');
    return;
  }
  resetPasswordSubmitting.value = true;
  try {
    await flowPactApi.resetAdminUserPassword(resetPasswordTarget.value.id, {
      newPassword: resetPasswordValue.value
    });
    resetPasswordVisible.value = false;
    ElMessage.success('密码已重置，该用户现有会话已失效');
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '重置密码失败');
  } finally {
    resetPasswordSubmitting.value = false;
  }
}

async function assignRole(
  target: (typeof users.value)[number],
  value: string | number | boolean | undefined
) {
  try {
    await flowPactApi.assignAdminUserRole(target.id, {
      role: value as AccountRole
    });
    ElMessage.success('用户角色已更新');
    await loadUsers();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '授角失败');
    await loadUsers();
  }
}

async function loadRoles() {
  rolesLoading.value = true;
  try {
    roles.value = await flowPactApi.listAdminRoles();
    roleDraft.value = Object.fromEntries(
      roles.value.map((role) => [role.code, [...role.permissions]])
    );
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '加载角色失败');
  } finally {
    rolesLoading.value = false;
  }
}

function canGrant(role: RoleSummary, permission: PermissionCode) {
  return baselinePermissions[role.code].includes(permission);
}

async function saveRole(role: RoleSummary) {
  savingRole.value = role.code;
  try {
    await flowPactApi.updateRolePermissions(role.code, {
      permissions: roleDraft.value[role.code] ?? []
    });
    ElMessage.success('角色授权已更新，并立即对后续请求生效');
    await loadRoles();
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '保存角色授权失败');
    await loadRoles();
  } finally {
    savingRole.value = null;
  }
}

async function loadLogs() {
  logsLoading.value = true;
  try {
    const result = await flowPactApi.listAuditLogs({
      actor: logFilters.actor,
      objectType: logFilters.objectType,
      action: logFilters.action,
      search: logFilters.search,
      from: logFilters.from ? `${logFilters.from}T00:00:00Z` : undefined,
      to: logFilters.to ? `${logFilters.to}T00:00:00Z` : undefined,
      page: logFilters.page,
      pageSize: logFilters.pageSize
    });
    logs.value = result.items;
    logTotal.value = result.total;
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '加载日志失败');
  } finally {
    logsLoading.value = false;
  }
}

function searchLogs() {
  logFilters.page = 1;
  void loadLogs();
}

async function loadDiagrams() {
  diagramLoading.value = true;
  try {
    const result = await flowPactApi.listAdminDiagrams({
      search: diagramFilters.search,
      page: diagramFilters.page,
      pageSize: diagramFilters.pageSize
    });
    adminDiagrams.value = result.items;
    diagramTotal.value = result.total;
  } catch (error) {
    ElMessage.error(error instanceof Error ? error.message : '加载图元数据失败');
  } finally {
    diagramLoading.value = false;
  }
}

function searchDiagrams() {
  diagramFilters.page = 1;
  void loadDiagrams();
}
</script>

<template>
  <AppShell>
    <header class="admin-heading">
      <div>
        <span>系统管理</span>
        <h1>管理后台</h1>
        <p>管理者可维护账号、查看固定角色与操作日志，但不会看到他人图的绘制内容。</p>
      </div>
      <div class="admin-tabs">
        <button :class="{ active: activeTab === 'users' }" @click="switchTab('users')">用户</button>
        <button :class="{ active: activeTab === 'roles' }" @click="switchTab('roles')">角色授权</button>
        <button :class="{ active: activeTab === 'logs' }" @click="switchTab('logs')">操作日志</button>
        <button :class="{ active: activeTab === 'diagrams' }" @click="switchTab('diagrams')">图元数据</button>
      </div>
    </header>

    <section v-if="activeTab === 'users'" class="admin-panel">
      <div class="panel-toolbar">
        <div class="filters">
          <el-input v-model="userFilters.search" placeholder="搜索用户名或显示名" clearable @keyup.enter="searchUsers" />
          <el-select v-model="userFilters.role" placeholder="角色" clearable @change="searchUsers">
            <el-option label="注册用户" value="User" />
            <el-option label="系统管理员" value="Admin" />
          </el-select>
          <el-select v-model="userFilters.status" placeholder="状态" clearable @change="searchUsers">
            <el-option label="正常" value="Active" />
            <el-option label="已停用" value="Disabled" />
          </el-select>
          <el-button @click="searchUsers">查询</el-button>
        </div>
        <el-button type="primary" @click="openCreateUser">新增用户</el-button>
      </div>
      <div v-if="userLoading" class="state-row">正在加载用户…</div>
      <table v-else>
        <thead><tr><th>用户</th><th>角色</th><th>状态</th><th>创建时间</th><th>操作</th></tr></thead>
        <tbody>
          <tr v-for="account in users" :key="account.id">
            <td><strong>{{ account.displayName }}</strong><small>@{{ account.username }}</small></td>
            <td>
              <el-select
                :model-value="account.role"
                aria-label="用户角色"
                @change="(value) => assignRole(account, value)"
              >
                <el-option label="注册用户" value="User" />
                <el-option label="系统管理员" value="Admin" />
              </el-select>
            </td>
            <td><span class="status" :class="{ disabled: account.status === 'Disabled' }">{{ account.status === 'Active' ? '正常' : '已停用' }}</span></td>
            <td>{{ formatDateTime(account.createdAt) }}</td>
            <td>
              <div class="row-actions">
                <el-button text @click="openResetPassword(account)">重置密码</el-button>
                <el-button text :type="account.status === 'Active' ? 'danger' : 'primary'" @click="toggleUserStatus(account)">
                  {{ account.status === 'Active' ? '停用' : '启用' }}
                </el-button>
              </div>
            </td>
          </tr>
        </tbody>
      </table>
      <div v-if="!userLoading && users.length === 0" class="state-row">没有符合条件的用户</div>
      <footer class="pagination">
        <span>共 {{ userTotal }} 个账号</span>
        <el-pagination v-model:current-page="userFilters.page" :page-size="userFilters.pageSize" :total="userTotal" layout="prev, pager, next" background @current-change="loadUsers" />
      </footer>
    </section>

    <section v-else-if="activeTab === 'roles'" class="admin-panel">
      <div v-if="rolesLoading" class="state-row">正在加载角色…</div>
      <div v-else class="role-grid">
        <article v-for="role in roles" :key="role.code" class="role-card">
          <header>
            <div><h2>{{ role.name }}</h2><small>{{ role.code }} · 内置角色不可增删</small></div>
            <el-button type="primary" :loading="savingRole === role.code" @click="saveRole(role)">保存</el-button>
          </header>
          <el-checkbox-group
            v-model="roleDraft[role.code]"
            class="permission-list"
          >
            <label v-for="permission in permissionOptions" :key="permission.code" :class="{ locked: !canGrant(role, permission.code) }">
              <el-checkbox
                :value="permission.code"
                :disabled="!canGrant(role, permission.code)"
              >
                {{ permission.label }}
              </el-checkbox>
              <code>{{ permission.code }}</code>
              <span v-if="!canGrant(role, permission.code)">矩阵留空 · 锁定</span>
            </label>
          </el-checkbox-group>
        </article>
      </div>
    </section>

    <section v-else-if="activeTab === 'logs'" class="admin-panel">
      <div class="panel-toolbar">
        <div class="filters filters--logs">
          <el-input v-model="logFilters.actor" placeholder="操作人" clearable />
          <el-input v-model="logFilters.objectType" placeholder="对象类型" clearable />
          <el-input v-model="logFilters.action" placeholder="动作编码" clearable />
          <el-input v-model="logFilters.search" placeholder="关键词" clearable @keyup.enter="searchLogs" />
          <input v-model="logFilters.from" type="date" aria-label="日志开始日期" />
          <input v-model="logFilters.to" type="date" aria-label="日志结束日期" />
          <el-button @click="searchLogs">查询</el-button>
        </div>
      </div>
      <div v-if="logsLoading" class="state-row">正在加载日志…</div>
      <table v-else>
        <thead><tr><th>时间</th><th>操作人</th><th>动作</th><th>对象</th><th>脱敏详情</th></tr></thead>
        <tbody>
          <tr v-for="log in logs" :key="log.id">
            <td>{{ formatDateTime(log.createdAt) }}</td>
            <td>{{ log.actorDisplayName ?? '匿名访客' }}<small v-if="log.actorUsername">@{{ log.actorUsername }}</small></td>
            <td><code>{{ log.action }}</code></td>
            <td>{{ log.objectType }}<small>{{ log.objectId ?? '—' }}</small></td>
            <td class="detail-cell">{{ log.detail ?? '—' }}</td>
          </tr>
        </tbody>
      </table>
      <div v-if="!logsLoading && logs.length === 0" class="state-row">没有符合条件的日志</div>
      <footer class="pagination">
        <span>共 {{ logTotal }} 条日志</span>
        <el-pagination v-model:current-page="logFilters.page" :page-size="logFilters.pageSize" :total="logTotal" layout="prev, pager, next" background @current-change="loadLogs" />
      </footer>
    </section>

    <section v-else class="admin-panel">
      <div class="panel-toolbar">
        <div class="filters">
          <el-input v-model="diagramFilters.search" placeholder="搜索图标题或所有者" clearable @keyup.enter="searchDiagrams" />
          <el-button @click="searchDiagrams">查询</el-button>
        </div>
        <span class="privacy-note">仅元数据 · 不含 XML</span>
      </div>
      <div v-if="diagramLoading" class="state-row">正在加载全站图元数据…</div>
      <table v-else>
        <thead><tr><th>标题</th><th>所有者</th><th>状态</th><th>大小</th><th>创建时间</th><th>更新时间</th></tr></thead>
        <tbody>
          <tr v-for="diagram in adminDiagrams" :key="diagram.id">
            <td><strong>{{ diagram.title }}</strong></td>
            <td>{{ diagram.ownerName }}</td>
            <td>{{ diagram.status === 'Active' ? '正常' : '回收站' }}</td>
            <td>{{ formatBytes(diagram.sizeBytes) }}</td>
            <td>{{ formatDateTime(diagram.createdAt) }}</td>
            <td>{{ formatDateTime(diagram.updatedAt) }}</td>
          </tr>
        </tbody>
      </table>
      <div v-if="!diagramLoading && adminDiagrams.length === 0" class="state-row">没有符合条件的图</div>
      <footer class="pagination">
        <span>共 {{ diagramTotal }} 张图</span>
        <el-pagination v-model:current-page="diagramFilters.page" :page-size="diagramFilters.pageSize" :total="diagramTotal" layout="prev, pager, next" background @current-change="loadDiagrams" />
      </footer>
    </section>

    <el-dialog v-model="createUserVisible" title="新增用户" width="440px" append-to-body>
      <div class="form-grid">
        <label><span>用户名</span><el-input v-model="createUserForm.username" placeholder="3-64 位字母数字或 ._-" /></label>
        <label><span>显示名称</span><el-input v-model="createUserForm.displayName" /></label>
        <label><span>初始密码</span><el-input v-model="createUserForm.password" type="password" show-password placeholder="至少 8 个字符" /></label>
        <label><span>账号角色</span>
          <el-select v-model="createUserForm.role">
            <el-option label="注册用户" value="User" /><el-option label="系统管理员" value="Admin" />
          </el-select>
        </label>
      </div>
      <template #footer>
        <el-button @click="createUserVisible = false">取消</el-button>
        <el-button type="primary" :loading="createUserSubmitting" @click="submitCreateUser">创建用户</el-button>
      </template>
    </el-dialog>

    <el-dialog v-model="resetPasswordVisible" title="重置密码" width="420px" append-to-body>
      <p class="dialog-note">为“{{ resetPasswordTarget?.displayName }}”设置临时密码。保存后其所有既有会话立即失效。</p>
      <el-input v-model="resetPasswordValue" type="password" show-password placeholder="至少 8 个字符" aria-label="临时密码" />
      <template #footer>
        <el-button @click="resetPasswordVisible = false">取消</el-button>
        <el-button type="primary" :loading="resetPasswordSubmitting" @click="submitResetPassword">确认重置</el-button>
      </template>
    </el-dialog>
  </AppShell>
</template>

<style scoped>
.admin-heading { display: flex; align-items: flex-end; justify-content: space-between; gap: 24px; margin-bottom: 20px; }
.admin-heading span { color: #6c7c93; font-size: 11px; }
.admin-heading h1 { margin: 4px 0; font-size: 28px; }
.admin-heading p { margin: 0; color: #748196; font-size: 12px; }
.admin-tabs { display: flex; gap: 4px; padding: 4px; border-radius: 10px; background: #e9eef6; }
.admin-tabs button { padding: 8px 14px; border: 0; border-radius: 7px; color: #607087; background: transparent; cursor: pointer; }
.admin-tabs button.active { color: #214d9e; background: #fff; box-shadow: 0 2px 7px rgb(34 61 110 / 10%); font-weight: 700; }
.admin-panel { min-height: 560px; overflow: hidden; border: 1px solid var(--color-border); border-radius: 12px; background: #fff; box-shadow: 0 8px 24px rgb(25 47 89 / 5%); }
.panel-toolbar { display: flex; align-items: center; justify-content: space-between; gap: 16px; padding: 14px 16px; border-bottom: 1px solid #edf1f6; }
.filters { display: flex; flex-wrap: wrap; gap: 8px; }
.filters .el-input, .filters .el-select { width: 170px; }
.filters--logs .el-input { width: 135px; }
.filters input[type="date"] { height: 32px; padding: 0 8px; border: 1px solid #dcdfe6; border-radius: 6px; color: #536176; }
.privacy-note { padding: 5px 9px; border-radius: 99px; color: #456291; background: #eef4ff; font-size: 10px; font-weight: 700; }
table { width: 100%; border-collapse: collapse; table-layout: fixed; font-size: 11px; }
th { height: 38px; padding: 0 14px; color: #8491a4; background: #fafbfd; font-size: 10px; text-align: left; }
td { height: 58px; padding: 8px 14px; border-top: 1px solid #edf1f6; color: #48556a; vertical-align: middle; }
td strong, td small { display: block; }
td strong { color: var(--color-text); font-size: 12px; }
td small { margin-top: 3px; color: #8894a5; font-size: 9px; word-break: break-all; }
td .el-select { width: 130px; }
.status { padding: 4px 8px; border-radius: 99px; color: #1d7a4d; background: #eaf8f0; font-size: 10px; font-weight: 650; }
.status.disabled { color: #8a5a00; background: #fff4d8; }
.row-actions { display: flex; gap: 2px; }
.detail-cell { overflow: hidden; color: #68758a; font-family: Consolas, monospace; font-size: 10px; text-overflow: ellipsis; white-space: nowrap; }
.state-row { display: grid; min-height: 280px; place-items: center; color: #7d899b; font-size: 12px; }
.pagination { display: flex; align-items: center; justify-content: space-between; padding: 14px 16px; color: #7b8799; font-size: 10px; }
.role-grid { display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 12px; padding: 16px; }
.role-card { padding: 14px; border: 1px solid var(--color-border); border-radius: 10px; }
.role-card header { display: flex; align-items: flex-start; justify-content: space-between; margin-bottom: 12px; }
.role-card h2 { margin: 0; font-size: 15px; }
.role-card header small { color: #8491a4; font-size: 10px; }
.permission-list { display: grid; gap: 5px; }
.permission-list label { display: grid; grid-template-columns: 1fr; gap: 2px; padding: 7px; border-radius: 7px; background: #f7f9fc; }
.permission-list label.locked { opacity: 0.58; }
.permission-list code { color: #7d899b; font-size: 9px; }
.permission-list label > span { color: #a06600; font-size: 9px; }
.form-grid { display: grid; gap: 12px; }
.form-grid label { display: grid; gap: 5px; }
.form-grid label span { color: #526177; font-size: 11px; font-weight: 650; }
.dialog-note { margin: 0 0 12px; color: #68758a; font-size: 12px; line-height: 1.6; }
</style>
