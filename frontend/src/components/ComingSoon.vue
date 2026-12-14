<script setup>
import AppIcon from './AppIcon.vue'
defineProps({ title: { type: String, default: 'This lesson is on its way' } })
</script>

<template>
  <div class="soon card">
    <div class="soon-icon"><AppIcon name="pencil" :size="22" /></div>
    <div>
      <h3>{{ title }}</h3>
      <p><slot>The outline is ready, and the full lesson will appear here as soon as it is written.</slot></p>
    </div>
  </div>
</template>

<style scoped>
.soon { display: flex; gap: 16px; padding: 22px; border-style: dashed; background: var(--surface); }
.soon-icon { flex: none; display: grid; place-items: center; width: 44px; height: 44px; border-radius: 12px; background: var(--brand-soft); color: var(--brand-text); }
h3 { font-size: 17px; margin-bottom: 4px; }
p { color: var(--text-2); font-size: 15px; }
</style>
