using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Xml.Linq;

using Cogito.IIS.Configuration;
using Cogito.Web.Configuration;

using Xunit;

namespace Cogito.HostedWebCore.Tests
{

    public class AppHostBuilderTests
    {

        static XDocument WebConfig() => new XDocument(new XElement("configuration", new XElement("system.web")));

        static XDocument AppConfig() => XDocument.Parse("<configuration><system.applicationHost><sites><site name=\"Site1\" id=\"1\" /></sites></system.applicationHost></configuration>");

        static Stream ToStream(XDocument config) => new MemoryStream(Encoding.UTF8.GetBytes(config.ToString()));

        [Fact]
        public void Configuration_given_without_a_callback_is_kept()
        {
            var host = new AppHostBuilder()
                .ConfigureWeb(WebConfig())
                .ConfigureApp(AppConfig())
                .Build();

            Assert.NotNull(host.RootWebConfig?.Root?.Element("system.web"));
            Assert.NotNull(host.AppHostConfig?.Root?.Element("system.applicationHost"));
        }

        [Fact]
        public void Configuration_read_from_streams_without_a_callback_is_kept()
        {
            using (var web = ToStream(WebConfig()))
            using (var app = ToStream(AppConfig()))
            {
                var host = new AppHostBuilder()
                    .ConfigureWeb(web)
                    .ConfigureApp(app)
                    .Build();

                Assert.NotNull(host.RootWebConfig?.Root?.Element("system.web"));
                Assert.NotNull(host.AppHostConfig?.Root?.Element("system.applicationHost"));
            }
        }

        [Fact]
        public void Configuration_read_from_paths_without_a_callback_is_kept()
        {
            var web = Path.GetTempFileName();
            var app = Path.GetTempFileName();

            try
            {
                WebConfig().Save(web);
                AppConfig().Save(app);

                var host = new AppHostBuilder()
                    .ConfigureWeb(web)
                    .ConfigureApp(app)
                    .Build();

                Assert.NotNull(host.RootWebConfig?.Root?.Element("system.web"));
                Assert.NotNull(host.AppHostConfig?.Root?.Element("system.applicationHost"));
            }
            finally
            {
                File.Delete(web);
                File.Delete(app);
            }
        }

        [Fact]
        public void Callbacks_edit_the_configuration_that_is_built()
        {
            var host = new AppHostBuilder()
                .ConfigureWeb(WebConfig(), c => c.SystemWeb(w => w.Compilation(z => z.TempDirectory(@"D:\Temp"))))
                .ConfigureApp(AppConfig(), c => c.Site(1, s => s.AddHttpBinding("localhost", 8080)))
                .Build();

            Assert.Equal(@"D:\Temp", (string)host.RootWebConfig.Root.Element("system.web").Element("compilation").Attribute("tempDirectory"));
            Assert.Equal("*:8080:localhost", (string)host.AppHostConfig.Root.Element("system.applicationHost").Element("sites").Element("site").Element("bindings").Element("binding").Attribute("bindingInformation"));
        }

        [Fact]
        public void Without_ConfigureWeb_the_host_writes_no_root_web_config()
        {
            var host = new AppHostBuilder().ConfigureApp(AppConfig()).Build();

            Assert.Null(host.RootWebConfig);
        }

        [Fact]
        public void Null_configuration_is_rejected()
        {
            var builder = new AppHostBuilder();

            Assert.Throws<ArgumentNullException>(() => builder.ConfigureWeb((XElement)null));
            Assert.Throws<ArgumentNullException>(() => builder.ConfigureWeb((XDocument)null));
            Assert.Throws<ArgumentNullException>(() => builder.ConfigureWeb((string)null));
            Assert.Throws<ArgumentNullException>(() => builder.ConfigureWeb((Stream)null));
            Assert.Throws<ArgumentNullException>(() => builder.ConfigureApp((XElement)null));
            Assert.Throws<ArgumentNullException>(() => builder.ConfigureApp((XDocument)null));
            Assert.Throws<ArgumentNullException>(() => builder.ConfigureApp((string)null));
            Assert.Throws<ArgumentNullException>(() => builder.ConfigureApp((Stream)null));
        }

        [Fact]
        public void Configuration_files_default_to_per_process_temp_files()
        {
            var host = new AppHostBuilder().ConfigureApp(AppConfig()).Build();
            var id = Process.GetCurrentProcess().Id;

            Assert.Equal(Path.Combine(Path.GetTempPath(), id + ".Web.config"), host.TemporaryRootWebConfigPath);
            Assert.Equal(Path.Combine(Path.GetTempPath(), id + ".ApplicationHost.config"), host.TemporaryApplicationHostConfigPath);
        }

        [Fact]
        public void Configuration_file_paths_expand_environment_variables()
        {
            Environment.SetEnvironmentVariable("COGITO_HOSTEDWEBCORE_TEST_DIR", Path.GetTempPath());

            var host = new AppHostBuilder()
                .SetWebConfigPath("%COGITO_HOSTEDWEBCORE_TEST_DIR%a.Web.config")
                .SetAppConfigPath("%COGITO_HOSTEDWEBCORE_TEST_DIR%a.ApplicationHost.config")
                .ConfigureApp(AppConfig())
                .Build();

            Assert.Equal(Path.GetTempPath() + "a.Web.config", host.TemporaryRootWebConfigPath);
            Assert.Equal(Path.GetTempPath() + "a.ApplicationHost.config", host.TemporaryApplicationHostConfigPath);
        }

    }

}
