<script setup>
// Collapsible "How do I run this on my own computer?" help, shown under SQL examples.
import AppIcon from './AppIcon.vue'
import { courseState } from '@/stores/course'
import { downloadPracticeDatabase } from '@/lib/practiceDatabase'

defineProps({
  steps: { type: Boolean, default: false }, // the example uses two query windows
})
</script>

<template>
  <details class="tip">
    <summary>
      <AppIcon name="database" :size="16" />
      How do I run this on my own computer?
      <AppIcon name="chevron-down" :size="16" class="chev" />
    </summary>
    <div class="tip-body">
      <ol>
        <li>Open <strong>SQL Server Management Studio</strong> (SSMS) and connect to your SQL Server (Module 1 shows how).</li>
        <li>
          The first time only: <a href="#" @click.prevent="downloadPracticeDatabase(courseState.course.slug)">download the practice database script</a>,
          open it in SSMS and press <kbd>F5</kbd>. It creates <code>ShopDB</code>. Run it again whenever you want to start fresh.
        </li>
        <li>Click <strong>New Query</strong>, pick <code>ShopDB</code> in the database box on the toolbar, paste the SQL you copied, and press <kbd>F5</kbd> (Execute).</li>
        <li v-if="steps">
          This example needs <strong>two query windows</strong>, like two people using the database at once.
          Open a second one with <strong>New Query</strong> (also on ShopDB), then run each step in the window it names, in order.
          Select just that step's lines and press <kbd>F5</kbd>.
        </li>
      </ol>
      <p class="small">Your own database keeps every change you make. The Run button here always starts from a fresh copy.</p>
    </div>
  </details>
</template>

<style scoped>
.tip { margin-top: 12px; border-radius: var(--radius-sm); border: 1px dashed var(--border-strong); background: var(--surface); }
summary {
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 10px 14px;
  font-size: 14px;
  font-weight: 600;
  color: var(--text-2);
  cursor: pointer;
  list-style: none;
}
summary::-webkit-details-marker { display: none; }
summary:hover { color: var(--text); }
.chev { margin-left: auto; transition: transform 0.2s; }
.tip[open] .chev { transform: rotate(180deg); }
.tip-body { padding: 0 14px 14px; display: grid; gap: 10px; }
ol { padding-left: 20px; font-size: 14.5px; color: var(--text-2); display: grid; gap: 6px; }
.small { font-size: 13.5px; color: var(--text-3); }
a { color: var(--brand-text); font-weight: 600; }
</style>
