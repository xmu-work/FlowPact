<script setup lang="ts">
import {
  ElButton,
  ElForm,
  ElFormItem,
  ElInput,
  ElMessage,
  type FormInstance,
  type FormRules
} from 'element-plus';
import { reactive, ref } from 'vue';
import { useRoute, useRouter } from 'vue-router';

import { isMockApi } from '@/api';
import { login } from '@/app/auth';

const route = useRoute();
const router = useRouter();
const formRef = ref<FormInstance>();
const submitting = ref(false);
const form = reactive({
  username: '',
  password: ''
});
const rules: FormRules = {
  username: [
    { required: true, message: '请输入账号', trigger: 'blur' },
    { min: 2, max: 64, message: '账号长度应为 2–64 个字符', trigger: 'blur' }
  ],
  password: [
    { required: true, message: '请输入密码', trigger: 'blur' },
    { min: 6, max: 128, message: '密码长度应为 6–128 个字符', trigger: 'blur' }
  ]
};

function fillDemoAccount() {
  form.username = 'user';
  form.password = 'user123';
}

async function submit() {
  const valid = await formRef.value?.validate().catch(() => false);
  if (!valid) {
    return;
  }

  submitting.value = true;
  try {
    await login(form.username, form.password);
    const redirect =
      typeof route.query.redirect === 'string'
        ? route.query.redirect
        : '/diagrams';
    await router.replace(redirect);
  } catch (error) {
    ElMessage.error(
      error instanceof Error ? error.message : '登录失败，请稍后重试'
    );
  } finally {
    submitting.value = false;
  }
}
</script>

<template>
  <main class="login-page">
    <section class="login-visual" aria-label="FlowPact 产品介绍">
      <div class="brand">
        <span class="brand__mark">
          <svg width="25" height="25" viewBox="0 0 24 24" fill="none">
            <rect x="3" y="3" width="7" height="6" rx="2" stroke="currentColor" stroke-width="1.8" />
            <rect x="14" y="15" width="7" height="6" rx="2" stroke="currentColor" stroke-width="1.8" />
            <path d="M10 6h4a3 3 0 0 1 3 3v3a3 3 0 0 1-3 3H9a3 3 0 0 1-3-3v-2" stroke="currentColor" stroke-width="1.8" />
          </svg>
        </span>
        <span>
          <strong>FlowPact</strong>
          <small>个人流程图工作台</small>
        </span>
      </div>

      <div class="visual-copy">
        <p class="eyebrow">清晰表达每一次思考</p>
        <h1>让流程图成为<br />你的第二语言</h1>
        <p>
          创建、编辑与保存个人流程图，通过协作者或只读分享链接与他人协作。
        </p>
      </div>

      <div class="flow-illustration" aria-hidden="true">
        <div class="flow-node flow-node--start">想法</div>
        <span class="flow-line flow-line--one" />
        <div class="flow-node flow-node--middle">梳理</div>
        <span class="flow-line flow-line--two" />
        <div class="flow-node flow-node--end">成图</div>
      </div>

      <p class="visual-footer">账号与权限底座 · draw.io 自托管 · 原始 XML 存储</p>
    </section>

    <section class="login-form-wrap">
      <div class="login-card">
        <div class="login-card__heading">
          <p class="eyebrow">欢迎回来</p>
          <h2>登录 FlowPact</h2>
          <p>使用你的账号继续管理流程图。</p>
        </div>

        <el-form
          ref="formRef"
          :model="form"
          :rules="rules"
          label-position="top"
          @submit.prevent="submit"
        >
          <el-form-item label="账号" prop="username">
            <el-input
              v-model="form.username"
              size="large"
              autocomplete="username"
              placeholder="请输入账号"
              @keyup.enter="submit"
            />
          </el-form-item>
          <el-form-item label="密码" prop="password">
            <el-input
              v-model="form.password"
              size="large"
              type="password"
              show-password
              autocomplete="current-password"
              placeholder="请输入密码"
              @keyup.enter="submit"
            />
          </el-form-item>
          <el-button
            class="submit-button"
            type="primary"
            size="large"
            native-type="submit"
            :loading="submitting"
          >
            登录
          </el-button>
        </el-form>

        <div v-if="isMockApi" class="demo-account">
          <div>
            <strong>Mock 演示账号</strong>
            <span>账号 user · 密码 user123</span>
          </div>
          <button type="button" @click="fillDemoAccount">填入账号</button>
        </div>

        <p class="login-note">
          除分享只读页面外，所有业务页面均需登录后访问。
        </p>
      </div>
    </section>
  </main>
</template>

<style scoped>
.login-page {
  display: grid;
  grid-template-columns: minmax(520px, 1.08fr) minmax(480px, 0.92fr);
  min-height: 100vh;
  background: #f4f7fb;
}

.login-visual {
  position: relative;
  display: flex;
  min-height: 100vh;
  flex-direction: column;
  overflow: hidden;
  padding: 44px 54px;
  color: #edf4ff;
  background:
    radial-gradient(circle at 12% 12%, rgb(80 131 235 / 45%), transparent 28%),
    radial-gradient(circle at 86% 84%, rgb(38 107 225 / 30%), transparent 32%),
    #12213c;
}

.login-visual::after {
  position: absolute;
  inset: 0;
  background-image:
    linear-gradient(rgb(255 255 255 / 4%) 1px, transparent 1px),
    linear-gradient(90deg, rgb(255 255 255 / 4%) 1px, transparent 1px);
  background-size: 44px 44px;
  content: "";
  mask-image: linear-gradient(to bottom, rgb(0 0 0 / 40%), transparent 85%);
  pointer-events: none;
}

.brand {
  position: relative;
  z-index: 1;
  display: flex;
  align-items: center;
  gap: 13px;
}

.brand__mark {
  display: grid;
  width: 44px;
  height: 44px;
  place-items: center;
  border-radius: 13px;
  color: #fff;
  background: linear-gradient(145deg, #4a8cff, #1e57d5);
  box-shadow: 0 12px 28px rgb(20 78 191 / 40%);
}

.brand strong {
  display: block;
  color: #fff;
  font-size: 22px;
  letter-spacing: 0.01em;
}

.brand small {
  display: block;
  margin-top: 3px;
  color: #8fa8ca;
  font-size: 10px;
  letter-spacing: 0.12em;
}

.visual-copy {
  position: relative;
  z-index: 1;
  max-width: 560px;
  margin-top: 110px;
}

.eyebrow {
  margin: 0;
  color: #7eaeff;
  font-size: 12px;
  font-weight: 750;
  letter-spacing: 0.12em;
}

.visual-copy h1 {
  margin: 18px 0 20px;
  color: #fff;
  font-size: clamp(44px, 4.2vw, 64px);
  font-weight: 760;
  letter-spacing: -0.045em;
  line-height: 1.15;
}

.visual-copy > p:last-child {
  max-width: 460px;
  margin: 0;
  color: #a9bbd4;
  font-size: 15px;
  line-height: 1.9;
}

.flow-illustration {
  position: relative;
  z-index: 1;
  width: 560px;
  height: 155px;
  margin-top: 54px;
}

.flow-node {
  position: absolute;
  display: grid;
  width: 118px;
  height: 58px;
  place-items: center;
  border: 1px solid rgb(157 192 255 / 35%);
  border-radius: 12px;
  color: #eaf3ff;
  background: rgb(47 91 163 / 50%);
  box-shadow: 0 20px 45px rgb(4 20 48 / 25%);
  font-size: 14px;
  font-weight: 650;
  backdrop-filter: blur(8px);
}

.flow-node--start {
  top: 14px;
  left: 0;
}

.flow-node--middle {
  top: 72px;
  left: 220px;
  border-radius: 50px;
  background: rgb(37 99 235 / 65%);
}

.flow-node--end {
  top: 4px;
  right: 0;
  border-color: rgb(113 235 199 / 35%);
  background: rgb(14 116 114 / 48%);
}

.flow-line {
  position: absolute;
  height: 2px;
  background: linear-gradient(90deg, #6f9fff, #5a87d9);
  transform-origin: left center;
}

.flow-line::after {
  position: absolute;
  top: -4px;
  right: -1px;
  width: 8px;
  height: 8px;
  border-top: 2px solid #6f9fff;
  border-right: 2px solid #6f9fff;
  content: "";
  transform: rotate(45deg);
}

.flow-line--one {
  top: 45px;
  left: 116px;
  width: 140px;
  transform: rotate(24deg);
}

.flow-line--two {
  top: 102px;
  left: 336px;
  width: 145px;
  transform: rotate(-24deg);
}

.visual-footer {
  position: relative;
  z-index: 1;
  margin: auto 0 0;
  color: #748daf;
  font-size: 11px;
}

.login-form-wrap {
  display: grid;
  min-height: 100vh;
  place-items: center;
  padding: 48px;
}

.login-card {
  width: min(420px, 100%);
  padding: 38px 40px 32px;
  border: 1px solid #dfe6f0;
  border-radius: 18px;
  background: #fff;
  box-shadow: 0 24px 70px rgb(23 44 79 / 10%);
}

.login-card__heading {
  margin-bottom: 28px;
}

.login-card__heading .eyebrow {
  color: #2563eb;
}

.login-card__heading h2 {
  margin: 10px 0 8px;
  font-size: 28px;
  letter-spacing: -0.025em;
}

.login-card__heading > p:last-child {
  margin: 0;
  color: #6f7c90;
  font-size: 13px;
}

.submit-button {
  width: 100%;
  margin-top: 4px;
}

.demo-account {
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  margin-top: 20px;
  padding: 12px 14px;
  border: 1px dashed #cbd9ee;
  border-radius: 9px;
  color: #5e6e86;
  background: #f8fbff;
  font-size: 11px;
}

.demo-account strong,
.demo-account span {
  display: block;
}

.demo-account strong {
  color: #34445c;
  font-size: 11px;
}

.demo-account span {
  margin-top: 3px;
}

.demo-account button {
  flex: none;
  padding: 6px 9px;
  border: 1px solid #c8d8f0;
  border-radius: 6px;
  color: #2459c8;
  background: #fff;
  cursor: pointer;
  font-size: 11px;
  font-weight: 650;
}

.login-note {
  margin: 24px 0 0;
  color: #9aa5b6;
  font-size: 10px;
  text-align: center;
}

.login-card :deep(.el-form-item__label) {
  color: #3f4b5f;
  font-size: 12px;
  font-weight: 650;
}

.login-card :deep(.el-input__wrapper) {
  border-radius: 8px;
  box-shadow: 0 0 0 1px #dfe6f0 inset;
}

.login-card :deep(.el-input__wrapper.is-focus) {
  box-shadow: 0 0 0 1px #2563eb inset;
}
</style>
