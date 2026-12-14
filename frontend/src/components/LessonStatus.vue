<script setup>
// The little circle next to each lesson in the sidebar: empty, current, or done.
import AppIcon from './AppIcon.vue'
defineProps({ done: Boolean, kind: { type: String, default: 'topic' } })
</script>

<template>
  <span class="status" :class="[kind, { done }]">
    <AppIcon v-if="done" name="check" :size="11" :stroke-width="3.5" />
    <AppIcon v-else-if="kind === 'practice'" name="wrench" :size="11" :stroke-width="2.5" />
    <AppIcon v-else-if="kind === 'self-check'" name="help" :size="12" :stroke-width="2.5" />
    <AppIcon v-else-if="kind === 'quiz'" name="list-check" :size="11" :stroke-width="2.5" />
  </span>
</template>

<style scoped>
.status {
  flex: none;
  display: grid;
  place-items: center;
  width: 18px;
  height: 18px;
  border-radius: 50%;
  border: 1.5px solid var(--border-strong);
  color: var(--text-3);
  background: var(--surface);
  transition: background 0.2s, border-color 0.2s;
}
.status:not(.topic) { border-style: dashed; }
.status.done { background: var(--done); border-color: var(--done); color: #fff; }
html.dark .status.done { color: #0d0c12; }
</style>
