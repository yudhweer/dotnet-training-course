import { ref } from 'vue'

const KEY = 'course:theme'
export const isDark = ref(document.documentElement.classList.contains('dark'))

export function toggleTheme() {
  isDark.value = !isDark.value
  document.documentElement.classList.toggle('dark', isDark.value)
  localStorage.setItem(KEY, isDark.value ? 'dark' : 'light')
}
