using System;
using System.IO;
using System.Xml.Linq;

using Xunit;

namespace Cogito.IIS.Configuration.Tests
{

    public class AppHostVirtualDirectoryConfiguratorTests
    {

        static string PhysicalPath(string path)
        {
            var element = new XElement("virtualDirectory");
            new AppHostVirtualDirectoryConfigurator(element).UsePhysicalPath(path);
            return (string)element.Attribute("physicalPath");
        }

        [Fact]
        public void A_relative_path_resolves_from_the_application_base_directory()
        {
            Assert.Equal(Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "wwwroot")), PhysicalPath("wwwroot"));
        }

        [Fact]
        public void An_absolute_path_is_kept()
        {
            var path = Path.Combine(Path.GetTempPath(), "site");

            Assert.Equal(path, PhysicalPath(path));
        }

        [Fact]
        public void A_path_rooted_by_an_environment_variable_is_kept_for_IIS_to_expand()
        {
            Environment.SetEnvironmentVariable("COGITO_HOSTEDWEBCORE_TEST_ROOT", Path.GetTempPath());

            Assert.Equal("%COGITO_HOSTEDWEBCORE_TEST_ROOT%site", PhysicalPath("%COGITO_HOSTEDWEBCORE_TEST_ROOT%site"));
        }

        [Fact]
        public void A_blank_path_is_rejected()
        {
            Assert.Throws<ArgumentException>(() => PhysicalPath(" "));
        }

    }

}
