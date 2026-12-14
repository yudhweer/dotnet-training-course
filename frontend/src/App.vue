<script setup>
import { ref, watch } from 'vue'
import { useRoute } from 'vue-router'
import AppSidebar from './components/AppSidebar.vue'
import AppTopbar from './components/AppTopbar.vue'
import { courseState, initCourse, courseForRoute, setCurrentCourse } from './stores/course'
import { loadUser } from './stores/auth'

const route = useRoute()
const menuOpen = ref(false)
watch(() => route.fullPath, () => (menuOpen.value = false))

initCourse()
loadUser()

// The sidebar shows the course of the page you're on. Set it before the page itself renders.
watch(
  () => [route.fullPath, courseState.ready],
  () => courseState.ready && setCurrentCourse(courseForRoute(route)),
  { immediate: true, flush: 'sync' },
)

// The browser tab shows the course you're in ("SQL Server: Zero to Advanced"), or the site's name on the course list.
watch(
  () => [route.name, courseState.course?.title],
  () => {
    if (!courseState.ready) return
    document.title = route.name === 'home' || !courseState.course ? 'Learn to code, one small step at a time' : courseState.course.title
  },
  { immediate: true },
)
</script>

<template>
  <div v-if="courseState.error" class="boot">
    <h2>Could not load the course</h2>
    <p>{{ courseState.error }}</p>
  </div>
  <div v-else-if="!courseState.ready" class="boot">Loading course…</div>
  <div v-else class="layout" :class="{ 'menu-open': menuOpen }">
    <AppSidebar />
    <div class="scrim" @click="menuOpen = false" />
    <div class="main">
      <AppTopbar @toggle-menu="menuOpen = !menuOpen" />
      <main>
        <RouterView v-slot="{ Component }">
          <Transition name="fade" mode="out-in">
            <component :is="Component" :key="route.path" />
          </Transition>
        </RouterView>
      </main>
    </div>
  </div>
</template>

<style>
.boot { display: grid; place-items: center; align-content: center; gap: 8px; min-height: 100vh; color: var(--text-2); }
.main { margin-left: var(--sidebar-w); min-height: 100vh; }
.scrim { display: none; }

.fade-enter-active, .fade-leave-active { transition: opacity 0.14s ease; }
.fade-enter-from, .fade-leave-to { opacity: 0; }

@media (max-width: 1023px) {
  .main { margin-left: 0; }
  .layout .sidebar { transform: translateX(-100%); transition: transform 0.25s ease; box-shadow: var(--shadow-lg); }
  .layout.menu-open .sidebar { transform: none; }
  .layout.menu-open .scrim { display: block; position: fixed; inset: 0; z-index: 35; background: rgba(10, 8, 20, 0.45); }
}
</style>
