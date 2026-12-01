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
    /// A test that starts the IIS Hostable Web Core, so it runs only where that feature is installed.
    /// </summary>
    public sealed class HostedWebCoreFactAttribute : FactAttribute
    {

        public HostedWebCoreFactAttribute()
        {
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows) == false)
                Skip = "Needs Windows.";
            else if (File.Exists(Environment.ExpandEnvironmentVariables(@"%WINDIR%\System32\inetsrv\hwebcore.dll")) == false)
                Skip = "Needs the IIS Hostable Web Core feature.";
        }

    }

}
