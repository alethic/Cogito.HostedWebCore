using System;
using System.Xml.Linq;

using Xunit;

namespace Cogito.Web.Configuration.Tests
{

    public class WebConfiguratorTests
    {

        static XDocument NewConfig() => new XDocument(new XElement("configuration"));

        [Fact]
        public void Constructor_rejects_null()
        {
            Assert.Throws<ArgumentNullException>(() => new WebConfigurator((XElement)null));
            Assert.Throws<ArgumentNullException>(() => new WebConfigurator((XDocument)null));
        }

        [Fact]
        public void Location_adds_one_element_per_path_and_reuses_it()
        {
            var config = NewConfig();

            new WebConfigurator(config)
                .Location("api", l => { })
                .Location("api", l => { });

            var location = Assert.Single(config.Root.Elements("location"));
            Assert.Equal("api", (string)location.Attribute("path"));
        }

        [Fact]
        public void Location_sets_and_clears_allowOverride()
        {
            var config = NewConfig();
            var web = new WebConfigurator(config);

            web.Location("api", false, null);
            Assert.Equal("false", (string)config.Root.Element("location").Attribute("allowOverride"));

            web.Location("api", null, null);
            Assert.Null(config.Root.Element("location").Attribute("allowOverride"));
        }

        [Fact]
        public void Location_without_a_path_has_no_path_attribute()
        {
            var config = NewConfig();

            new WebConfigurator(config).Location(l => { });

            Assert.Null(Assert.Single(config.Root.Elements("location")).Attribute("path"));
        }

        [Fact]
        public void Location_configures_its_own_sections()
        {
            var config = NewConfig();

            new WebConfigurator(config).Location("api", l => l
                .SystemWeb(w => w
                    .HttpRuntime(r => r.MaxRequestLength(1024))));

            Assert.Equal("1024", (string)config.Root.Element("location").Element("system.web").Element("httpRuntime").Attribute("maxRequestLength"));
            Assert.Null(config.Root.Element("system.web"));
        }

        [Fact]
        public void Sections_are_created_once_and_reused()
        {
            var config = NewConfig();

            new WebConfigurator(config)
                .SystemWeb(w => { })
                .SystemWeb(w => { })
                .SystemWebServer(s => { })
                .SystemWebServer(s => { });

            Assert.Single(config.Root.Elements("system.web"));
            Assert.Single(config.Root.Elements("system.webServer"));
        }

        [Fact]
        public void Configure_rejects_a_blank_element_name()
        {
            Assert.Throws<ArgumentException>(() => new WebConfigurator(NewConfig()).Configure(" ", e => { }));
        }

    }

}
