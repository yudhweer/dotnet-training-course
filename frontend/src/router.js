import { createRouter, createWebHistory } from 'vue-router'

const routes = [
  { path: '/', name: 'home', component: () => import('./pages/CatalogPage.vue') },
  { path: '/courses/:course', name: 'course', component: () => import('./pages/HomePage.vue') },
  { path: '/playground/:lang(sql)?', name: 'playground', component: () => import('./pages/PlaygroundPage.vue') },
  { path: '/account', name: 'account', component: () => import('./pages/AccountPage.vue') },
  { path: '/admin', name: 'admin', component: () => import('./pages/AdminPage.vue') },
  { path: '/admin/modules/:module', name: 'admin-module', component: () => import('./pages/AdminModulePage.vue') },
  { path: '/learn/:module', name: 'module', component: () => import('./pages/ModulePage.vue') },
  { path: '/learn/:module/practice', name: 'practice', component: () => import('./pages/PracticePage.vue') },
  { path: '/learn/:module/self-check', name: 'self-check', component: () => import('./pages/SelfCheckPage.vue') },
  { path: '/learn/:module/quiz', name: 'quiz', component: () => import('./pages/QuizPage.vue') },
  { path: '/learn/:module/:topic', name: 'topic', component: () => import('./pages/TopicPage.vue') },
  { path: '/finish/:part', name: 'finish', component: () => import('./pages/FinishPage.vue') },
  { path: '/:pathMatch(.*)*', name: 'not-found', component: () => import('./pages/NotFoundPage.vue') },
]

export default createRouter({
  history: createWebHistory(import.meta.env.BASE_URL), // "/" here, "/dotnet-training-course/" on GitHub Pages
  routes,
  scrollBehavior: (to, from, saved) => saved ?? { top: 0 },
})
