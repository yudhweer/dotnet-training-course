// Loads Monaco (the editor inside VS Code) only when a page first needs an editor,
// so lessons that just show code stay fast. Only C# and SQL are loaded, not Monaco's
// other 80 languages. There is no compiler in the browser, so the suggestions are
// VS Code-style snippets (cw, for, foreach, prop... and sel, ins, upd... for SQL) plus common words.

let loading = null

export function loadMonaco() {
  loading ??= (async () => {
    const [monaco, { default: EditorWorker }] = await Promise.all([
      import('monaco-editor/editor/editor.api.js'),
      import('monaco-editor/editor/editor.worker.js?worker'),
      import('monaco-editor/features/register.all.js'), // find, folding, suggest, multi-cursor...
      import('monaco-editor/languages/definitions/csharp/register.js'),
      import('monaco-editor/languages/definitions/sql/register.js'),
      // Practices that aren't C#: a Dockerfile, a GitHub Actions workflow, a Vue page... (colours only).
      import('monaco-editor/languages/definitions/dockerfile/register.js'),
      import('monaco-editor/languages/definitions/yaml/register.js'),
      import('monaco-editor/languages/definitions/shell/register.js'),
      import('monaco-editor/languages/definitions/powershell/register.js'),
      import('monaco-editor/languages/definitions/javascript/register.js'),
      import('monaco-editor/languages/definitions/typescript/register.js'),
      import('monaco-editor/languages/definitions/html/register.js'),
      import('monaco-editor/languages/definitions/css/register.js'),
      import('monaco-editor/languages/definitions/razor/register.js'),
      import('monaco-editor/languages/definitions/protobuf/register.js'),
      import('monaco-editor/languages/definitions/graphql/register.js'),
      import('monaco-editor/languages/definitions/ini/register.js'),
      import('monaco-editor/languages/definitions/xml/register.js'),
    ])
    self.MonacoEnvironment = { getWorker: () => new EditorWorker() }
    registerCSharpSuggestions(monaco)
    registerSqlSuggestions(monaco)
    return monaco
  })()
  // If loading fails (for example the network dropped), let the next editor try again.
  loading.catch(() => (loading = null))
  return loading
}

// The same snippets VS Code's C# extension offers. Type the word, then Tab or Enter.
const SNIPPETS = [
  ['cw', 'Console.WriteLine', 'Console.WriteLine($0);'],
  ['prop', 'property', 'public ${1:int} ${2:MyProperty} { get; set; }$0'],
  ['if', 'if statement', 'if (${1:condition})\n{\n\t$0\n}'],
  ['else', 'else block', 'else\n{\n\t$0\n}'],
  ['for', 'for loop', 'for (int ${1:i} = 0; ${1:i} < ${2:length}; ${1:i}++)\n{\n\t$0\n}'],
  ['foreach', 'foreach loop', 'foreach (var ${1:item} in ${2:collection})\n{\n\t$0\n}'],
  ['while', 'while loop', 'while (${1:condition})\n{\n\t$0\n}'],
  ['do', 'do-while loop', 'do\n{\n\t$0\n} while (${1:condition});'],
  ['switch', 'switch statement', 'switch (${1:value})\n{\n\tcase ${2:1}:\n\t\t$0\n\t\tbreak;\n\tdefault:\n\t\tbreak;\n}'],
  ['try', 'try-catch', 'try\n{\n\t$1\n}\ncatch (${2:Exception} ex)\n{\n\t$0\n}'],
  ['class', 'class', 'class ${1:MyClass}\n{\n\t$0\n}'],
  ['ctor', 'constructor', 'public ${1:ClassName}()\n{\n\t$0\n}'],
  ['enum', 'enum', 'enum ${1:MyEnum} { ${0:First, Second} }'],
]

const KEYWORDS = `abstract as async await base bool break case catch char checked class const continue
decimal default delegate do double else enum event explicit false finally fixed float for foreach
get if implicit in init int interface internal is lock long namespace new null object operator out
override params private protected public readonly record ref return sealed set short sizeof static
string struct switch this throw true try typeof uint ulong unchecked unsafe using var virtual void
volatile when where while with yield nameof dynamic`.split(/\s+/)

const COMMON = `Console WriteLine Write ReadLine ReadKey Math Max Min Round Abs Pow Sqrt List Dictionary
HashSet Queue Stack Array Length Count Add Remove Contains ContainsKey TryGetValue Clear Sort Reverse
Where Select OrderBy OrderByDescending First FirstOrDefault Any All Sum Average ToList ToArray
ToString Parse TryParse Split Join Trim ToUpper ToLower Substring Replace StartsWith EndsWith
IndexOf IsNullOrEmpty Format Exception ArgumentException InvalidOperationException Message
DateTime TimeSpan Now Today Task Run Delay WhenAll Thread Sleep Parallel CancellationToken
File ReadAllText WriteAllText ReadAllLines WriteAllLines Exists Path Combine StringBuilder
Append Random Next Func Action Predicate IEnumerable IComparable IDisposable Dispose`.split(/\s+/)

function registerCSharpSuggestions(monaco) {
  const { CompletionItemKind: Kind, CompletionItemInsertTextRule: Rule } = monaco.languages
  monaco.languages.registerCompletionItemProvider('csharp', {
    provideCompletionItems(model, position) {
      const word = model.getWordUntilPosition(position)
      const range = {
        startLineNumber: position.lineNumber,
        endLineNumber: position.lineNumber,
        startColumn: word.startColumn,
        endColumn: word.endColumn,
      }
      const seen = new Set()
      const item = (label, kind, extra = {}) => {
        seen.add(label)
        return { label, kind, insertText: label, range, ...extra }
      }
      const suggestions = [
        ...SNIPPETS.map(([label, detail, body]) =>
          item(label, Kind.Snippet, { detail, insertText: body, insertTextRules: Rule.InsertAsSnippet, sortText: '0' + label }),
        ),
        ...KEYWORDS.filter((w) => !seen.has(w)).map((w) => item(w, Kind.Keyword, { sortText: '2' + w })),
        ...COMMON.filter((w) => !seen.has(w)).map((w) => item(w, Kind.Class, { sortText: '3' + w })),
      ]
      // Words already in the file, like your own variable and class names.
      for (const w of new Set(model.getValue().match(/[A-Za-z_]\w{2,}/g) ?? [])) {
        if (!seen.has(w) && w !== word.word) suggestions.push(item(w, Kind.Text, { sortText: '1' + w }))
      }
      return { suggestions }
    },
  })
}

// ── SQL ──
const SQL_SNIPPETS = [
  ['sel', 'SELECT … FROM', 'SELECT ${1:*}\nFROM ${2:Products};$0'],
  ['selw', 'SELECT … WHERE', 'SELECT ${1:*}\nFROM ${2:Products}\nWHERE ${3:Price > 100};$0'],
  ['ins', 'INSERT INTO', 'INSERT INTO ${1:Categories} (${2:Name})\nVALUES (${3:\'Garden\'});$0'],
  ['upd', 'UPDATE … SET', 'UPDATE ${1:Products}\nSET ${2:Price} = ${3:100}\nWHERE ${4:ProductId = 1};$0'],
  ['del', 'DELETE … WHERE', 'DELETE FROM ${1:Products}\nWHERE ${2:ProductId = 1};$0'],
  ['ct', 'CREATE TABLE', 'CREATE TABLE ${1:Suppliers} (\n    ${2:SupplierId} INT IDENTITY(1, 1) PRIMARY KEY,\n    ${3:Name} NVARCHAR(100) NOT NULL\n);$0'],
  ['join', 'INNER JOIN … ON', 'INNER JOIN ${1:Categories} AS ${2:c} ON ${3:c.CategoryId = p.CategoryId}$0'],
  ['proc', 'CREATE PROCEDURE', 'CREATE OR ALTER PROCEDURE ${1:dbo.usp_Name}\nAS\nBEGIN\n    SET NOCOUNT ON;\n    $0\nEND;'],
  ['tran', 'transaction with TRY…CATCH', 'BEGIN TRY\n    BEGIN TRANSACTION;\n    $0\n    COMMIT TRANSACTION;\nEND TRY\nBEGIN CATCH\n    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;\n    THROW;\nEND CATCH;'],
]

const SQL_KEYWORDS = `SELECT FROM WHERE AND OR NOT IN BETWEEN LIKE IS NULL ORDER BY GROUP HAVING TOP DISTINCT AS
INSERT INTO VALUES UPDATE SET DELETE TRUNCATE TABLE CREATE ALTER DROP DATABASE INDEX VIEW PROCEDURE
FUNCTION TRIGGER JOIN INNER LEFT RIGHT FULL OUTER CROSS ON UNION ALL EXCEPT INTERSECT EXISTS ANY SOME
CASE WHEN THEN ELSE END BEGIN TRANSACTION COMMIT ROLLBACK TRY CATCH THROW DECLARE PRINT RETURN EXEC
IF WHILE GO PRIMARY KEY FOREIGN REFERENCES CONSTRAINT UNIQUE CHECK DEFAULT IDENTITY CLUSTERED
NONCLUSTERED WITH OVER PARTITION ROWS OFFSET FETCH NEXT ONLY ASC DESC`.split(/\s+/)

const SQL_COMMON = `COUNT SUM AVG MIN MAX ROUND LEN UPPER LOWER TRIM LTRIM RTRIM SUBSTRING REPLACE CONCAT
CHARINDEX LEFT RIGHT GETDATE SYSDATETIME DATEADD DATEDIFF DATEPART YEAR MONTH DAY FORMAT CAST CONVERT
TRY_CAST ISNULL COALESCE NULLIF IIF ROW_NUMBER RANK DENSE_RANK STRING_AGG INT BIGINT DECIMAL NVARCHAR
VARCHAR DATE DATETIME2 BIT Categories Products Customers Orders OrderItems Employees Visits`.split(/\s+/)

function registerSqlSuggestions(monaco) {
  const { CompletionItemKind: Kind, CompletionItemInsertTextRule: Rule } = monaco.languages
  monaco.languages.registerCompletionItemProvider('sql', {
    provideCompletionItems(model, position) {
      const word = model.getWordUntilPosition(position)
      const range = {
        startLineNumber: position.lineNumber,
        endLineNumber: position.lineNumber,
        startColumn: word.startColumn,
        endColumn: word.endColumn,
      }
      const seen = new Set()
      const item = (label, kind, extra = {}) => {
        seen.add(label)
        return { label, kind, insertText: label, range, ...extra }
      }
      const suggestions = [
        ...SQL_SNIPPETS.map(([label, detail, body]) =>
          item(label, Kind.Snippet, { detail, insertText: body, insertTextRules: Rule.InsertAsSnippet, sortText: '0' + label }),
        ),
        ...SQL_KEYWORDS.filter((w) => !seen.has(w)).map((w) => item(w, Kind.Keyword, { sortText: '2' + w })),
        ...SQL_COMMON.filter((w) => !seen.has(w)).map((w) => item(w, Kind.Function, { sortText: '3' + w })),
      ]
      for (const w of new Set(model.getValue().match(/[A-Za-z_]\w{2,}/g) ?? [])) {
        if (!seen.has(w) && w !== word.word) suggestions.push(item(w, Kind.Text, { sortText: '1' + w }))
      }
      return { suggestions }
    },
  })
}
