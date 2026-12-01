using System;
using System.Xml.Linq;

using Xunit;

namespace Cogito.Web.Configuration.Tests
{

    public class SystemWebTests
    {

        /// <summary>
        /// Applies the configuration to an empty Web.config and returns its system.web element.
        /// </summary>
        static XElement SystemWeb(Action<WebSystemWebConfigurator> configure)
        {
            var config = new XDocument(new XElement("configuration"));
            new WebConfigurator(config).SystemWeb(configure);
            return config.Root.Element("system.web");
        }

        [Fact]
        public void Compilation_sets_and_removes_the_temp_directory()
        {
            var web = SystemWeb(w => w.Compilation(c => c.TempDirectory(@"D:\Temp\ASP.NET")));
            Assert.Equal(@"D:\Temp\ASP.NET", (string)web.Element("compilation").Attribute("tempDirectory"));

            new WebSystemWebConfigurator(web).Compilation(c => c.TempDirectory(null));
            Assert.Null(web.Element("compilation").Attribute("tempDirectory"));
        }

        [Fact]
        public void HttpRuntime_RequestLengthDiskThreshold_writes_its_own_attribute()
        {
            var runtime = SystemWeb(w => w.HttpRuntime(r => r.RequestLengthDiskThreshold(256))).Element("httpRuntime");

            Assert.Equal("256", (string)runtime.Attribute("requestLengthDiskThreshold"));
            Assert.Null(runtime.Attribute("relaxedUrlToFileSystemMapping"));
        }

        [Fact]
        public void HttpRuntime_writes_numbers_and_booleans()
        {
            var runtime = SystemWeb(w => w.HttpRuntime(r => r
                .MaxRequestLength(102400)
                .ExecutionTimeout(300)
                .EnableVersionHeader(false))).Element("httpRuntime");

            Assert.Equal("102400", (string)runtime.Attribute("maxRequestLength"));
            Assert.Equal("300", (string)runtime.Attribute("executionTimeout"));
            Assert.Equal("false", (string)runtime.Attribute("enableVersionHeader"));
        }

        [Fact]
        public void HttpRuntime_null_removes_the_attribute()
        {
            var web = SystemWeb(w => w.HttpRuntime(r => r.MaxRequestLength(1024)));

            new WebSystemWebConfigurator(web).HttpRuntime(r => r.MaxRequestLength(null));

            Assert.Null(web.Element("httpRuntime").Attribute("maxRequestLength"));
        }

        [Theory]
        [InlineData(20, "20")]
        [InlineData(1, "1")]
        public void SessionState_Timeout_takes_minutes(int minutes, string expected)
        {
            var state = SystemWeb(w => w.SessionState(s => s.Timeout(minutes))).Element("sessionState");

            Assert.Equal(expected, (string)state.Attribute("timeout"));
        }

        [Fact]
        public void SessionState_Timeout_from_a_TimeSpan_writes_minutes()
        {
            var state = SystemWeb(w => w.SessionState(s => s.Timeout(TimeSpan.FromHours(1)))).Element("sessionState");

            Assert.Equal("60", (string)state.Attribute("timeout"));
        }

        [Fact]
        public void SessionState_writes_enums_by_name_and_sql_timeouts_in_seconds()
        {
            var state = SystemWeb(w => w.SessionState(s => s
                .Mode(WebSystemWebSessionStateMode.SQLServer)
                .SqlCommandTimeout(30)
                .SqlConnectionRetryInterval(TimeSpan.FromMinutes(1))
                .Cookieless(WebSystemWebSessionStateCookieless.UseCookies)
                .CookieSameSite(WebSystemWebSessionStateCookieSameSite.Lax))).Element("sessionState");

            Assert.Equal("SQLServer", (string)state.Attribute("mode"));
            Assert.Equal("30", (string)state.Attribute("sqlCommandTimeout"));
            Assert.Equal("60", (string)state.Attribute("sqlConnectionRetryInterval"));
            Assert.Equal("UseCookies", (string)state.Attribute("cookieless"));
            Assert.Equal("Lax", (string)state.Attribute("cookieSameSite"));
        }

    }

}
