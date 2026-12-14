// Syntax highlighting with Shiki — the same engine and colours as VS Code ("Dark+").
// The common languages load with the highlighter; the rest (Dockerfile, YAML, Vue, …) load
// the first time a page shows code in them, so lessons that don't need them stay light.
import { createHighlighterCore } from 'shiki/core'
import { createJavaScriptRegexEngine } from 'shiki/engine/javascript'

let highlighter

function getHighlighter() {
  highlighter ??= createHighlighterCore({
    themes: [import('shiki/themes/dark-plus.mjs')],
    langs: [
      import('shiki/langs/csharp.mjs'),
      import('shiki/langs/shellscript.mjs'),
      import('shiki/langs/json.mjs'),
      import('shiki/langs/xml.mjs'),
      import('shiki/langs/sql.mjs'),
      import('shiki/langs/http.mjs'),
    ],
    engine: createJavaScriptRegexEngine(),
  })
  return highlighter
}

// Languages loaded only when needed (the same list as ContentRules.Languages in the backend, plus "text").
const extra = {
  dockerfile: () => import('shiki/langs/dockerfile.mjs'),
  yaml: () => import('shiki/langs/yaml.mjs'),
  nginx: () => import('shiki/langs/nginx.mjs'),
  ini: () => import('shiki/langs/ini.mjs'),
  powershell: () => import('shiki/langs/powershell.mjs'),
  javascript: () => import('shiki/langs/javascript.mjs'),
  typescript: () => import('shiki/langs/typescript.mjs'),
  html: () => import('shiki/langs/html.mjs'),
  css: () => import('shiki/langs/css.mjs'),
  vue: () => import('shiki/langs/vue.mjs'),
  razor: () => import('shiki/langs/razor.mjs'),
  proto: () => import('shiki/langs/proto.mjs'),
  graphql: () => import('shiki/langs/graphql.mjs'),
}
const loading = {}

export async function highlight(code, lang = 'csharp') {
  const h = await getHighlighter()
  if (lang === 'text') lang = 'plaintext'
  else if (extra[lang] && !h.getLoadedLanguages().includes(lang)) {
    loading[lang] ??= extra[lang]().then((m) => h.loadLanguage(m.default ?? m))
    await loading[lang]
  }
  return h.codeToHtml(code, { lang, theme: 'dark-plus' })
}
