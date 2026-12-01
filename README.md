# Cogito.HostedWebCore

[![Build](https://github.com/alethic/Cogito.HostedWebCore/actions/workflows/Cogito.HostedWebCore.yml/badge.svg)](https://github.com/alethic/Cogito.HostedWebCore/actions/workflows/Cogito.HostedWebCore.yml)

Host the IIS request pipeline in your own process, configured in code.

## Packages

**[Cogito.HostedWebCore](https://www.nuget.org/packages/Cogito.HostedWebCore)** — Starts and stops the IIS Hostable Web Core from configuration built in code.

**[Cogito.IIS.Configuration](https://www.nuget.org/packages/Cogito.IIS.Configuration)** — A fluent API for editing `applicationHost.config`.

**[Cogito.Web.Configuration](https://www.nuget.org/packages/Cogito.Web.Configuration)** — A fluent API for editing `Web.config`.

Each package carries its own README with the detail; the links above go to nuget.org.

## Building

```shell
dotnet restore Cogito.HostedWebCore.slnx
dotnet msbuild -p:Configuration=Release Cogito.HostedWebCore.dist.msbuildproj
```

Packages are staged into `dist/nuget`.

`src/Cogito.HostedWebCore.Tests` is a sample host, not a test suite. It serves its `wwwroot` on
`http://localhost:11010/` and needs Windows with the IIS Hostable Web Core feature enabled.

## License

MIT — see [LICENSE](LICENSE).
