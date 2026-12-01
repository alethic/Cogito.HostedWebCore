using System.Linq;
using System.Xml.Linq;

using Xunit;

namespace Cogito.Web.Configuration.Tests
{

    public class XElementExtensionsTests
    {

        [Fact]
        public void ElementOrAdd_returns_the_existing_element()
        {
            var existing = new XElement("child");
            var parent = new XElement("parent", existing);

            Assert.Same(existing, parent.ElementOrAdd("child"));
            Assert.Single(parent.Elements("child"));
        }

        [Fact]
        public void ElementOrAdd_adds_a_missing_element()
        {
            var parent = new XElement("parent");

            var child = parent.ElementOrAdd("child");

            Assert.Same(child, Assert.Single(parent.Elements("child")));
        }

        [Fact]
        public void ElementOrAdd_with_a_predicate_adds_when_nothing_matches()
        {
            var parent = new XElement("parent", new XElement("add", new XAttribute("name", "a")));

            var match = parent.ElementOrAdd("add", i => (string)i.Attribute("name") == "a");
            var added = parent.ElementOrAdd("add", i => (string)i.Attribute("name") == "b");

            Assert.Equal("a", (string)match.Attribute("name"));
            Assert.NotSame(match, added);
            Assert.Equal(2, parent.Elements("add").Count());
        }

    }

}
