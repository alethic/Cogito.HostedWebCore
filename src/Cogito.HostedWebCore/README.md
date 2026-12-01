# Cogito.HostedWebCore

Run the IIS request pipeline inside your own process with the IIS Hostable Web Core.

## Why

The Hostable Web Core (`hwebcore.dll`) runs the whole IIS pipeline: static files, ASP.NET Web Forms
and MVC, and native IIS modules. It runs in any process, with no site or application pool registered
in IIS. Starting it means writing an `applicationHost.config` and a root `Web.config` to disk and
calling into a native DLL. This package builds both files from templates you ship, starts and stops
the core, and deletes the files when it shuts down.

## Requirements

- Windows with the **IIS Hostable Web Core** feature (`IIS-HostableWebCore`) enabled.
- A process with the same bitness as `hwebcore.dll` (64-bit on 64-bit Windows).
- One hosted web core per process.

## Install

```shell
dotnet add package Cogito.HostedWebCore
```

## Use

Ship template `ApplicationHost.config` and `Web.config` files with your application, then adjust
them at startup:

```csharp
await new AppHostBuilder()
    .UseLogger(logger)
    .ConfigureWeb("Web.config", c => c
        .SystemWeb(w => w
            .Compilation(z => z.TempDirectory(@"D:\Temp\ASP.NET"))))
    .ConfigureApp("ApplicationHost.config", c => c
        .Site(1, s => s
            .RemoveBindings()
            .AddHttpBinding("localhost", 8080)
            .Application("/", a => a
                .VirtualDirectory("/", v => v.UsePhysicalPath("wwwroot")))))
    .OnStarted(h => logger.LogInformation("Started"))
    .Build()
    .RunAsync(cancellationToken);
```

`RunAsync` starts the core and runs until the token is cancelled. `Start` and `Stop` are there for
hosts that manage the lifetime themselves.

The generated files go to `%TEMP%\<pid>.Web.config` and `%TEMP%\<pid>.ApplicationHost.config`
unless you name other paths with `SetWebConfigPath` and `SetAppConfigPath`.

`ConfigureWeb` and `ConfigureApp` take a path, a `Stream`, an `XDocument` or an `XElement`. Called
with only a callback, they start from the machine's own files. For `ConfigureWeb` that is .NET
Framework 4's root `Web.config`, which ASP.NET uses whatever runtime the host is on. For
`ConfigureApp` it is IIS's `applicationHost.config`, which needs administrator rights to read.

The configuration builders come from `Cogito.IIS.Configuration` and `Cogito.Web.Configuration`.

## Changes while running

Edits to a site's files are picked up as they are under IIS. Static files are served fresh, an
edited page is recompiled, and a change to an application's `web.config` restarts that application.

Sites and bindings are read when the host starts, so changing them needs a new host. A host can
`Stop` and `Start` again in the same process for static content. ASP.NET can't: once it has served a
request, it fails every later request in that process with a 500. A host serving ASP.NET should
restart the process instead.

## License

MIT.
