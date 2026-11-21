<template>
  <router-view />

  <!-- Global BaseMessageBox dùng cho messageBox.confirm(), messageBox.alert(), v.v. -->
  <BaseMessageBox
    v-model="messageBoxState.visible"
    :type="messageBoxState.type"
    :title="messageBoxState.title"
    :message="messageBoxState.message"
    :buttons="messageBoxState.buttons"
    :width="messageBoxState.width"
    :close-on-backdrop="messageBoxState.closeOnBackdrop"
    @close="handleMessageBoxClose"
  />

  <!-- Global BaseToastContainer hiển thị toast ở giữa màn hình -->
  <BaseToastContainer />
</template>

<script setup>
import BaseMessageBox from '@/components/base/BaseMessageBox.vue'
import BaseToastContainer from '@/components/base/BaseToastContainer.vue'
import { messageBoxState, messageBox } from '@/services/messageBox'

const handleMessageBoxClose = (action) => {
  messageBox.close(action)
}
</script>

<style lang="scss">
// Global styles imported in main.js
</style>
