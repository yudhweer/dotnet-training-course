import { fileURLToPath, URL } from 'node:url'
import { relative, isAbsolute, join } from 'node:path'
import { copyFileSync, existsSync } from 'node:fs'
import { defineConfig } from 'vite'
import vue from '@vitejs/plugin-vue'

// The course content (our "database" for now) lives in ../content at the repo root,
// so the future .NET backend can read the same files.
const contentDir = fileURLToPath(new URL('../content', import.meta.url))

// The content folder is outside this project, so Vite doesn't notice when a new
// module file is added. This watches it and restarts the dev server when a content
// file appears or disappears. The open browser tab reloads by itself.
// Lessons (.json), a SQL course's practice database (.sql) and a course's shared code files (.cs).
const isContentFile = (file) => /\.(json|sql|cs)$/i.test(file)

function watchCourseContent() {
  return {
    name: 'watch-course-content',
    configureServer(server) {
      server.watcher.add(contentDir)
      const inContent = (file) => {
        const rel = relative(contentDir, file)
        return rel && !rel.startsWith('..') && !isAbsolute(rel) && isContentFile(file)
      }
      const restart = (file) => inContent(file) && server.restart()
      server.watcher.on('add', restart)
      server.watcher.on('unlink', restart)
    },
    // When a lesson file changes (edited in VS Code, or saved from the admin screen), don't
    // hot-swap the app's code: that would reset the page. Tell the page instead, and it decides
    // whether to reload (see contentService.js).
    handleHotUpdate({ file, server }) {
      const rel = relative(contentDir, file)
      if (!rel || rel.startsWith('..') || isAbsolute(rel) || !isContentFile(file)) return
      server.ws.send({ type: 'custom', event: 'course:content-changed', data: { file: rel.replaceAll('\\', '/') } })
      return []
    },
  }
}

// The C# runner that works inside the browser (the browser-runner folder, built into public/csharp-runner/ by
// "npm run build:runner"): without the course server, Run uses it, if it has been built. Restart "npm run dev" after building it.
const browserRunnerBuilt = ['worker.js', 'input-sw.js', '_framework/dotnet.js'].every((f) =>
  existsSync(fileURLToPath(new URL(`./public/csharp-runner/${f}`, import.meta.url))),
)

// GitHub Pages sends any address it has no file for to 404.html. A copy of index.html there makes direct links like
// /dotnet-training-course/learn/csharp-basics open the right page, because the app reads the address itself.
function pagesFallback() {
  return {
    name: 'pages-fallback',
    writeBundle(options) {
      copyFileSync(join(options.dir, 'index.html'), join(options.dir, '404.html'))
    },
  }
}

// "npm run build:pages" builds the public copy for GitHub Pages into dist-pages/ (dist/ is the one the course server
// serves): it lives in a sub-folder named after the repository, and has no course server (see services/api.js).
// PAGES_BASE overrides the folder name.
export default defineConfig(({ mode }) => ({
  base: mode === 'pages' ? (process.env.PAGES_BASE ?? '/dotnet-training-course/') : '/',
  plugins: [vue(), watchCourseContent(), ...(mode === 'pages' ? [pagesFallback()] : [])],
  define: { __BROWSER_RUNNER__: JSON.stringify(browserRunnerBuilt) },
  resolve: {
    alias: {
      '@': fileURLToPath(new URL('./src', import.meta.url)),
      '@content': contentDir,
    },
  },
  server: {
    port: 5173,
    open: true,
    fs: { allow: ['..'] }, // let the dev server read ../content
    // Requests for the .NET backend (cd backend; dotnet run) go to it. Without it, the site uses the files.
    proxy: {
      '/api': { target: 'http://localhost:5080' },
      '/hubs': { target: 'http://localhost:5080', ws: true },
    },
  },
  build: {
    outDir: mode === 'pages' ? 'dist-pages' : 'dist',
    // The code editor (Monaco, the editor inside VS Code) is one big file of about 3 MB.
    // It only downloads when a page opens an editor, so the warning about it isn't useful.
    chunkSizeWarningLimit: 4000,
  },
}))
