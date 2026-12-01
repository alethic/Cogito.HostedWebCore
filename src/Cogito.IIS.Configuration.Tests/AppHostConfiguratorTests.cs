using System;
using System.Linq;
using System.Xml.Linq;

using Cogito.Web.Configuration;

using Xunit;

namespace Cogito.IIS.Configuration.Tests
{

    public class AppHostConfiguratorTests
    {

        static XDocument NewConfig() => XDocument.Parse(@"
<configuration>
  <system.applicationHost>
    <sites>
      <site name=""Default"" id=""1"">
        <bindings />
      </site>
    </sites>
  </system.applicationHost>
  <system.webServer>
    <globalModules>
      <add name=""StaticFileModule"" image=""%windir%\System32\inetsrv\static.dll"" />
    </globalModules>
  </system.webServer>
</configuration>");

        static XElement Sites(XDocument config) => config.Root.Element("system.applicationHost").Element("sites");

        [Fact]
        public void Site_finds_an_existing_site_by_id()
        {
            var config = NewConfig();

            new AppHostConfigurator(config).Site(1, s => s.SetName("Renamed"));

            var site = Assert.Single(Sites(config).Elements("site"));
            Assert.Equal("Renamed", (string)site.Attribute("name"));
        }

        [Fact]
        public void Site_adds_a_missing_site_under_sites_with_a_default_name()
        {
            var config = NewConfig();

            new AppHostConfigurator(config).Site(42);

            var site = Sites(config).Elements("site").Single(i => (string)i.Attribute("id") == "42");
            Assert.Equal("Site42", (string)site.Attribute("name"));
            Assert.Empty(config.Root.Elements("site"));
        }

        [Fact]
        public void Site_creates_the_sites_section_when_it_is_missing()
        {
            var config = new XDocument(new XElement("configuration"));

            new AppHostConfigurator(config).Site(1);

            Assert.Single(Sites(config).Elements("site"));
        }

        [Fact]
        public void Site_rejects_a_negative_id()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AppHostConfigurator(NewConfig()).Site(-1));
        }

        [Fact]
        public void Log_edits_the_applicationHost_log_element()
        {
            var config = NewConfig();

            new AppHostConfigurator(config).Log(l => l.UseSite());

            Assert.Equal("Site", (string)config.Root.Element("system.applicationHost").Element("log").Attribute("centralLogFileMode"));
            Assert.Null(config.Root.Element("log"));
        }

        [Fact]
        public void Log_UseW3C_writes_the_central_W3C_log_file()
        {
            var config = NewConfig();

            new AppHostConfigurator(config).Log(l => l.UseW3C(directory: @"D:\Logs", period: AppHostLogPeriod.Daily));

            var log = config.Root.Element("system.applicationHost").Element("log");
            var file = log.Element("centralW3CLogFile");
            Assert.Equal("CentralW3C", (string)log.Attribute("centralLogFileMode"));
            Assert.Equal("true", (string)file.Attribute("enabled"));
            Assert.Equal(@"D:\Logs", (string)file.Attribute("directory"));
            Assert.Equal("Daily", (string)file.Attribute("period"));
        }

        [Fact]
        public void ApplicationPool_adds_one_pool_per_name()
        {
            var config = NewConfig();

            new AppHostConfigurator(config)
                .ApplicationPool("Pool", p => p.ManagedPipelineMode(AppHostApplicationPoolManagedPipelineMode.Integrated))
                .ApplicationPool("Pool", p => p.QueueLength(2000));

            var pool = Assert.Single(config.Root.Element("system.applicationHost").Element("applicationPools").Elements("add"));
            Assert.Equal("Pool", (string)pool.Attribute("name"));
            Assert.Equal("Integrated", (string)pool.Attribute("managedPipelineMode"));
            Assert.Equal("2000", (string)pool.Attribute("queueLength"));
        }

        [Fact]
        public void ProcessModel_writes_time_spans_in_the_format_IIS_reads()
        {
            var config = NewConfig();

            new AppHostConfigurator(config).ApplicationPoolDefaults(p => p.ProcessModel(m => m
                .IdleTimeout(TimeSpan.FromMinutes(20))
                .ShutdownTimeLimit(TimeSpan.FromSeconds(90))
                .StartupTimeLimit(TimeSpan.FromMinutes(2))));

            var model = config.Root.Element("system.applicationHost").Element("applicationPools").Element("applicationPoolDefaults").Element("processModel");
            Assert.Equal("00:20:00", (string)model.Attribute("idleTimeout"));
            Assert.Equal("00:01:30", (string)model.Attribute("shutdownTimeLimit"));
            Assert.Equal("00:02:00", (string)model.Attribute("startupTimeLimit"));
        }

        [Fact]
        public void ProcessModel_null_removes_the_attribute()
        {
            var config = NewConfig();
            var host = new AppHostConfigurator(config);

            host.ApplicationPoolDefaults(p => p.ProcessModel(m => m.IdleTimeout(TimeSpan.FromMinutes(20))));
            host.ApplicationPoolDefaults(p => p.ProcessModel(m => m.IdleTimeout(null)));

            var model = config.Root.Element("system.applicationHost").Element("applicationPools").Element("applicationPoolDefaults").Element("processModel");
            Assert.Null(model.Attribute("idleTimeout"));
        }

        [Fact]
        public void GlobalModules_Add_writes_the_module_name_and_its_image()
        {
            var config = NewConfig();

            new AppHostConfigurator(config).SystemWebServer(s => s.GlobalModules(g => g.Add("MyModule", @"C:\Modules\My.dll")));

            var module = config.Root.Element("system.webServer").Element("globalModules").Elements("add").Last();
            Assert.Equal("MyModule", (string)module.Attribute("name"));
            Assert.Equal(@"C:\Modules\My.dll", (string)module.Attribute("image"));
        }

        [Fact]
        public void GlobalModules_Remove_and_Clear()
        {
            var config = NewConfig();
            var modules = config.Root.Element("system.webServer").Element("globalModules");

            new AppHostConfigurator(config).SystemWebServer(s => s.GlobalModules(g => g
                .Add("MyModule", @"C:\Modules\My.dll")
                .Remove("StaticFileModule")));
            Assert.Equal("MyModule", (string)Assert.Single(modules.Elements("add")).Attribute("name"));

            new AppHostConfigurator(config).SystemWebServer(s => s.GlobalModules(g => g.Clear()));
            Assert.Empty(modules.Elements());
        }

    }

}
