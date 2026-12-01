# Cogito.Web.Configuration

Edit an ASP.NET `Web.config` with a fluent API.

## Why

Settings such as the compilation temp directory, request limits or session state usually need to
change per machine or per deployment. Writing them with `XElement` code means finding or creating
each element by hand. This package gives typed calls for `system.web` and `system.webServer` and for
`location` elements, and leaves the rest of the file as it was.

## Install

```shell
dotnet add package Cogito.Web.Configuration
```

## Use

```csharp
var config = XDocument.Load("Web.config");

new WebConfigurator(config)
    .SystemWeb(w => w
        .Compilation(c => c.TempDirectory(@"D:\Temp\ASP.NET"))
        .HttpRuntime(r => r
            .MaxRequestLength(102400)
            .ExecutionTimeout(300))
        .SessionState(s => s
            .Mode(WebSystemWebSessionStateMode.InProc)
            .Timeout(TimeSpan.FromMinutes(20))))
    .SystemWebServer(s => s
        .HttpCompression(c => c.Directory(@"D:\Temp\Compression")));

config.Save("Web.config");
```

Each configurator exposes the element it edits as `Element`, and `Configure` takes an
`Action<XElement>` for anything without a typed call.

`Cogito.IIS.Configuration` builds on this package for `applicationHost.config`.

## License

MIT.
