<script setup>
// Renders one topic in the course's fixed four-part format:
// What it is → Real-life comparison → Tiny example → Why it matters
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import CodeBlock from './CodeBlock.vue'
import BrowserScreen from './BrowserScreen.vue'
import SqlBlock from './SqlBlock.vue'
import SqlRunTip from './SqlRunTip.vue'
import { courseState } from '@/stores/course'
import RunLocallyTip from './RunLocallyTip.vue'
import { inline, paragraphs } from '@/lib/format'
import { toProjectName } from '@/lib/project'
import { courseKit } from '@/lib/courseKit'
import { defaultTab } from '@/lib/languages'

const props = defineProps({
  topic: { type: Object, required: true },
  showRunTip: { type: Boolean, default: true },
})

// Examples are in the course's language unless the topic says otherwise (lang).
const lang = computed(() => props.topic.lang ?? courseState.course?.language ?? 'csharp')
// A whole C# program (not a piece of one) can be edited and downloaded as a project.
const isProgram = computed(() => lang.value === 'csharp' && !props.topic.fragment)
// The course's libraries and shared files (like Shop.cs) that C# examples are built with.
// A web course's example also brings its requests.http and appsettings.json.
const kit = computed(() => (lang.value === 'csharp' ? courseKit(courseState.course, props.topic.shared, props.topic) : null))
</script>

<template>
  <div class="lesson">
    <section class="part">
      <h2 class="part-title what"><AppIcon name="book" :size="16" /> What it is</h2>
      <div class="prose">
        <p v-for="(p, i) in paragraphs(topic.what)" :key="i" v-html="inline(p)" />
      </div>
    </section>

    <section v-if="topic.analogy" class="callout analogy">
      <div class="callout-icon"><AppIcon name="lightbulb" :size="20" /></div>
      <div>
        <h2 class="callout-title">Real-life comparison</h2>
        <p v-html="inline(topic.analogy)" />
      </div>
    </section>

    <section v-if="topic.code || topic.steps" class="part">
      <h2 class="part-title code"><AppIcon name="code" :size="16" /> Tiny example</h2>
      <SqlBlock
        v-if="lang === 'sql'"
        :code="topic.code ?? null"
        :steps="topic.steps ?? null"
        :output="topic.output ?? null"
        :editable="!topic.fragment"
        :runnable="!topic.fragment"
        :filename="topic.filename ?? 'query.sql'"
      />
      <CodeBlock
        v-else
        :code="topic.code"
        :lang="lang"
        :output="topic.output ?? null"
        :args="topic.args ?? null"
        :any-order="!!topic.anyOrder"
        :filename="topic.filename ?? defaultTab(lang)"
        :editable="isProgram"
        :downloadable="isProgram"
        :runnable="isProgram"
        :fragment="!!topic.fragment"
        :run-command="topic.runCommand ?? null"
        :project-name="toProjectName(topic.slug)"
        :packages="topic.packages ?? null"
        :kit="kit"
      />
      <BrowserScreen v-if="topic.screen" :screen="topic.screen" />
      <p v-if="topic.codeNote" class="code-note" v-html="inline(topic.codeNote)" />
      <RunLocallyTip v-if="showRunTip && lang === 'csharp'" :packages="topic.packages ?? null" :kit="kit" :downloadable="isProgram" />
      <SqlRunTip v-if="showRunTip && lang === 'sql'" :steps="!!topic.steps" />
    </section>

    <section v-if="topic.why" class="callout why">
      <div class="callout-icon"><AppIcon name="target" :size="20" /></div>
      <div>
        <h2 class="callout-title">Why it matters</h2>
        <p v-html="inline(topic.why)" />
      </div>
    </section>
  </div>
</template>

<style scoped>
.lesson { display: grid; gap: 28px; }
.part { display: grid; gap: 12px; }
.part-title {
  display: flex;
  align-items: center;
  gap: 8px;
  font-size: 13px;
  font-weight: 700;
  letter-spacing: 0.06em;
  text-transform: uppercase;
  color: var(--brand-text);
}
.part-title.code { color: var(--text-2); }

.callout {
  display: flex;
  gap: 14px;
  padding: 18px 20px;
  border-radius: var(--radius);
  border: 1px solid;
  font-size: 16.5px;
  line-height: 1.65;
}
.callout-icon { flex: none; display: grid; place-items: center; width: 38px; height: 38px; border-radius: 10px; }
.callout-title { font-size: 13px; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; margin: 2px 0 4px; }
.analogy { background: var(--analogy-soft); border-color: var(--analogy-border); }
.analogy .callout-icon { background: color-mix(in srgb, var(--analogy) 16%, transparent); color: var(--analogy); }
.analogy .callout-title { color: var(--analogy); }
.why { background: var(--why-soft); border-color: var(--why-border); }
.why .callout-icon { background: color-mix(in srgb, var(--why) 16%, transparent); color: var(--why); }
.why .callout-title { color: var(--why); }

.code-note { font-size: 14.5px; color: var(--text-2); }
</style>
