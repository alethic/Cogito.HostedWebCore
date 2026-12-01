using System;
using System.Linq;
using System.Xml.Linq;

using Xunit;

namespace Cogito.IIS.Configuration.Tests
{

    public class AppHostSiteConfiguratorTests
    {

        static XElement NewSite() => new XElement("site", new XAttribute("name", "Site1"), new XAttribute("id", 1));

        static string[] Bindings(XElement site) => site
            .Elements("bindings")
            .Elements("binding")
            .Select(i => $"{(string)i.Attribute("protocol")} {(string)i.Attribute("bindingInformation")}")
            .ToArray();

        [Fact]
        public void AddHttpBinding_binds_all_addresses_on_the_port_for_the_host()
        {
            var site = NewSite();

            new AppHostSiteConfigurator(site)
                .AddHttpBinding("localhost", 8080)
                .AddHttpsBinding("example.com", 8443);

            Assert.Equal(new[] { "http *:8080:localhost", "https *:8443:example.com" }, Bindings(site));
        }

        [Theory]
        [InlineData(0)]
        [InlineData(65536)]
        public void AddHttpBinding_rejects_a_port_out_of_range(int port)
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new AppHostSiteConfigurator(NewSite()).AddHttpBinding("localhost", port));
        }

        [Fact]
        public void AddBindings_adds_each_binding()
        {
            var site = NewSite();

            new AppHostSiteConfigurator(site).AddBindings(new[]
            {
                new BindingData("http", "*:80:"),
                new BindingData("net.tcp", "808:*"),
            });

            Assert.Equal(new[] { "http *:80:", "net.tcp 808:*" }, Bindings(site));
        }

        [Fact]
        public void RemoveBindings_removes_all_or_one_protocol()
        {
            var site = NewSite();
            var configurator = new AppHostSiteConfigurator(site)
                .AddHttpBinding("localhost", 80)
                .AddHttpsBinding("localhost", 443);

            configurator.RemoveBindings("https");
            Assert.Equal(new[] { "http *:80:localhost" }, Bindings(site));

            configurator.RemoveBindings();
            Assert.Empty(Bindings(site));
        }

        [Fact]
        public void Application_and_VirtualDirectory_are_added_once_per_path()
        {
            var site = NewSite();

            new AppHostSiteConfigurator(site)
                .Application("/", a => a.VirtualDirectory("/").VirtualDirectory("/"))
                .Application("/", a => a.VirtualDirectory("/assets"));

            var application = Assert.Single(site.Elements("application"));
            Assert.Equal(new[] { "/", "/assets" }, application.Elements("virtualDirectory").Select(i => (string)i.Attribute("path")).ToArray());
        }

        [Fact]
        public void Application_PreloadEnabled_writes_lowercase_booleans()
        {
            var site = NewSite();
            var configurator = new AppHostSiteConfigurator(site);

            configurator.Application("/", a => a.PreloadEnabled(true));
            Assert.Equal("true", (string)site.Element("application").Attribute("preloadEnabled"));

            configurator.Application("/", a => a.PreloadEnabled(null));
            Assert.Null(site.Element("application").Attribute("preloadEnabled"));
        }

        [Fact]
        public void SetName_rejects_a_blank_name()
        {
            Assert.Throws<ArgumentException>(() => new AppHostSiteConfigurator(NewSite()).SetName(" "));
        }

        [Fact]
        public void UseFailedRequestLogging_replaces_the_previous_setting()
        {
            var site = NewSite();

            new AppHostSiteConfigurator(site)
                .UseFailedRequestLogging(@"D:\Logs\A")
                .UseFailedRequestLogging(@"D:\Logs\B");

            var logging = Assert.Single(site.Elements("traceFailedRequestsLogging"));
            Assert.Equal("true", (string)logging.Attribute("enabled"));
            Assert.Equal(@"D:\Logs\B", (string)logging.Attribute("directory"));
        }

    }

}
