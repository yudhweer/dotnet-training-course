<script setup>
// Sign in, create an account, or see your account. Accounts are kept by the course server,
// so your progress follows you to any browser that uses the same server.
import { ref, computed } from 'vue'
import { useRouter, useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import { backend } from '@/services/api'
import { auth, isAdmin, signIn, createAccount, signOut } from '@/stores/auth'
import { progressOf } from '@/stores/progress'
import { courseState } from '@/stores/course'

const router = useRouter()
const route = useRoute()

const mode = ref('signin') // signin | create
const name = ref('')
const email = ref('')
const password = ref('')
const error = ref('')
const busy = ref(false)

const initials = computed(() =>
  (auth.user?.name ?? '')
    .split(/\s+/)
    .map((w) => w[0])
    .join('')
    .slice(0, 2)
    .toUpperCase(),
)

async function submit() {
  error.value = ''
  busy.value = true
  try {
    if (mode.value === 'signin') await signIn(email.value, password.value)
    else await createAccount(name.value, email.value, password.value)
    password.value = ''
    const next = typeof route.query.next === 'string' && route.query.next.startsWith('/') ? route.query.next : null
    if (next) router.push(next)
  } catch (err) {
    error.value = err.message
  } finally {
    busy.value = false
  }
}

function switchTo(m) {
  mode.value = m
  error.value = ''
}

async function leave() {
  await signOut()
}
</script>

<template>
  <article class="page">
    <header class="head">
      <div class="eyebrow"><AppIcon name="user" :size="15" /> Your account</div>
      <h1>{{ auth.user ? `Hi, ${auth.user.name}` : mode === 'signin' ? 'Sign in' : 'Create your account' }}</h1>
      <p v-if="!auth.user && !backend.staticSite" class="lead">
        With an account, your progress and quiz scores are saved on the course server, so you can carry on from any
        browser. Without one, they're kept in this browser only.
      </p>
    </header>

    <!-- The public copy of the site: no accounts at all -->
    <div v-if="backend.staticSite" class="card notice">
      <AppIcon name="info" :size="20" />
      <div>
        <strong>This site has no accounts.</strong>
        <p>Your progress and quiz scores are saved in this browser, so keep using the same one.</p>
      </div>
    </div>

    <!-- No backend: accounts can't work -->
    <div v-else-if="backend.checked && !backend.available" class="card notice">
      <AppIcon name="info" :size="20" />
      <div>
        <strong>Accounts need the course server.</strong>
        <p>Start it in a terminal, then reload this page:</p>
        <pre><code>cd backend
dotnet run</code></pre>
        <p class="muted">Until then, everything else works, and your progress is saved in this browser.</p>
      </div>
    </div>

    <!-- Signed in -->
    <section v-else-if="auth.user" class="card me">
      <div class="who">
        <span class="avatar">{{ initials }}</span>
        <div>
          <div class="name">{{ auth.user.name }} <span v-if="isAdmin" class="badge brand"><AppIcon name="shield" :size="12" /> Admin</span></div>
          <div class="muted">{{ auth.user.email }}</div>
        </div>
      </div>
      <p v-for="c in courseState.courses" :key="c.slug" class="stat">
        <AppIcon name="check-circle" :size="16" /> {{ c.short }}: {{ progressOf(c).completed }} of {{ progressOf(c).total }} lessons done ({{ progressOf(c).percent }}%)
      </p>
      <p class="muted small">Your progress is saved to your account.</p>
      <div class="buttons">
        <RouterLink v-if="isAdmin" to="/admin" class="btn primary"><AppIcon name="shield" :size="16" /> Open the admin screen</RouterLink>
        <RouterLink to="/" class="btn"><AppIcon name="book" :size="16" /> Back to the courses</RouterLink>
        <button class="btn ghost" @click="leave"><AppIcon name="log-out" :size="16" /> Sign out</button>
      </div>
      <p class="muted small">Signing out also clears this browser's copy of your progress, so the next person on this computer starts fresh.</p>
    </section>

    <!-- Sign in / create account -->
    <section v-else-if="auth.ready" class="card form-card">
      <div class="tabs" role="tablist">
        <button role="tab" :aria-selected="mode === 'signin'" :class="{ on: mode === 'signin' }" @click="switchTo('signin')">Sign in</button>
        <button role="tab" :aria-selected="mode === 'create'" :class="{ on: mode === 'create' }" @click="switchTo('create')">Create an account</button>
      </div>
      <form @submit.prevent="submit">
        <label v-if="mode === 'create'">
          Your name
          <input v-model="name" type="text" autocomplete="name" maxlength="60" required />
        </label>
        <label>
          Email
          <input v-model="email" type="email" autocomplete="email" maxlength="200" required />
        </label>
        <label>
          Password
          <input
            v-model="password"
            type="password"
            :autocomplete="mode === 'create' ? 'new-password' : 'current-password'"
            :minlength="mode === 'create' ? 8 : undefined"
            required
          />
          <span v-if="mode === 'create'" class="hint">At least 8 characters.</span>
        </label>
        <p v-if="error" class="error" role="alert"><AppIcon name="info" :size="15" /> {{ error }}</p>
        <button class="btn primary lg" type="submit" :disabled="busy">
          {{ busy ? 'One moment…' : mode === 'signin' ? 'Sign in' : 'Create account' }}
        </button>
      </form>
      <p v-if="mode === 'create'" class="muted small">
        Anything you've already done in this browser is added to your new account. Trainers: the very first account
        created on the course server becomes the admin.
      </p>
    </section>
  </article>
</template>

<style scoped>
.head { margin-bottom: 26px; }
h1 { font-family: var(--font-display); font-size: 34px; margin: 8px 0 10px; }
.lead { color: var(--text-2); font-size: 17px; line-height: 1.6; max-width: 640px; }
.card { padding: 24px; }
.notice { display: flex; gap: 14px; color: var(--text-2); }
.notice strong { color: var(--text); }
.notice p { margin: 6px 0; }
.notice pre { margin: 10px 0; padding: 12px 16px; border-radius: var(--radius-sm); background: var(--code-bg); color: #d4d4d4; font-family: var(--mono); font-size: 14px; }

.who { display: flex; align-items: center; gap: 14px; }
.avatar { display: grid; place-items: center; width: 52px; height: 52px; border-radius: 50%; background: var(--brand); color: #fff; font-weight: 700; font-size: 18px; }
.name { display: flex; align-items: center; gap: 8px; font-size: 19px; font-weight: 650; }
.badge { display: inline-flex; align-items: center; gap: 4px; }
.stat { display: flex; align-items: center; gap: 8px; margin: 20px 0; color: var(--text-2); }
.stat :deep(svg) { color: var(--done); }
.buttons { display: flex; flex-wrap: wrap; gap: 10px; margin-bottom: 16px; }
.small { font-size: 13.5px; }

.form-card { max-width: 480px; }
.tabs { display: flex; gap: 4px; padding: 4px; margin-bottom: 20px; border-radius: 10px; background: var(--surface-2); }
.tabs button { flex: 1; height: 36px; border: 0; border-radius: 7px; background: transparent; color: var(--text-2); font: inherit; font-weight: 600; cursor: pointer; }
.tabs button.on { background: var(--surface); color: var(--text); box-shadow: var(--shadow-sm); }
form { display: grid; gap: 16px; }
label { display: grid; gap: 6px; font-weight: 600; font-size: 14.5px; }
input {
  height: 42px;
  padding: 0 12px;
  border: 1px solid var(--border-strong);
  border-radius: var(--radius-sm);
  background: var(--surface);
  color: var(--text);
  font: inherit;
  font-weight: 400;
}
input:focus { outline: none; border-color: var(--brand); box-shadow: 0 0 0 3px var(--brand-ring); }
.hint { font-weight: 400; font-size: 13px; color: var(--text-3); }
.error { display: flex; align-items: center; gap: 8px; margin: 0; padding: 10px 12px; border-radius: var(--radius-sm); background: var(--advanced-soft); color: var(--advanced); font-size: 14.5px; }
.form-card .muted { margin: 16px 0 0; }
</style>
