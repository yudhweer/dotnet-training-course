<script setup>
// Collapsible "How do I run this on my own computer?" help, shown under code examples.
import { computed } from 'vue'
import AppIcon from './AppIcon.vue'
import CodeBlock from './CodeBlock.vue'
import { kitPackages } from '@/lib/courseKit'

// NuGet packages the example needs, like ["AutoMapper@17.0.0"] (Module 24).
const props = defineProps({
  packages: { type: Array, default: null },
  downloadable: { type: Boolean, default: false }, // the code above has a Download button
  kit: { type: Object, default: null }, // the course's libraries and shared files (see lib/courseKit.js)
})

const allPackages = computed(() => kitPackages(props.kit, props.packages))
const sharedFiles = computed(() => props.kit?.files ?? [])
// A web course's example: an ASP.NET Core app that waits for requests.
// selfHosted: an app that starts itself, talks to itself and stops (no requests to send).
const selfHosted = computed(() => props.kit?.web === true && props.kit?.selfHosted === true)
const web = computed(() => props.kit?.web === true && !selfHosted.value)

// Each command with its comment; the comments line up after the longest command.
const commands = computed(() => {
  const rows = [
    web.value || selfHosted.value
      ? ['dotnet new web -o Practice', 'make a new, empty web app in a folder called Practice']
      : ['dotnet new console -o Practice', 'make a new console app in a folder called Practice'],
    ['cd Practice', 'go into that folder'],
    ...allPackages.value.map((spec) => {
      const [name, version] = spec.split('@')
      return [`dotnet add package ${name}${version ? ` --version ${version}` : ''}`, 'add the library']
    }),
    ['code .', 'open it in VS Code'],
    web.value
      ? ['dotnet run --urls http://localhost:5000', 'start the app at the address requests.http uses']
      : ['dotnet run', 'build and run the program'],
  ]
  const width = Math.max(...rows.map(([cmd]) => cmd.length)) + 3
  return rows.map(([cmd, note]) => `${cmd.padEnd(width)}# ${note}`)
})
</script>

<template>
  <details class="tip">
    <summary>
      <AppIcon name="terminal" :size="16" />
      How do I run this on my own computer?
      <AppIcon name="chevron-down" :size="16" class="chev" />
    </summary>
    <div class="tip-body">
      <p v-if="downloadable && web" class="quick">
        <strong>Quickest way:</strong> click <strong>Download</strong> on the code, unzip it, open the folder in VS Code
        (<strong>File → Open Folder</strong>), and type <code>dotnet run</code> in the terminal. Then open
        <code>requests.http</code> and click <strong>Send Request</strong> above each request (VS Code needs the free
        <strong>REST Client</strong> extension; Visual Studio 2022 has this built in).
      </p>
      <p v-else-if="downloadable" class="quick">
        <strong>Quickest way:</strong> click <strong>Download</strong> on the code, unzip it, open the folder in VS Code
        (<strong>File → Open Folder</strong>), and type <code>dotnet run</code> in the terminal.
      </p>
      <p v-if="downloadable" class="or">Or set it up yourself:</p>
      <ol>
        <li>Open a terminal (in VS Code: <strong>Terminal → New Terminal</strong>).</li>
        <li v-if="allPackages.length">Run every command below except the last one. They create a project, add the NuGet {{ allPackages.length > 1 ? 'packages' : 'package' }} this example needs, and open it in VS Code.</li>
        <li v-else>Run the first three commands below. They create a project and open it in VS Code.</li>
        <li>Open <code>Program.cs</code>, delete what is there, and paste the code you copied.</li>
        <li v-for="f in sharedFiles" :key="f">Make a new file called <code>{{ f }}</code> next to <code>Program.cs</code>, and paste in the code from the <strong>{{ f }}</strong> tab above. The example uses its classes.</li>
        <template v-if="web">
          <li v-if="kit?.appsettings">Replace what is in <code>appsettings.json</code> with the <strong>appsettings.json</strong> tab above.</li>
          <li v-if="kit?.requests">Make a new file called <code>requests.http</code> and paste in the <strong>requests.http</strong> tab above.</li>
          <li>Run the last command. The app starts and waits for requests: leave it running.</li>
          <li>In <code>requests.http</code>, click <strong>Send Request</strong> above each request to see its response (VS Code needs the free <strong>REST Client</strong> extension; Visual Studio 2022 has it built in). Press <strong>Ctrl+C</strong> in the terminal to stop the app.</li>
        </template>
        <li v-else>Run <code>dotnet run</code>. The output appears in the terminal.</li>
      </ol>
      <CodeBlock :code="commands" lang="shellscript" filename="Terminal" :line-numbers="false" />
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
.tip-body { padding: 0 14px 14px; display: grid; gap: 12px; }
.quick { font-size: 14.5px; color: var(--text-2); }
.or { font-size: 14px; color: var(--text-3); margin-bottom: -6px; }
ol { padding-left: 20px; font-size: 14.5px; color: var(--text-2); display: grid; gap: 4px; }
</style>
