using System.IO;

using Xunit;

namespace Cogito.HostedWebCore.Tests
{

    [Collection(HostedWebCoreCollection.Name)]
    public class AppServerTests
    {

        [Fact]
        public void IsActivated_does_not_need_the_native_library()
        {
            Assert.False(AppServer.IsActivated);
        }

        [WindowsFact]
        public void The_default_root_web_config_is_the_dotnet_framework_one()
        {
            var path = AppServer.DefaultRootWebConfigPath;

            Assert.True(File.Exists(path), path);
            Assert.Contains(@"\Microsoft.NET\Framework", path);
            Assert.EndsWith(@"\v4.0.30319\Config\web.config", path);
        }

    }

}
