<script setup>
import AppIcon from '@/components/AppIcon.vue'
</script>

<template>
  <div class="page nf">
    <h1>Page not found</h1>
    <p class="muted">This page isn't in the course. It may have moved.</p>
    <RouterLink to="/" class="btn primary"><AppIcon name="home" :size="17" /> Back to the courses</RouterLink>
  </div>
</template>

<style scoped>
.nf { display: grid; justify-items: start; gap: 14px; padding-top: 80px; }
h1 { font-size: 32px; }
</style>
