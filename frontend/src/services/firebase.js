// ─────────────────────────────────────────────────────────────────────────────
// firebase.js: accounts on the public copy of the site, which has no course server.
//
// Learners sign in with their Google account, or with an email and password (Firebase Authentication), and their
// progress is kept in one Firestore document each: progress/{their sign-in id}. The rules in firestore.rules (at the repo root, pasted into
// Firebase console > Firestore > Rules) let each learner read and change only their own document.
//
// The Firebase library only downloads when accounts are used this way: with the course server running, the browser
// never fetches it.
// ─────────────────────────────────────────────────────────────────────────────

// The Firebase project: Firebase console > Project settings > Your apps > the web app. These values only say which
// project to talk to; they aren't secrets. Leave it null and the site works without accounts, as before.
export const firebaseConfig = {
  apiKey: 'AIzaSyAGDsEzYUDsIQhtS86iHYFA-Sn_iwpYzRw',
  authDomain: 'dotnet-training-course.firebaseapp.com',
  projectId: 'dotnet-training-course',
  storageBucket: 'dotnet-training-course.firebasestorage.app',
  messagingSenderId: '624059071855',
  appId: '1:624059071855:web:d556c3f66e6edd13b9bc9a',
}

export const cloudAccounts = firebaseConfig !== null

let loading = null
let ready = null // the same as what `loading` gives, once it has arrived

function load() {
  loading ??= Promise.all([import('firebase/app'), import('firebase/auth'), import('firebase/firestore/lite')]).then(
    ([{ initializeApp }, authLib, store]) => {
      const app = initializeApp(firebaseConfig)
      return (ready = { auth: authLib.getAuth(app), authLib, db: store.getFirestore(app), store })
    },
  )
  return loading
}

const toUser = (u) => ({ id: u.uid, name: u.displayName || u.email || 'Learner', email: u.email ?? '', role: 'learner' })

/** The Google account already signed in on this browser (Firebase remembers it), or null. */
export async function currentCloudUser() {
  const { auth } = await load()
  await auth.authStateReady()
  return auth.currentUser ? toUser(auth.currentUser) : null
}

/** Opens Google's sign-in window. Returns the user, or null if they closed the window. */
export async function signInWithGoogle() {
  // Browsers only open a window straight after a click: if the library has already arrived (it starts downloading
  // when the site opens), don't wait for anything first.
  const { auth, authLib } = ready ?? (await load())
  const google = new authLib.GoogleAuthProvider()
  google.setCustomParameters({ prompt: 'select_account' }) // lets people on a shared computer pick their own account
  try {
    return toUser((await authLib.signInWithPopup(auth, google)).user)
  } catch (err) {
    if (['auth/popup-closed-by-user', 'auth/cancelled-popup-request', 'auth/user-cancelled'].includes(err?.code)) return null
    throw new Error(signInProblem(err))
  }
}

export async function signInWithEmail(email, password) {
  const { auth, authLib } = await load()
  try {
    return toUser((await authLib.signInWithEmailAndPassword(auth, email.trim(), password)).user)
  } catch (err) {
    throw new Error(signInProblem(err))
  }
}

export async function createEmailAccount(name, email, password) {
  const { auth, authLib } = await load()
  try {
    const { user } = await authLib.createUserWithEmailAndPassword(auth, email.trim(), password)
    await authLib.updateProfile(user, { displayName: name.trim() })
    return { ...toUser(user), name: name.trim() || toUser(user).name }
  } catch (err) {
    throw new Error(signInProblem(err))
  }
}

/** Emails a link for choosing a new password. Firebase doesn't say whether the email has an account (so nobody can
 *  find out who has one), so this succeeds either way. */
export async function sendPasswordReset(email) {
  const { auth, authLib } = await load()
  try {
    await authLib.sendPasswordResetEmail(auth, email.trim())
  } catch (err) {
    throw new Error(signInProblem(err))
  }
}

function signInProblem(err) {
  switch (err?.code) {
    // Email and password. Firebase gives the same answer for "no such account" and "wrong password", so nobody can
    // find out who has an account.
    case 'auth/invalid-credential':
    case 'auth/invalid-login-credentials':
    case 'auth/user-not-found':
    case 'auth/wrong-password':
      return "That email and password don't match an account. Check them, or create an account."
    case 'auth/email-already-in-use':
      return "There's already an account with this email. Sign in instead (with Google, if that's how you made it)."
    case 'auth/account-exists-with-different-credential':
      return "There's already an account with this email that uses a password. Sign in with your email and password."
    case 'auth/weak-password':
    case 'auth/password-does-not-meet-requirements':
      return 'Choose a longer password: at least 8 characters.'
    case 'auth/invalid-email':
    case 'auth/missing-email':
      return 'Please enter a valid email address.'
    case 'auth/missing-password':
      return 'Please enter your password.'
    case 'auth/user-disabled':
      return 'This account has been turned off. Please ask your trainer.'
    case 'auth/too-many-requests':
      return 'Too many tries. Please wait a few minutes, then try again.'
    // Google's window
    case 'auth/popup-blocked':
      return 'Your browser blocked the Google sign-in window. Allow pop-ups for this site, then try again.'
    case 'auth/network-request-failed':
      return "Couldn't reach Google. Check your internet connection and try again."
    case 'auth/unauthorized-domain':
      return "Sign-in isn't set up for this web address yet (Firebase console > Authentication > Settings > Authorized domains)."
    case 'auth/operation-not-allowed':
      return "This way of signing in isn't turned on yet (Firebase console > Authentication > Sign-in method)."
    default:
      return `Signing in didn't work (${err?.code ?? err?.message ?? 'unknown problem'}). Please try again.`
  }
}

export async function signOutOfFirebase() {
  const { auth, authLib } = await load()
  await authLib.signOut(auth)
}

const better = (a, b) => !b || a.correct / a.total > b.correct / b.total

/**
 * Where a signed-in learner's progress is saved: their Firestore document. The same shape as the course server's
 * version in stores/progress.js: merge() once after signing in, then one call for each change.
 */
export function cloudProgress(uid) {
  const { db, store } = ready
  const docRef = store.doc(db, 'progress', uid)
  const save = (fields) => store.setDoc(docRef, { ...fields, updatedAt: store.serverTimestamp() }, { merge: true })

  return {
    /** Adds this browser's progress to the account (like the server: every lesson, the best quiz scores, and the
     *  account's last lesson unless it has none), and returns the result. */
    async merge(local) {
      const snap = await store.getDoc(docRef)
      const saved = snap.exists() ? snap.data() : {}
      const done = [...new Set([...(saved.done ?? []), ...local.done])]
      const quizzes = { ...(saved.quizzes ?? {}) }
      for (const [slug, score] of Object.entries(local.quizzes)) if (score && better(score, quizzes[slug])) quizzes[slug] = score
      const lastLesson = saved.lastLesson ?? local.lastLesson ?? null
      await store.setDoc(docRef, { done, quizzes, lastLesson, updatedAt: store.serverTimestamp() })
      return { done, quizzes, lastLesson }
    },
    lesson: (id, isDone) => save({ done: isDone ? store.arrayUnion(id) : store.arrayRemove(id) }),
    quiz: (slug, score) => save({ quizzes: { [slug]: score } }),
    last: (path) => save({ lastLesson: path }),
    // Like the server: lessons and quiz scores go, the last lesson stays.
    reset: () => store.setDoc(docRef, { done: [], quizzes: {}, updatedAt: store.serverTimestamp() }, { mergeFields: ['done', 'quizzes', 'updatedAt'] }),
  }
}
