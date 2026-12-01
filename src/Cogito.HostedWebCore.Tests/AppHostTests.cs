using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

using Xunit;

namespace Cogito.HostedWebCore.Tests
{

    /// <summary>
    /// Starts the real IIS Hostable Web Core. The core can be started again in the same process, but ASP.NET cannot:
    /// once it has served a request, a later activation answers every managed request with a 500 from
    /// AspNetInitClrHostFailureModule. So only <see cref="Runs_aspx_pages_and_follows_edits_to_the_site"/> uses ASP.NET,
    /// and the rest serve static files.
    /// </summary>
    [Collection(HostedWebCoreCollection.Name)]
    public class AppHostTests
    {

        [HostedWebCoreFact]
        public void Serves_static_files()
        {
            using (var site = new TestSite())
            using (var host = site.Builder().Build())
            {
                host.Start();

                Assert.True(AppServer.IsActivated);
                Assert.Equal("static-v1", site.Get("test.html"));
            }

            Assert.False(AppServer.IsActivated);
        }

        [HostedWebCoreFact]
        public void Stop_removes_the_files_it_wrote()
        {
            using (var site = new TestSite())
            {
                var host = site.Builder().Build();
                host.Start();
                Assert.True(File.Exists(site.WebConfigPath));
                Assert.True(File.Exists(site.AppConfigPath));

                host.Stop();

                Assert.False(AppServer.IsActivated);
                Assert.False(File.Exists(site.WebConfigPath));
                Assert.False(File.Exists(site.AppConfigPath));
            }
        }

        [HostedWebCoreFact]
        public void A_second_host_is_refused_without_disturbing_the_first()
        {
            using (var site = new TestSite())
            using (var first = site.Builder().Build())
            {
                first.Start();

                // the second host would write to the same files as the first
                var second = site.Builder().Build();
                Assert.Throws<AppHostException>(() => second.Start());
                Assert.True(File.Exists(site.WebConfigPath));
                Assert.True(File.Exists(site.AppConfigPath));
                Assert.Equal("static-v1", site.Get("test.html"));

                // disposing the host that never started leaves the first running
                second.Dispose();
                Assert.True(AppServer.IsActivated);
                Assert.Equal("static-v1", site.Get("test.html"));
            }
        }

        [HostedWebCoreFact]
        public void An_abandoned_host_does_not_stop_the_running_one()
        {
            using (var site = new TestSite())
            using (var host = site.Builder().Build())
            {
                host.Start();

                Abandon(site);
                GC.Collect();
                GC.WaitForPendingFinalizers();
                GC.Collect();

                Assert.True(AppServer.IsActivated);
                Assert.Equal("static-v1", site.Get("test.html"));
            }
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Abandon(TestSite site) => site.Builder().Build();

        [HostedWebCoreFact]
        public void A_failing_started_hook_leaves_nothing_running()
        {
            using (var site = new TestSite())
            {
                var host = site.Builder().OnStarted(h => throw new InvalidOperationException("hook failed")).Build();

                var e = Assert.Throws<InvalidOperationException>(() => host.Start());

                Assert.Equal("hook failed", e.Message);
                Assert.False(AppServer.IsActivated);
                Assert.False(File.Exists(site.WebConfigPath));
                Assert.False(File.Exists(site.AppConfigPath));
            }
        }

        [HostedWebCoreFact]
        public void Stop_leaves_a_root_web_config_it_did_not_write()
        {
            var previous = AppServer.RootWebConfigPath;

            using (var site = new TestSite())
            {
                // stands in for the machine's own root Web.config
                var machine = Path.Combine(site.Root, "machine.Web.config");
                File.Copy(TestSite.TemplateWebConfig, machine);
                AppServer.RootWebConfigPath = machine;

                try
                {
                    using (var host = site.Builder(configureWeb: false).Build())
                    {
                        host.Start();
                        Assert.Equal("static-v1", site.Get("test.html"));
                    }

                    Assert.True(File.Exists(machine));
                    Assert.False(File.Exists(site.AppConfigPath));
                }
                finally
                {
                    AppServer.RootWebConfigPath = previous;
                }
            }
        }

        [HostedWebCoreFact]
        public void Starts_from_the_machine_root_web_config()
        {
            using (var site = new TestSite())
            using (var host = new AppHostBuilder()
                .SetWebConfigPath(site.WebConfigPath)
                .SetAppConfigPath(site.AppConfigPath)
                .ConfigureWeb(site.ConfigureCompilation)
                .ConfigureApp(TestSite.TemplateAppConfig, site.ConfigureSite)
                .Build())
            {
                host.Start();

                Assert.Equal("static-v1", site.Get("test.html"));
            }
        }

        [HostedWebCoreFact]
        public void Starts_again_after_stopping()
        {
            using (var site = new TestSite())
            {
                using (var first = site.Builder().Build())
                {
                    first.Start();
                    Assert.Equal("static-v1", site.Get("test.html"));
                }

                using (var second = site.Builder().Build())
                {
                    second.Start();
                    Assert.Equal("static-v1", site.Get("test.html"));
                }
            }
        }

        [HostedWebCoreFact]
        public void Runs_aspx_pages_and_follows_edits_to_the_site()
        {
            using (var site = new TestSite())
            using (var host = site.Builder().Build())
            {
                host.Start();
                var first = site.GetUntil("page.aspx", r => r.StartsWith("v1|"));
                Assert.StartsWith("v1|", first);
                var domain = first.Substring("v1|".Length);

                // a static file is served fresh
                site.WriteFile("test.html", "static-v2");
                Assert.Equal("static-v2", site.GetUntil("test.html", r => r == "static-v2"));

                // a page is recompiled in the same AppDomain
                site.WritePage("v2");
                Assert.Equal("v2|" + domain, site.GetUntil("page.aspx", r => r.StartsWith("v2|")));

                // a Web.config change restarts the application in a new AppDomain
                site.WriteFile("web.config", "<?xml version=\"1.0\"?><configuration><appSettings><add key=\"k\" value=\"1\" /></appSettings></configuration>");
                var restarted = site.GetUntil("page.aspx", r => r.StartsWith("v2|") && r != "v2|" + domain);
                Assert.StartsWith("v2|", restarted);
                Assert.NotEqual("v2|" + domain, restarted);
            }
        }

        [HostedWebCoreFact]
        public async Task RunAsync_stops_promptly_when_cancelled()
        {
            using (var site = new TestSite())
            using (var cancellation = new CancellationTokenSource())
            {
                var run = site.Builder().Build().RunAsync(cancellation.Token);
                Assert.Equal("static-v1", site.GetUntil("test.html", r => r == "static-v1"));

                var stopwatch = Stopwatch.StartNew();
                cancellation.Cancel();

                Assert.Same(run, await Task.WhenAny(run, Task.Delay(TimeSpan.FromSeconds(30))));
                Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(4), $"took {stopwatch.Elapsed}");
                Assert.False(AppServer.IsActivated);
            }
        }

    }

}
