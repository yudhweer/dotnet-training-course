// Who is signed in. Accounts live on the course server (the .NET backend), so they
// only work while it's running. The first account ever created is the admin (the trainer).
import { reactive, computed } from 'vue'
import { api, checkBackend } from '@/services/api'
import { connectAccount, disconnectAccount } from './progress'

export const auth = reactive({ user: null, ready: false })

export const isAdmin = computed(() => auth.user?.role === 'admin')

/** At start-up: are we already signed in (the browser keeps a sign-in cookie for 30 days)? */
export async function loadUser() {
  try {
    if (await checkBackend()) {
      auth.user = (await api('/api/auth/me')).user ?? null
      if (auth.user) await connectAccount()
    }
  } catch {
    auth.user = null
  }
  auth.ready = true
}

export async function signIn(email, password) {
  auth.user = (await api('/api/auth/login', { method: 'POST', body: { email, password } })).user
  await connectAccount()
}

export async function createAccount(name, email, password) {
  auth.user = (await api('/api/auth/register', { method: 'POST', body: { name, email, password } })).user
  await connectAccount()
}

export async function signOut() {
  await api('/api/auth/logout', { method: 'POST' }).catch(() => {})
  auth.user = null
  disconnectAccount()
}
