// "Download project": turns code from the page into a ready-to-run .NET console
// project, zipped, so a learner can unzip it, open it in VS Code and type `dotnet run`.
// A web course's example becomes an ASP.NET Core project instead (like `dotnet new webapi`),
// with its requests.http and appsettings.json, listening on http://localhost:5000.
// buildProjectZip() is plain JavaScript (no browser needed), so it can be tested in Node.
import { zipSync, strToU8 } from 'fflate'

// The .NET version the course teaches (.NET 10 LTS). Change it here if your
// computer has a different SDK; `dotnet --list-sdks` shows what you have.
export const TARGET_FRAMEWORK = 'net10.0'

/** "print-your-own-welcome card" → "PrintYourOwnWelcomeCard": a safe project and folder name. */
export function toProjectName(text, fallback = 'Practice') {
  const name = String(text ?? '')
    .split(/[^A-Za-z0-9]+/)
    .filter(Boolean)
    .map((w) => w[0].toUpperCase() + w.slice(1))
    .join('')
    .slice(0, 48)
  if (!name) return fallback
  return /^[A-Za-z]/.test(name) ? name : fallback + name
}

/** "AutoMapper@17.0.0" → { name: "AutoMapper", version: "17.0.0" } */
const parsePackage = (spec) => {
  const [name, version] = spec.split('@')
  return { name, version }
}

export function csproj(packages = [], web = false) {
  const refs = packages.map(parsePackage).map(({ name, version }) =>
    version ? `    <PackageReference Include="${name}" Version="${version}" />` : `    <PackageReference Include="${name}" />`,
  )
  return [
    web ? '<Project Sdk="Microsoft.NET.Sdk.Web">' : '<Project Sdk="Microsoft.NET.Sdk">',
    '',
    '  <PropertyGroup>',
    ...(web ? [] : ['    <OutputType>Exe</OutputType>']),
    `    <TargetFramework>${TARGET_FRAMEWORK}</TargetFramework>`,
    '    <ImplicitUsings>enable</ImplicitUsings>',
    '    <Nullable>enable</Nullable>',
    '  </PropertyGroup>',
    ...(refs.length ? ['', '  <ItemGroup>', ...refs, '  </ItemGroup>'] : []),
    '',
    '</Project>',
    '',
  ].join('\n')
}

// Points NuGet at nuget.org, so packages download even on a computer whose
// NuGet settings don't list it (some Visual Studio installs only have an offline source).
const NUGET_CONFIG = `<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
`

// The address the Web API course's requests.http files use.
export const WEB_URL = 'http://localhost:5000'

// appsettings.json of a new `dotnet new webapi` project (the same as the course server uses).
export const DEFAULT_APPSETTINGS = `{
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
`

/** Properties/launchSettings.json: how `dotnet run` starts the app (address and environment). */
export const launchSettings = () =>
  JSON.stringify(
    {
      $schema: 'https://json.schemastore.org/launchsettings.json',
      profiles: {
        http: {
          commandName: 'Project',
          dotnetRunMessages: true,
          launchBrowser: false,
          applicationUrl: WEB_URL,
          environmentVariables: { ASPNETCORE_ENVIRONMENT: 'Development' },
        },
      },
    },
    null,
    2,
  ) + '\n'

function readme(name, packages, files, web) {
  const howToRun = web?.selfHosted
    ? [
        `${name}: an ASP.NET Core project that starts its own app and talks to it`,
        '',
        'How to run it',
        '  1. Unzip this file.',
        `  2. In VS Code, choose File > Open Folder and pick the "${name}" folder.`,
        '  3. Open a terminal (Terminal > New Terminal) and type:  dotnet run',
        '     The program starts the app, does its work, prints what happens and stops.',
        '',
        'Edit Program.cs and run it again to see your changes.',
      ]
    : web
    ? [
        `${name}: an ASP.NET Core Web API project`,
        '',
        'How to run it',
        '  1. Unzip this file.',
        `  2. In VS Code, choose File > Open Folder and pick the "${name}" folder.`,
        '  3. Open a terminal (Terminal > New Terminal) and type:  dotnet run',
        `     The app starts and waits for requests at ${WEB_URL}. Leave it running.`,
        ...(web.requests
          ? [
              '  4. Open requests.http and send the requests:',
              '     - VS Code: install the "REST Client" extension (by Huachao Mao), then click',
              '       "Send Request" above each request.',
              '     - Visual Studio 2022: click "Send request" above each request (it is built in).',
              '     The response opens next to the file.',
            ]
          : [`  4. Send requests to ${WEB_URL} with a .http file, Postman or curl.`]),
        '  5. To stop the app, press Ctrl+C in the terminal.',
        '',
        'Edit Program.cs, stop the app and run it again to see your changes.',
      ]
    : [
        `${name}: a C# console project`,
        '',
        'How to run it',
        '  1. Unzip this file.',
        `  2. In VS Code, choose File > Open Folder and pick the "${name}" folder.`,
        '  3. Open a terminal (Terminal > New Terminal) and type:  dotnet run',
        '',
        'Edit Program.cs and run it again to see your changes.',
      ]
  return [
    ...howToRun,
    ...(files.length
      ? ['', `${files.map((f) => f.name).join(' and ')} ${files.length > 1 ? 'are' : 'is'} shared by the course's examples: Program.cs uses the classes in it.`]
      : []),
    ...(packages.length
      ? ['', `The first run downloads the NuGet ${packages.length > 1 ? 'packages' : 'package'} listed in ${name}.csproj, so it needs the internet.`]
      : []),
    '',
    `It needs the .NET SDK (version ${TARGET_FRAMEWORK.replace('net', '')} or newer): https://dotnet.microsoft.com/download`,
    'To check which version you have, type:  dotnet --version',
    `If dotnet run says "NETSDK1045", your SDK is older: install the newer one from the link above.`,
    '',
  ].join('\n')
}

const withNewline = (text) => (text.endsWith('\n') ? text : text + '\n')

/**
 * The zip file's bytes: <name>/Program.cs, <name>.csproj, README.txt (+ nuget.config for packages,
 * + the course's shared files, like Shop.cs).
 * web ({ requests, appsettings }): an ASP.NET Core project, with requests.http (if any),
 * appsettings.json and Properties/launchSettings.json.
 */
export function buildProjectZip({ name, code, packages = [], files = [], web = null }) {
  const entries = {
    'Program.cs': strToU8(withNewline(code)),
    [`${name}.csproj`]: strToU8(csproj(packages, !!web)),
    'README.txt': strToU8(readme(name, packages, files, web)),
  }
  for (const f of files) entries[f.name] = strToU8(withNewline(f.code))
  if (packages.length) entries['nuget.config'] = strToU8(NUGET_CONFIG)
  if (web) {
    if (web.requests) entries['requests.http'] = strToU8(withNewline(web.requests))
    entries['appsettings.json'] = strToU8(withNewline(web.appsettings ?? DEFAULT_APPSETTINGS))
    entries.Properties = { 'launchSettings.json': strToU8(launchSettings()) }
  }
  return zipSync({ [name]: entries }, { level: 6 })
}

/** Builds the zip and lets the browser download it as <name>.zip. */
export function downloadProject({ name, code, packages = [], files = [], web = null }) {
  const blob = new Blob([buildProjectZip({ name, code, packages: packages ?? [], files, web })], { type: 'application/zip' })
  const url = URL.createObjectURL(blob)
  const link = Object.assign(document.createElement('a'), { href: url, download: `${name}.zip` })
  document.body.append(link)
  link.click()
  link.remove()
  setTimeout(() => URL.revokeObjectURL(url), 2000)
}
