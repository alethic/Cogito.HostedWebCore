using System;
using System.IO;
using System.Runtime.InteropServices;

using Xunit;

namespace Cogito.HostedWebCore.Tests
{

    /// <summary>
    /// The hosted web core is process-wide, so tests that touch it run one at a time.
    /// </summary>
    [CollectionDefinition(Name, DisableParallelization = true)]
    public class HostedWebCoreCollection
    {

        public const string Name = "Hosted Web Core";

    }

    /// <summary>
    /// A test that runs only on Windows.
    /// </summary>
    public sealed class WindowsFactAttribute : FactAttribute
    {

        public WindowsFactAttribute()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) == false)
                Skip = "Needs Windows.";
        }

    }

    /// <summary>
    /// A test that starts the IIS Hostable Web Core and serves static files, so it runs only where both are installed.
    /// </summary>
    public class HostedWebCoreFactAttribute : FactAttribute
    {

        protected static bool Exists(string path) => File.Exists(Environment.ExpandEnvironmentVariables(path));

        public HostedWebCoreFactAttribute()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) == false)
                Skip = "Needs Windows.";
            else if (Exists(@"%WINDIR%\System32\inetsrv\hwebcore.dll") == false)
                Skip = "Needs the IIS Hostable Web Core feature.";
            else if (Exists(@"%WINDIR%\System32\inetsrv\static.dll") == false)
                Skip = "Needs the IIS Static Content feature.";
        }

    }

    /// <summary>
    /// A test that also runs ASP.NET in the hosted web core.
    /// </summary>
    public sealed class AspNetFactAttribute : HostedWebCoreFactAttribute
    {

        public AspNetFactAttribute()
        {
            var engine = Environment.Is64BitProcess
                ? @"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\webengine4.dll"
                : @"%WINDIR%\Microsoft.NET\Framework\v4.0.30319\webengine4.dll";

            if (Skip == null && Exists(engine) == false)
                Skip = "Needs ASP.NET 4.";
        }

    }

}
