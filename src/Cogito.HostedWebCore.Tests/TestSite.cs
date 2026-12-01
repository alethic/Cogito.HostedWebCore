using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Xml.Linq;

using Cogito.IIS.Configuration;
using Cogito.Web.Configuration;

namespace Cogito.HostedWebCore.Tests
{

    /// <summary>
    /// A throwaway site for the hosted web core: its own folder, a free port, and its own configuration file paths.
    /// </summary>
    sealed class TestSite : IDisposable
    {

        static readonly string Templates = Path.Combine(AppContext.BaseDirectory, "Templates");

        public static string TemplateWebConfig => Path.Combine(Templates, "Web.config");

        public static string TemplateAppConfig => Path.Combine(Templates, "ApplicationHost.config");

        readonly HttpClient http = new HttpClient() { Timeout = TimeSpan.FromSeconds(60) };

        /// <summary>
        /// Initializes a new instance, with a static file and a page that reports its AppDomain.
        /// </summary>
        public TestSite()
        {
            Root = Path.Combine(Path.GetTempPath(), "Cogito.HostedWebCore.Tests", Guid.NewGuid().ToString("N"));
            SiteDirectory = Path.Combine(Root, "site");
            Directory.CreateDirectory(SiteDirectory);
            Directory.CreateDirectory(Path.Combine(Root, "config"));
            WebConfigPath = Path.Combine(Root, "config", "Web.config");
            AppConfigPath = Path.Combine(Root, "config", "ApplicationHost.config");
            Port = FreePort();

            WriteFile("test.html", "static-v1");
            WritePage("v1");
        }

        public string Root { get; }

        public string SiteDirectory { get; }

        public string WebConfigPath { get; }

        public string AppConfigPath { get; }

        public int Port { get; }

        /// <summary>
        /// Returns a builder whose host serves this site on its port, writing its configuration to this site's paths.
        /// </summary>
        /// <param name="configureWeb">Whether to configure a root Web.config, rather than use the one the server already has.</param>
        /// <returns></returns>
        public AppHostBuilder Builder(bool configureWeb = true)
        {
            var builder = new AppHostBuilder()
                .SetWebConfigPath(WebConfigPath)
                .SetAppConfigPath(AppConfigPath)
                .ConfigureApp(TemplateAppConfig, ConfigureSite);

            if (configureWeb)
                builder.ConfigureWeb(TemplateWebConfig, ConfigureCompilation);

            return builder;
        }

        public void ConfigureSite(AppHostConfigurator config)
        {
            RemoveMissingModules(config.Element);

            config.Site(1, s => s
                .RemoveBindings()
                .AddHttpBinding("localhost", Port)
                .Application("/", a => a
                    .VirtualDirectory("/", v => v.UsePhysicalPath(SiteDirectory))));
        }

        /// <summary>
        /// The template comes from a machine with most IIS features installed. Removes what this machine lacks: native
        /// modules whose DLL is missing, with their entries in module lists and handlers, and ISAPI filters and script
        /// processors whose file is missing. The server refuses to start a configuration that names a missing file.
        /// </summary>
        /// <param name="root"></param>
        static void RemoveMissingModules(XElement root)
        {
            bool Missing(string path) => string.IsNullOrWhiteSpace(path) == false && File.Exists(Environment.ExpandEnvironmentVariables(path)) == false;

            var missing = root
                .Elements("system.webServer")
                .Elements("globalModules")
                .Elements("add")
                .Where(i => Missing((string)i.Attribute("image")))
                .ToList();
            var names = new HashSet<string>(missing.Select(i => (string)i.Attribute("name")));
            missing.ForEach(i => i.Remove());

            // native entries in module lists refer to global modules by name; managed entries have a type
            root.Descendants("modules")
                .Elements("add")
                .Where(i => i.Attribute("type") == null && names.Contains((string)i.Attribute("name")))
                .ToList()
                .ForEach(i => i.Remove());

            foreach (var handler in root.Descendants("handlers").Elements("add").ToList())
            {
                if (Missing((string)handler.Attribute("scriptProcessor")))
                {
                    handler.Remove();
                    continue;
                }

                var modules = (string)handler.Attribute("modules");
                if (modules == null)
                    continue;

                var kept = modules.Split(',').Select(i => i.Trim()).Where(i => names.Contains(i) == false).ToArray();
                if (kept.Length == 0)
                    handler.Remove();
                else
                    handler.SetAttributeValue("modules", string.Join(",", kept));
            }

            root.Descendants("isapiFilters")
                .Elements("filter")
                .Where(i => Missing((string)i.Attribute("path")))
                .ToList()
                .ForEach(i => i.Remove());
        }

        public void ConfigureCompilation(WebConfigurator config) => config
            .SystemWeb(w => w
                .Compilation(z => z.TempDirectory(Path.Combine(Root, "aspnet"))));

        public void WriteFile(string name, string content) => File.WriteAllText(Path.Combine(SiteDirectory, name), content);

        /// <summary>
        /// Writes page.aspx, which responds with the version given and the id of the AppDomain running it.
        /// </summary>
        /// <param name="version"></param>
        public void WritePage(string version) => WriteFile("page.aspx", "<%@ Page Language=\"C#\" %>" + version + "|<%= System.AppDomain.CurrentDomain.Id %>");

        public string Get(string path)
        {
            try
            {
                return http.GetStringAsync($"http://localhost:{Port}/{path}").GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                return "ERROR " + e.Message;
            }
        }

        /// <summary>
        /// Requests the path until the response satisfies the condition, or the time runs out, and returns the last response.
        /// </summary>
        public string GetUntil(string path, Func<string, bool> condition, int seconds = 30)
        {
            var stopwatch = Stopwatch.StartNew();
            string response;

            do
            {
                response = Get(path);
                if (condition(response))
                    return response;

                Thread.Sleep(250);
            }
            while (stopwatch.Elapsed < TimeSpan.FromSeconds(seconds));

            return response;
        }

        static int FreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();

            try
            {
                return ((IPEndPoint)listener.LocalEndpoint).Port;
            }
            finally
            {
                listener.Stop();
            }
        }

        public void Dispose()
        {
            http.Dispose();

            // ASP.NET can hold its compilation files for a moment after shutting down; a leftover temp folder is harmless
            try
            {
                Directory.Delete(Root, true);
            }
            catch (IOException)
            {

            }
            catch (UnauthorizedAccessException)
            {

            }
        }

    }

}
