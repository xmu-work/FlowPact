<script setup lang="ts">
import { ElButton } from 'element-plus';
import { onMounted, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';

import { flowPactApi } from '@/api';
import type { SharedDiagram } from '@/api/contracts';
import AppIcon from '@/components/AppIcon.vue';
import DrawioEditor from '@/features/editor/DrawioEditor.vue';
import { formatDateTime } from '@/shared/format';

const route = useRoute();
const router = useRouter();
const diagram = ref<SharedDiagram | null>(null);
const loading = ref(true);
const errorMessage = ref('');

onMounted(async () => {
  try {
    const token = String(route.params.token ?? '');
    diagram.value = await flowPactApi.getSharedDiagram(token);
  } catch (error) {
    errorMessage.value =
      error instanceof Error
        ? error.message
        : '分享链接无效，请联系分享者获取新链接。';
  } finally {
    loading.value = false;
  }
});
</script>

<template>
  <main class="shared-page">
    <header class="shared-header">
      <div class="brand">
        <span class="brand__mark"><AppIcon name="diagram" :size="20" /></span>
        <span>
          <strong>FlowPact</strong>
          <small>只读分享</small>
        </span>
      </div>
      <template v-if="diagram">
        <div class="shared-title">
          <h1>{{ diagram.title }}</h1>
          <span>由 {{ diagram.ownerName }} 分享 · 第 {{ diagram.currentVersionNo }} 版 · {{ formatDateTime(diagram.updatedAt) }}</span>
        </div>
        <span class="readonly-badge">只读查看</span>
      </template>
    </header>

    <section v-if="loading" class="shared-state">
      <span class="spinner" />
      <h2>正在加载分享内容…</h2>
    </section>

    <section v-else-if="errorMessage" class="shared-state">
      <span class="state-icon"><AppIcon name="clock" :size="28" /></span>
      <h2>无法查看这张图</h2>
      <p>{{ errorMessage }}</p>
      <el-button type="primary" @click="router.push({ name: 'login' })">
        前往登录
      </el-button>
    </section>

    <section v-else-if="diagram" class="shared-editor">
      <DrawioEditor
        :xml="diagram.content"
        :title="diagram.title"
        read-only
        @error="errorMessage = `图加载失败：${$event}`"
      />
    </section>
  </main>
</template>

<style scoped>
.shared-page {
  display: flex;
  min-height: 100vh;
  flex-direction: column;
  background: #f4f7fb;
}

.shared-header {
  display: flex;
  min-height: 68px;
  align-items: center;
  gap: 24px;
  padding: 10px 24px;
  border-bottom: 1px solid var(--color-border);
  background: #fff;
}

.brand {
  display: flex;
  align-items: center;
  gap: 10px;
}

.brand__mark {
  display: grid;
  width: 36px;
  height: 36px;
  place-items: center;
  border-radius: 10px;
  color: #fff;
  background: #2563eb;
}

.brand strong,
.brand small {
  display: block;
}

.brand strong {
  font-size: 15px;
}

.brand small {
  color: #7e8b9f;
  font-size: 10px;
}

.shared-title {
  min-width: 0;
  flex: 1;
}

.shared-title h1 {
  margin: 0;
  overflow: hidden;
  font-size: 16px;
  text-overflow: ellipsis;
  white-space: nowrap;
}

.shared-title span {
  color: #7e8b9f;
  font-size: 10px;
}

.readonly-badge {
  padding: 6px 10px;
  border-radius: 99px;
  color: #805b10;
  background: #fff7df;
  font-size: 11px;
  font-weight: 650;
}

.shared-editor {
  min-height: 0;
  flex: 1;
  padding: 16px 24px 24px;
}

.shared-editor :deep([data-testid="drawio-editor"]) {
  height: calc(100vh - 108px);
  min-height: 0;
}

.shared-state {
  display: grid;
  flex: 1;
  place-items: center;
  align-content: center;
  text-align: center;
}

.shared-state h2 {
  margin: 14px 0 6px;
  font-size: 18px;
}

.shared-state p {
  margin: 0 0 18px;
  color: #778397;
  font-size: 12px;
}

.spinner {
  width: 30px;
  height: 30px;
  border: 3px solid #dfe7f2;
  border-top-color: #2563eb;
  border-radius: 50%;
  animation: spin 0.8s linear infinite;
}

.state-icon {
  display: grid;
  width: 64px;
  height: 64px;
  place-items: center;
  border-radius: 18px;
  color: #687a97;
  background: #e9eef7;
}

@keyframes spin {
  to {
    transform: rotate(360deg);
  }
}
</style>
