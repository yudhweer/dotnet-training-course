// Display names for the languages examples can be written in, and the tab name an
// example gets when its content doesn't give one.
export const LANG_NAMES = { csharp: 'C#', shellscript: 'Shell Script', dockerfile: 'Dockerfile', yaml: 'YAML', json: 'JSON', xml: 'XML', powershell: 'PowerShell', javascript: 'JavaScript', typescript: 'TypeScript', html: 'HTML', css: 'CSS', vue: 'Vue', razor: 'Razor', proto: 'Protocol Buffers', graphql: 'GraphQL', nginx: 'Nginx', ini: 'Ini', http: 'HTTP', text: 'Plain Text', sql: 'SQL' }

const DEFAULT_TABS = { csharp: 'Program.cs', sql: 'query.sql', shellscript: 'Terminal', powershell: 'PowerShell', dockerfile: 'Dockerfile' }

/** The tab name for an example with no "filename": Program.cs for C#, Terminal for commands, else the language. */
export const defaultTab = (lang) => DEFAULT_TABS[lang ?? 'csharp'] ?? LANG_NAMES[lang] ?? lang

/** Languages whose examples are commands typed into a terminal (shown with a terminal icon). */
export const isTerminalLang = (lang) => lang === 'shellscript' || lang === 'powershell'
