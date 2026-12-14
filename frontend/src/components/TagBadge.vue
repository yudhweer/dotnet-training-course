<script setup>
// Labels for special topics, as marked in the syllabus.
const props = defineProps({ tag: { type: String, required: true } })
const tags = {
  added: { label: 'Added', title: 'Not in the original course, but important today', cls: 'brand' },
  older: { label: 'Older .NET Framework', title: 'Belongs to the old Windows-only .NET Framework', cls: 'older' },
  interview: { label: 'Interview favourite', title: 'Often asked in job interviews', cls: 'interview' },
  legacy: { label: 'Older way', title: 'An older way of doing this that you will still meet in existing projects', cls: 'older' },
}
const t = tags[props.tag] ?? { label: props.tag, title: '', cls: '' }
</script>

<template>
  <span class="badge" :class="t.cls" :title="t.title">{{ t.label }}</span>
</template>

<style scoped>
.older { background: var(--surface-2); color: var(--text-3); border-style: dashed; }
.interview { background: var(--analogy-soft); color: var(--analogy); border-color: transparent; }
</style>
