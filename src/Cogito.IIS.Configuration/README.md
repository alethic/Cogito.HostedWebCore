# Cogito.IIS.Configuration

Edit an IIS `applicationHost.config` with a fluent API.

## Why

Changing a site's bindings or pointing a virtual directory somewhere else takes a lot of `XElement`
code against `applicationHost.config`. This package wraps those edits in typed calls for the parts
you usually change: sites, bindings, applications, virtual directories, application pools, logging
and global modules. Everything else is still within reach as an `XElement`.

## Install

```shell
dotnet add package Cogito.IIS.Configuration
```

## Use

```csharp
var config = XDocument.Load("ApplicationHost.config");

new AppHostConfigurator(config)
    .ApplicationPoolDefaults(p => p
        .ManagedPipelineMode(AppHostApplicationPoolManagedPipelineMode.Integrated)
        .ProcessModel(m => m
            .ShutdownTimeLimit(TimeSpan.FromMinutes(15))))
    .Site(1, s => s
        .RemoveBindings()
        .AddHttpBinding("localhost", 8080)
        .Application("/", a => a
            .VirtualDirectory("/", v => v.UsePhysicalPath(@"C:\Sites\Default"))));

config.Save("ApplicationHost.config");
```

Each configurator exposes the element it edits as `Element`, and `Configure` takes an
`Action<XElement>` for anything without a typed call.

`Cogito.HostedWebCore` uses this package to prepare the configuration it starts the IIS Hostable Web
Core with.

## License

MIT.
