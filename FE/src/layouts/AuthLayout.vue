<template>
  <div class="layout-auth">
    <div class="auth-card-container">
      <router-view />
    </div>
  </div>
</template>

<style lang="scss" scoped>
.layout-auth {
  min-height: 100vh;
  display: flex;
  align-items: center;
  justify-content: center;
  background: radial-gradient(circle at 50% 20%, #eff6ff 0%, #f8fafc 100%);
  padding: $spacing-4;
}

.auth-card-container {
  width: 100%;
  max-width: 440px;
}
</style>
