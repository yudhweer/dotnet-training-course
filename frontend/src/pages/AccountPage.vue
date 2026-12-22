<script setup>
// Sign in, create an account, or see your account. Accounts are kept by the course server, or on the public copy of the
// site by Firebase (sign in with Google, or with an email and password), so your progress follows you to any browser.
import { ref, computed } from 'vue'
import { useRouter, useRoute } from 'vue-router'
import AppIcon from '@/components/AppIcon.vue'
import { backend } from '@/services/api'
import { auth, isAdmin, signIn, createAccount, signInGoogle, resetPassword, signOut } from '@/stores/auth'
import { progressOf } from '@/stores/progress'
import { courseState } from '@/stores/course'

const router = useRouter()
const route = useRoute()

const mode = ref('signin') // signin | create
const name = ref('')
const email = ref('')
const password = ref('')
const error = ref('')
const info = ref('') // e.g. "a link to choose a new password is on its way"
const busy = ref('') // what's under way: form, google or reset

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
  info.value = ''
  busy.value = 'form'
  try {
    if (mode.value === 'signin') await signIn(email.value, password.value)
    else await createAccount(name.value, email.value, password.value)
    password.value = ''
    goNext()
  } catch (err) {
    error.value = err.message
  } finally {
    busy.value = ''
  }
}

async function google() {
  error.value = ''
  info.value = ''
  busy.value = 'google'
  try {
    if (await signInGoogle()) goNext()
  } catch (err) {
    error.value = err.message
  } finally {
    busy.value = ''
  }
}

// Firebase only: emails a link for choosing a new password to the address in the Email box.
async function forgot() {
  error.value = ''
  info.value = ''
  const address = email.value.trim()
  if (!address) {
    error.value = 'Type your email address above first, then click "Forgot your password?" again.'
    return
  }
  busy.value = 'reset'
  try {
    await resetPassword(address)
    info.value = `If there's an account for ${address}, an email with a link to choose a new password is on its way. Check your spam folder too.`
  } catch (err) {
    error.value = err.message
  } finally {
    busy.value = ''
  }
}

// After signing in, go back to the page that sent you here (?next=/admin), if any.
function goNext() {
  const next = typeof route.query.next === 'string' && route.query.next.startsWith('/') ? route.query.next : null
  if (next) router.push(next)
}

function switchTo(m) {
  mode.value = m
  error.value = ''
  info.value = ''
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
      <p v-if="!auth.user && auth.mode === 'firebase'" class="lead">
        Sign in with Google or with your email, and your progress and quiz scores are saved online, so you can carry on
        from any browser or device. Without signing in, they're kept in this browser only.
      </p>
      <p v-else-if="!auth.user && !backend.staticSite" class="lead">
        With an account, your progress and quiz scores are saved on the course server, so you can carry on from any
        browser. Without one, they're kept in this browser only.
      </p>
    </header>

    <!-- Signed in -->
    <section v-if="auth.user" class="card me">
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
      <p class="muted small">
        {{ auth.mode === 'firebase' ? 'Your progress is saved to your account: sign in the same way in any browser to carry on.' : 'Your progress is saved to your account.' }}
      </p>
      <div class="buttons">
        <RouterLink v-if="isAdmin" to="/admin" class="btn primary"><AppIcon name="shield" :size="16" /> Open the admin screen</RouterLink>
        <RouterLink to="/" class="btn"><AppIcon name="book" :size="16" /> Back to the courses</RouterLink>
        <button class="btn ghost" @click="leave"><AppIcon name="log-out" :size="16" /> Sign out</button>
      </div>
      <p class="muted small">Signing out also clears this browser's copy of your progress, so the next person on this computer starts fresh.</p>
    </section>

    <!-- The public copy of the site, with no Firebase project set up: no accounts at all -->
    <div v-else-if="auth.ready && backend.staticSite && !auth.mode" class="card notice">
      <AppIcon name="info" :size="20" />
      <div>
        <strong>This site has no accounts.</strong>
        <p>Your progress and quiz scores are saved in this browser, so keep using the same one.</p>
      </div>
    </div>

    <!-- No backend (and no Firebase project): accounts can't work -->
    <div v-else-if="auth.ready && !auth.mode" class="card notice">
      <AppIcon name="info" :size="20" />
      <div>
        <strong>Accounts need the course server.</strong>
        <p>Start it in a terminal, then reload this page:</p>
        <pre><code>cd backend
dotnet run</code></pre>
        <p class="muted">Until then, everything else works, and your progress is saved in this browser.</p>
      </div>
    </div>

    <!-- Sign in / create account: on the course server, or through Firebase (which also offers Google) -->
    <section v-else-if="auth.ready" class="card form-card">
      <template v-if="auth.mode === 'firebase'">
        <button class="btn lg google" type="button" :disabled="!!busy" @click="google">
          <svg width="20" height="20" viewBox="0 0 48 48" aria-hidden="true">
            <path fill="#EA4335" d="M24 9.5c3.54 0 6.71 1.22 9.21 3.6l6.85-6.85C35.9 2.38 30.47 0 24 0 14.62 0 6.51 5.38 2.56 13.22l7.98 6.19C12.43 13.72 17.74 9.5 24 9.5z" />
            <path fill="#4285F4" d="M46.98 24.55c0-1.57-.15-3.09-.38-4.55H24v9.02h12.94c-.58 2.96-2.26 5.48-4.78 7.18l7.73 6c4.51-4.18 7.09-10.36 7.09-17.65z" />
            <path fill="#FBBC05" d="M10.53 28.59c-.48-1.45-.76-2.99-.76-4.59s.27-3.14.76-4.59l-7.98-6.19C.92 16.46 0 20.12 0 24c0 3.88.92 7.54 2.56 10.78l7.97-6.19z" />
            <path fill="#34A853" d="M24 48c6.48 0 11.93-2.13 15.89-5.81l-7.73-6c-2.15 1.45-4.92 2.3-8.16 2.3-6.26 0-11.57-4.22-13.47-9.91l-7.98 6.19C6.51 42.62 14.62 48 24 48z" />
          </svg>
          {{ busy === 'google' ? 'One moment…' : 'Sign in with Google' }}
        </button>
        <div class="or">or use your email</div>
      </template>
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
        <button v-if="auth.mode === 'firebase' && mode === 'signin'" type="button" class="link-btn" :disabled="!!busy" @click="forgot">
          {{ busy === 'reset' ? 'Sending…' : 'Forgot your password?' }}
        </button>
        <p v-if="error" class="error" role="alert"><AppIcon name="info" :size="15" /> {{ error }}</p>
        <p v-if="info" class="ok" role="status"><AppIcon name="check-circle" :size="15" /> {{ info }}</p>
        <button class="btn primary lg" type="submit" :disabled="!!busy">
          {{ busy === 'form' ? 'One moment…' : mode === 'signin' ? 'Sign in' : 'Create account' }}
        </button>
      </form>
      <p v-if="mode === 'create'" class="muted small">
        Anything you've already done in this browser is added to your new account.
        <template v-if="auth.mode === 'server'">Trainers: the very first account created on the course server becomes the admin.</template>
      </p>
      <p v-else-if="auth.mode === 'firebase'" class="muted small">
        Anything you've already done in this browser is added to your account. The site keeps your progress and quiz
        scores, and your name and email address for signing in.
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
.google { width: 100%; gap: 12px; }
.or { display: flex; align-items: center; gap: 12px; margin: 20px 0; color: var(--text-3); font-size: 13.5px; }
.or::before, .or::after { content: ''; flex: 1; height: 1px; background: var(--border); }
.link-btn { justify-self: start; margin-top: -6px; padding: 0; border: 0; background: none; color: var(--brand); font: inherit; font-size: 14px; font-weight: 600; cursor: pointer; }
.link-btn:hover:not(:disabled) { text-decoration: underline; }
.ok { display: flex; align-items: center; gap: 8px; margin: 0; padding: 10px 12px; border-radius: var(--radius-sm); background: var(--beginner-soft); color: var(--done); font-size: 14.5px; }
</style>
