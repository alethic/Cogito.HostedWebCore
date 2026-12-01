# CLAUDE.md

## What this is

Cogito.HostedWebCore — Hosts the IIS Hostable Web Core in-process, with fluent builders for `applicationHost.config` and `Web.config`.

Publishes 3 packages: `Cogito.HostedWebCore`, `Cogito.IIS.Configuration`, `Cogito.Web.Configuration`.

## Build and test

```shell
dotnet restore Cogito.HostedWebCore.slnx
dotnet msbuild -p:Configuration=Release Cogito.HostedWebCore.dist.msbuildproj
```

The dist project stages packages into `dist/nuget` and test suites into
`dist/tests/<suite>/<tfm>`; run a suite with `dotnet test -f <tfm> <path to its assembly>`.

The suites use xunit. Tests that start the IIS Hostable Web Core use the sample's
`ApplicationHost.config`, trimmed to the IIS modules installed on the machine. They are skipped where
Windows, the Hostable Web Core or IIS static content is missing. GitHub's Windows runners have the
Hostable Web Core only, so the workflow installs IIS static content and ASP.NET 4.8 before running
that suite there. ASP.NET can't start again in a process once it has served a request, so only one of
those tests serves `.aspx`; the rest use static files.

`src/Cogito.HostedWebCore.Sample` is a sample host that serves `wwwroot` on `http://localhost:11010/`.
It needs Windows with the IIS Hostable Web Core feature enabled.

## Conventions

- Packaging is the dist project's job. No project sets `GeneratePackageOnBuild`.
- Versions come from GitVersion. Release by creating a GitHub release; that tag publishes to nuget.org.
- Add package references with `dotnet add package`, no version, so the version resolved is one the project's target frameworks support. Don't hand-edit the csproj.
- Add target frameworks, never silently substitute one. Dropping a target framework is a breaking change.
- Every package carries its own `README.md`; the repository `README.md` is for GitHub.

## Attribution

Do not add AI or tool attribution anywhere — not in commit messages, pull request
descriptions, code comments, or documentation. No `Co-Authored-By` trailers for tools, no
"generated with" footers. Write commits and PRs as the author.
