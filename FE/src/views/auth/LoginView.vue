<template>
  <div class="login-view">
    <div class="login-header">
      <div class="login-logo">
        <svg width="28" height="28" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2">
          <rect x="2" y="2" width="20" height="8" rx="2" ry="2"></rect>
          <rect x="2" y="14" width="20" height="8" rx="2" ry="2"></rect>
          <line x1="6" y1="6" x2="6.01" y2="6"></line>
          <line x1="6" y1="18" x2="6.01" y2="18"></line>
        </svg>
      </div>
      <h2>NOC AI Surveillance</h2>
      <p>Hệ thống giám sát & dự báo sự cố mạng lõi</p>
    </div>

    <BaseCard class="login-card">
      <form @submit.prevent="handleLogin" class="login-form" novalidate>
        <BaseAlert v-if="errorMessage" variant="danger" :closable="true" @close="errorMessage = ''">
          {{ errorMessage }}
        </BaseAlert>

        <BaseInput
          v-model="account"
          label="Tài khoản hoặc email"
          placeholder="Ví dụ: admin hoặc email quản trị"
          :error="accountError"
          required
          @update:model-value="onAccountInput"
        >
          <template #prefix>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <path d="M19 21v-2a4 4 0 0 0-4-4H9a4 4 0 0 0-4 4v2"></path>
              <circle cx="12" cy="7" r="4"></circle>
            </svg>
          </template>
        </BaseInput>

        <BaseInput
          v-model="password"
          type="password"
          label="Mật khẩu"
          placeholder="Nhập mật khẩu"
          :error="passwordError"
          required
          @update:model-value="onPasswordInput"
        >
          <template #prefix>
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2">
              <rect width="18" height="11" x="3" y="11" rx="2" ry="2"></rect>
              <path d="M7 11V7a5 5 0 0 1 10 0v4"></path>
            </svg>
          </template>
        </BaseInput>

        <div class="auth-hint">
          <small>Đăng nhập bằng tài khoản quản trị hoặc kỹ sư NOC đã được cấp quyền.</small>
        </div>

        <div class="action-buttons">
          <BaseButton
            type="submit"
            variant="primary"
            size="lg"
            :block="true"
            :loading="loading"
          >
            Đăng nhập hệ thống
          </BaseButton>
        </div>
      </form>
    </BaseCard>

    <div class="login-footer">
      <span>Chỉ dành cho Kỹ sư NOC & Kíp trực vận hành nội bộ</span>
    </div>
  </div>
</template>

<script setup>
import { ref } from 'vue'
import { useRouter } from 'vue-router'
import { useAuthStore } from '@/stores/auth'
import BaseCard from '@/components/base/BaseCard.vue'
import BaseInput from '@/components/base/BaseInput.vue'
import BaseButton from '@/components/base/BaseButton.vue'
import BaseAlert from '@/components/base/BaseAlert.vue'

const account = ref('')
const password = ref('')
const accountError = ref('')
const passwordError = ref('')
const loading = ref(false)
const errorMessage = ref('')

const router = useRouter()
const authStore = useAuthStore()

const onAccountInput = () => {
  if (accountError.value) accountError.value = ''
  if (errorMessage.value) errorMessage.value = ''
}

const onPasswordInput = () => {
  if (passwordError.value) passwordError.value = ''
  if (errorMessage.value) errorMessage.value = ''
}

const handleLogin = async () => {
  accountError.value = ''
  passwordError.value = ''
  errorMessage.value = ''

  let hasError = false
  if (!account.value || !account.value.trim()) {
    accountError.value = 'Vui lòng nhập tài khoản hoặc email.'
    hasError = true
  }

  if (!password.value) {
    passwordError.value = 'Vui lòng nhập mật khẩu.'
    hasError = true
  }

  if (hasError) return

  loading.value = true
  try {
    await authStore.login(account.value.trim(), password.value)
    router.push('/dashboard')
  } catch (err) {
    // Ưu tiên hiển thị thông báo thân thiện từ Backend thay vì JSON thô
    errorMessage.value = err.message || 'Tên đăng nhập hoặc mật khẩu không chính xác.'
  } finally {
    loading.value = false
  }
}
</script>

<style lang="scss" scoped>
.login-view {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: $spacing-6;
  width: 100%;
}

.login-header {
  display: flex;
  flex-direction: column;
  align-items: center;
  text-align: center;
  gap: $spacing-2;

  .login-logo {
    width: 52px;
    height: 52px;
    border-radius: $radius-lg;
    background: linear-gradient(135deg, $color-primary, #1e40af);
    color: white;
    display: flex;
    align-items: center;
    justify-content: center;
    box-shadow: $shadow-md;
    margin-bottom: $spacing-2;
  }

  h2 {
    font-size: $font-2xl;
    font-weight: $font-weight-bold;
    color: $color-text-main;
  }

  p {
    font-size: $font-sm;
    color: $color-text-secondary;
  }
}

.login-card {
  width: 100%;
  max-width: 440px;
}

.login-form {
  display: flex;
  flex-direction: column;
  gap: $spacing-4;
}

.auth-hint {
  color: $color-text-muted;
  margin-top: -$spacing-1;
}

.action-buttons {
  display: flex;
  flex-direction: column;
  gap: $spacing-3;
  margin-top: $spacing-2;
}

.login-footer {
  font-size: $font-xs;
  color: $color-text-muted;
  text-align: center;
}
</style>
