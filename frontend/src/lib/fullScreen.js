// Full screen for an editor panel: the panel covers the whole browser window, for more room to type.
// The page behind it stops scrolling. Esc goes back, unless the editor used it (to close its suggestions,
// say) or the terminal has the keyboard (a running program may want Esc).
import { ref, watch, onBeforeUnmount } from 'vue'

export function useFullScreen() {
  const full = ref(false)

  function onKey(e) {
    if (e.key === 'Escape' && !e.defaultPrevented && !e.target?.closest?.('.xterm')) full.value = false
  }

  function off() {
    document.documentElement.classList.remove('editor-full')
    window.removeEventListener('keydown', onKey)
  }

  watch(full, (on) => {
    if (!on) return off()
    document.documentElement.classList.add('editor-full')
    window.addEventListener('keydown', onKey)
  })
  onBeforeUnmount(off)

  return { full, toggle: () => (full.value = !full.value) }
}
