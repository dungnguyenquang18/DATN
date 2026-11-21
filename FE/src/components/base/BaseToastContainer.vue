<template>
  <Teleport to="body">
    <div class="base-toast-container">
      <TransitionGroup name="toast-slide">
        <BaseToast
          v-for="item in toastState.toasts"
          :key="item.id"
          :type="item.type"
          :message="item.message"
          :duration="item.duration"
          :closable="item.closable"
          @close="handleToastClose(item.id)"
        />
      </TransitionGroup>
    </div>
  </Teleport>
</template>

<script setup>
import BaseToast from './BaseToast.vue'
import { toastState, toast } from '@/services/toast'

const handleToastClose = (id) => {
  toast.remove(id)
}
</script>

<style lang="scss" scoped>
.base-toast-container {
  position: fixed;
  top: 32px;
  left: 50%;
  transform: translateX(-50%);
  z-index: 3000;
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 12px;
  pointer-events: none;
}

// Hiệu ứng trượt từ trên xuống khi xuất hiện, và trượt ngược từ dưới lên trên khi đóng
.toast-slide-enter-active {
  transition: all 0.4s cubic-bezier(0.16, 1, 0.3, 1);
}

.toast-slide-leave-active {
  transition: all 0.3s cubic-bezier(0.4, 0, 0.2, 1);
}

.toast-slide-enter-from {
  opacity: 0;
  transform: translateY(-120%) scale(0.9);
}

.toast-slide-enter-to {
  opacity: 1;
  transform: translateY(0) scale(1);
}

.toast-slide-leave-from {
  opacity: 1;
  transform: translateY(0) scale(1);
}

.toast-slide-leave-to {
  opacity: 0;
  transform: translateY(-120%) scale(0.9);
}

.toast-slide-move {
  transition: transform 0.35s cubic-bezier(0.16, 1, 0.3, 1);
}
</style>
