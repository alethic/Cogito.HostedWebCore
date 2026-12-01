using System;
using System.Xml.Linq;

using Xunit;

namespace Cogito.Web.Configuration.Tests
{

    public class SystemWebServerTests
    {

        /// <summary>
        /// Applies the configuration to an empty Web.config and returns its system.webServer element.
        /// </summary>
        static XElement SystemWebServer(Action<WebSystemWebServerConfigurator> configure)
        {
            var config = new XDocument(new XElement("configuration"));
            new WebConfigurator(config).SystemWebServer(configure);
            return config.Root.Element("system.webServer");
        }

        [Fact]
        public void Asp_limits_write_time_spans_in_the_format_IIS_reads()
        {
            var limits = SystemWebServer(s => s.Asp(a => a.Limits(l => l
                .QueueConnectionTestTime(TimeSpan.FromSeconds(3))
                .QueueTimeout(TimeSpan.FromSeconds(90))
                .ScriptTimeout(TimeSpan.FromMinutes(2))))).Element("asp").Element("limits");

            Assert.Equal("00:00:03", (string)limits.Attribute("queueConnectionTestTime"));
            Assert.Equal("00:01:30", (string)limits.Attribute("queueTimeout"));
            Assert.Equal("00:02:00", (string)limits.Attribute("scriptTimeout"));
        }

        [Fact]
        public void Asp_limits_write_numbers_and_remove_nulls()
        {
            var server = SystemWebServer(s => s.Asp(a => a.Limits(l => l
                .BufferingLimit(4194304)
                .ScriptTimeout(TimeSpan.FromMinutes(2)))));

            new WebSystemWebServerConfigurator(server).Asp(a => a.Limits(l => l.ScriptTimeout(null)));

            var limits = server.Element("asp").Element("limits");
            Assert.Equal("4194304", (string)limits.Attribute("bufferingLimit"));
            Assert.Null(limits.Attribute("scriptTimeout"));
        }

        [Fact]
        public void Asp_session_timeout_is_written_in_the_format_IIS_reads()
        {
            var session = SystemWebServer(s => s.Asp(a => a.Session(x => x.Timeout(TimeSpan.FromMinutes(20))))).Element("asp").Element("session");

            Assert.Equal("00:20:00", (string)session.Attribute("timeout"));
        }

        [Fact]
        public void Asp_writes_lowercase_booleans_and_numbers()
        {
            var asp = SystemWebServer(s => s.Asp(a => a
                .EnableParentPaths(true)
                .ScriptErrorSentToBrowser(false)
                .CodePage(65001))).Element("asp");

            Assert.Equal("true", (string)asp.Attribute("enableParentPaths"));
            Assert.Equal("false", (string)asp.Attribute("scriptErrorSentToBrowser"));
            Assert.Equal("65001", (string)asp.Attribute("codePage"));
        }

        [Fact]
        public void HttpCompression_sets_the_directory()
        {
            var compression = SystemWebServer(s => s.HttpCompression(c => c.Directory(@"D:\Temp\Compression"))).Element("httpCompression");

            Assert.Equal(@"D:\Temp\Compression", (string)compression.Attribute("directory"));
        }

    }

}
