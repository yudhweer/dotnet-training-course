// Who is signed in. Accounts come from one of two places:
// - the course server (the .NET backend), while it's running: email and password, and the first account ever
//   created is the admin (the trainer);
// - Firebase, on the public copy of the site (no course server): sign in with Google, or with an email and password
//   (see services/firebase.js).
// With neither, there are no accounts and progress stays in this browser.
import { reactive, computed } from 'vue'
import { api, checkBackend } from '@/services/api'
import {
  cloudAccounts,
  currentCloudUser,
  signInWithGoogle,
  signInWithEmail,
  createEmailAccount,
  sendPasswordReset,
  signOutOfFirebase,
  cloudProgress,
} from '@/services/firebase'
import { connectAccount, disconnectAccount, serverProgress } from './progress'

// mode: 'server', 'firebase', or null (no accounts here). ready: true once we know who's signed in.
export const auth = reactive({ user: null, ready: false, mode: null })

export const isAdmin = computed(() => auth.user?.role === 'admin')

/** At start-up: are we already signed in (the course server's cookie lasts 30 days; Firebase's sign-in until you sign out)? */
export async function loadUser() {
  try {
    if (await checkBackend()) {
      auth.mode = 'server'
      auth.user = (await api('/api/auth/me')).user ?? null
      if (auth.user) await connectAccount(serverProgress)
    } else if (cloudAccounts) {
      auth.mode = 'firebase'
      const user = await currentCloudUser()
      if (user) {
        await connectAccount(cloudProgress(user.id))
        auth.user = user
      }
    }
  } catch {
    auth.user = null // e.g. offline: the browser copy of the progress still works, and the next visit tries again
  }
  auth.ready = true
}

// After Firebase has signed someone in: bring in their progress. If that fails, sign them out again, so the page and
// Firebase agree that nobody is signed in.
async function connectFirebase(user) {
  try {
    await connectAccount(cloudProgress(user.id))
  } catch {
    await signOutOfFirebase().catch(() => {})
    throw new Error("You're signed in, but your progress couldn't be loaded. Check your connection and try again.")
  }
  auth.user = user
}

export async function signIn(email, password) {
  if (auth.mode === 'firebase') return connectFirebase(await signInWithEmail(email, password))
  auth.user = (await api('/api/auth/login', { method: 'POST', body: { email, password } })).user
  await connectAccount(serverProgress)
}

export async function createAccount(name, email, password) {
  if (auth.mode === 'firebase') return connectFirebase(await createEmailAccount(name, email, password))
  auth.user = (await api('/api/auth/register', { method: 'POST', body: { name, email, password } })).user
  await connectAccount(serverProgress)
}

/** Signs in with a Google account (Firebase only). Returns false if the learner closed Google's window. */
export async function signInGoogle() {
  const user = await signInWithGoogle()
  if (!user) return false
  await connectFirebase(user)
  return true
}

/** Emails a link for choosing a new password (Firebase only: the course server has no email). */
export const resetPassword = (email) => sendPasswordReset(email)

export async function signOut() {
  if (auth.mode === 'firebase') await signOutOfFirebase().catch(() => {})
  else await api('/api/auth/logout', { method: 'POST' }).catch(() => {})
  auth.user = null
  disconnectAccount()
}
