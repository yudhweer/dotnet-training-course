<script setup>
// The course picker at the top of the sidebar: a button showing the course you are in, which opens a
// list of every course (grouped by track when the catalog has tracks), with your progress in each.
import { computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue'
import { useRouter } from 'vue-router'
import AppIcon from './AppIcon.vue'
import { courseState, courseLogo, logoSize } from '@/stores/course'
import { progressOf } from '@/stores/progress'

const router = useRouter()
const open = ref(false)
const active = ref(0)
const root = ref(null)
const button = ref(null)
const list = ref(null)
const listId = 'course-menu-list'

const course = computed(() => courseState.course)
const courses = computed(() => courseState.courses)

// Rows to draw: a heading whenever the track changes, then the course.
const rows = computed(() => {
  const out = []
  let track
  courses.value.forEach((c, index) => {
    if (c.track && c.track !== track) out.push({ heading: c.track, key: `h-${c.track}` })
    track = c.track
    out.push({ course: c, index, key: c.slug, progress: progressOf(c).percent })
  })
  return out
})

async function show() {
  active.value = Math.max(0, courses.value.findIndex((c) => c.slug === course.value?.slug))
  open.value = true
  await nextTick()
  list.value?.focus()
  scrollToActive()
}

function hide(focusButton = true) {
  open.value = false
  if (focusButton) button.value?.focus()
}

function choose(c) {
  hide()
  if (c.slug !== course.value?.slug) router.push(`/courses/${c.slug}`)
}

function scrollToActive() {
  nextTick(() => list.value?.querySelector(`[data-index="${active.value}"]`)?.scrollIntoView({ block: 'nearest' }))
}

function onButtonKey(e) {
  if (['ArrowDown', 'ArrowUp', 'Enter', ' '].includes(e.key)) {
    e.preventDefault()
    show()
  }
}

function onListKey(e) {
  const last = courses.value.length - 1
  const moves = { ArrowDown: active.value + 1, ArrowUp: active.value - 1, Home: 0, End: last }
  if (e.key in moves) {
    e.preventDefault()
    active.value = Math.min(last, Math.max(0, moves[e.key]))
    scrollToActive()
  } else if (e.key === 'Enter' || e.key === ' ') {
    e.preventDefault()
    choose(courses.value[active.value])
  } else if (e.key === 'Escape') {
    e.preventDefault()
    hide()
  } else if (e.key === 'Tab') {
    hide(false)
  }
}

function onOutside(e) {
  if (open.value && !root.value?.contains(e.target)) hide(false)
}
onMounted(() => document.addEventListener('pointerdown', onOutside))
onBeforeUnmount(() => document.removeEventListener('pointerdown', onOutside))
</script>

<template>
  <div ref="root" class="course-menu">
    <button
      ref="button"
      type="button"
      class="current"
      aria-haspopup="listbox"
      :aria-expanded="open"
      :aria-controls="listId"
      @click="open ? hide() : show()"
      @keydown="onButtonKey"
    >
      <span class="mini-logo" :class="[course?.language, logoSize(course)]">{{ courseLogo(course) }}</span>
      <span class="label">
        <small>Course</small>
        <strong>{{ course?.short }}</strong>
      </span>
      <AppIcon name="chevron-down" :size="16" class="chevron" :class="{ flipped: open }" />
    </button>

    <div v-if="open" class="popover">
      <ul
        :id="listId"
        ref="list"
        role="listbox"
        tabindex="-1"
        aria-label="Choose a course"
        :aria-activedescendant="`course-option-${active}`"
        @keydown="onListKey"
      >
        <template v-for="row in rows" :key="row.key">
          <li v-if="row.heading" class="heading" role="presentation">{{ row.heading }}</li>
          <li
            v-else
            :id="`course-option-${row.index}`"
            role="option"
            :data-index="row.index"
            :aria-selected="row.course.slug === course?.slug"
            :class="{ active: row.index === active, selected: row.course.slug === course?.slug }"
            @click="choose(row.course)"
            @mousemove="active = row.index"
          >
            <span class="mini-logo" :class="[row.course.language, logoSize(row.course)]">{{ courseLogo(row.course) }}</span>
            <span class="name">
              <strong>{{ row.course.short }}</strong>
              <small>{{ row.progress }}% done</small>
            </span>
            <AppIcon v-if="row.course.slug === course?.slug" name="check" :size="16" class="tick" />
          </li>
        </template>
      </ul>
      <RouterLink to="/" class="all" @click="hide(false)">
        <AppIcon name="layers" :size="15" /> See all courses
      </RouterLink>
    </div>
  </div>
</template>

<style scoped>
.course-menu { position: relative; margin: 0 16px 12px; }
.current {
  display: flex;
  align-items: center;
  gap: 10px;
  width: 100%;
  padding: 7px 10px;
  border: 1px solid var(--border);
  border-radius: 10px;
  background: var(--surface-2);
  color: var(--text);
  font: inherit;
  text-align: left;
  cursor: pointer;
  transition: border-color 0.15s, box-shadow 0.15s;
}
.current:hover { border-color: var(--border-strong); }
.current:focus-visible, .current[aria-expanded='true'] { outline: 0; border-color: var(--brand); box-shadow: 0 0 0 3px var(--brand-ring); }
.label { flex: 1; min-width: 0; display: flex; flex-direction: column; line-height: 1.2; }
.label small { font-size: 11px; color: var(--text-3); text-transform: uppercase; letter-spacing: 0.06em; font-weight: 600; }
.label strong { font-size: 14px; white-space: nowrap; overflow: hidden; text-overflow: ellipsis; }
.chevron { flex: none; color: var(--text-3); transition: transform 0.15s; }
.chevron.flipped { transform: rotate(180deg); }

.mini-logo {
  flex: none;
  display: grid;
  place-items: center;
  width: 28px;
  height: 28px;
  border-radius: 8px;
  background: linear-gradient(135deg, #512bd4, #7c4dff);
  color: #fff;
  font-family: var(--mono);
  font-weight: 800;
  font-size: 11.5px;
  letter-spacing: -0.03em;
}
.mini-logo.long { font-size: 9.5px; }
.mini-logo.xlong { font-size: 8px; letter-spacing: -0.05em; }
.mini-logo.sql { background: linear-gradient(135deg, #f29b4b, #d1561d); font-size: 9.5px; }

.popover {
  position: absolute;
  top: calc(100% + 6px);
  left: 0;
  right: 0;
  z-index: 20;
  display: grid;
  border: 1px solid var(--border);
  border-radius: 12px;
  background: var(--surface);
  box-shadow: 0 18px 40px -12px rgba(0, 0, 0, 0.28);
  overflow: hidden;
}
ul { list-style: none; max-height: min(60vh, 440px); overflow-y: auto; padding: 6px; outline: 0; }
li[role='option'] {
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 7px 8px;
  border-radius: 8px;
  cursor: pointer;
}
li.active { background: var(--surface-2); }
ul:focus-visible li.active { box-shadow: inset 0 0 0 2px var(--brand-ring); }
li.selected strong { color: var(--brand); }
.name { flex: 1; min-width: 0; display: flex; flex-direction: column; line-height: 1.25; }
.name strong { font-size: 13.5px; }
.name small { font-size: 11.5px; color: var(--text-3); }
.tick { flex: none; color: var(--brand); }
.heading {
  padding: 10px 8px 4px;
  font-size: 11px;
  font-weight: 700;
  text-transform: uppercase;
  letter-spacing: 0.06em;
  color: var(--text-3);
}
.heading:first-child { padding-top: 4px; }
.all {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  border-top: 1px solid var(--border);
  font-size: 13px;
  color: var(--text-2);
  text-decoration: none !important;
}
.all:hover { background: var(--surface-2); color: var(--text); }
</style>
