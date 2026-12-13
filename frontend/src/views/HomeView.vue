<script setup lang="ts">
const isDevelopment = import.meta.env.DEV;
const foundationItems = [
  '分层后端骨架',
  'Vue 3 前端骨架',
  '需求边界与测试基线'
];
</script>

<template>
  <main class="home">
    <section class="home__panel" aria-labelledby="home-title">
      <p class="home__eyebrow">.NET 平台技术期末大作业</p>
      <h1 id="home-title">FlowPact</h1>
      <p class="home__lead">
        工程基础框架已就绪。登录、图文档、分享、版本与编辑器等业务实现尚未开始。
      </p>
      <ul class="home__list">
        <li v-for="item in foundationItems" :key="item">{{ item }}</li>
      </ul>
      <p class="home__note">
        所有后续实现必须先满足需求边界和测试用例，不得先扩展题目范围。
      </p>
      <RouterLink v-if="isDevelopment" class="home__dev-link" to="/dev/drawio">
        打开 draw.io 开发验证页
      </RouterLink>
    </section>
  </main>
</template>

<style scoped>
.home {
  min-height: 100vh;
  display: grid;
  place-items: center;
  padding: var(--space-8);
}

.home__dev-link {
  display: inline-block;
  margin-top: var(--space-4);
  color: var(--color-primary);
  font-size: var(--font-size-sm);
  font-weight: 700;
}
</style>
