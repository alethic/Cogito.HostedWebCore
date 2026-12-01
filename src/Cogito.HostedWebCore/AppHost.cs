using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

using Microsoft.Extensions.Logging;

namespace Cogito.HostedWebCore
{

    /// <summary>
    /// Provides hosting of the IIS pipeline.
    /// </summary>
    public class AppHost :
        IDisposable
    {

        readonly static object sync = new object();
        readonly XDocument rootWebConfig;
        readonly XDocument appHostConfig;
        readonly IList<Action<AppHost>> onStartedHooks;
        readonly IList<Action<AppHost>> onStoppedHooks;
        readonly ILogger logger;

        bool started;
        string writtenRootWebConfigPath;
        string writtenAppHostConfigPath;

        /// <summary>
        /// Initializes a new instance.
        /// </summary>
        /// <param name="rootWebConfig"></param>
        /// <param name="appHostConfig"></param>
        /// <param name="onStartedHooks"></param>
        /// <param name="onStoppedHooks"></param>
        /// <param name="logger"></param>
        internal AppHost(
            XDocument rootWebConfig,
            XDocument appHostConfig,
            IList<Action<AppHost>> onStartedHooks = null,
            IList<Action<AppHost>> onStoppedHooks = null,
            ILogger logger = null)
        {
            this.rootWebConfig = rootWebConfig;
            this.appHostConfig = appHostConfig;
            this.onStartedHooks = onStartedHooks;
            this.onStoppedHooks = onStoppedHooks;
            this.logger = logger;
        }

        /// <summary>
        /// Desired path of the temporary Web.config file.
        /// </summary>
        public string TemporaryRootWebConfigPath { get; set; } = Path.Combine(Path.GetTempPath(), Process.GetCurrentProcess().Id + ".Web.config");

        /// <summary>
        /// Desired path of the temporary ApplicationHost.config file.
        /// </summary>
        public string TemporaryApplicationHostConfigPath { get; set; } = Path.Combine(Path.GetTempPath(), Process.GetCurrentProcess().Id + ".ApplicationHost.config");

        /// <summary>
        /// The root Web.config this host writes when it starts, or <c>null</c> to use <see cref="AppServer.RootWebConfigPath"/> as it is.
        /// </summary>
        internal XDocument RootWebConfig => rootWebConfig;

        /// <summary>
        /// The ApplicationHost.config this host writes when it starts.
        /// </summary>
        internal XDocument AppHostConfig => appHostConfig;

        /// <summary>
        /// Starts the web host.
        /// </summary>
        public void Start()
        {
            lock (sync)
            {
                // check before writing anything, so a refused start leaves the running host's files alone
                if (started || AppServer.IsActivated)
                    throw new AppHostException("AppHost is already activated within this process.");

                try
                {
                    if (rootWebConfig != null)
                    {
                        writtenRootWebConfigPath = SaveConfig(rootWebConfig, TemporaryRootWebConfigPath, nameof(TemporaryRootWebConfigPath), "web host");
                        AppServer.RootWebConfigPath = writtenRootWebConfigPath;
                    }

                    if (appHostConfig != null)
                    {
                        writtenAppHostConfigPath = SaveConfig(appHostConfig, TemporaryApplicationHostConfigPath, nameof(TemporaryApplicationHostConfigPath), "app host");
                        AppServer.ApplicationHostConfigPath = writtenAppHostConfigPath;
                    }

                    LogStart();
                    AppServer.Start();
                    started = true;

                    // invoke the on-started hooks
                    foreach (var h in onStartedHooks ?? Enumerable.Empty<Action<AppHost>>())
                        h?.Invoke(this);
                }
                catch
                {
                    // undo a partial start: stop the server if this instance started it, then remove the files it wrote
                    if (started)
                    {
                        try
                        {
                            AppServer.Stop();
                        }
                        catch (Exception e)
                        {
                            logger?.LogWarning(e, "Unable to stop AppHost after a failed start.");
                        }

                        started = false;
                    }

                    TryRemoveConfigFiles();
                    throw;
                }
            }
        }

        /// <summary>
        /// Saves a configuration document to the given path, and returns the path.
        /// </summary>
        /// <param name="config"></param>
        /// <param name="path"></param>
        /// <param name="propertyName"></param>
        /// <param name="description"></param>
        /// <returns></returns>
        static string SaveConfig(XDocument config, string path, string propertyName, string description)
        {
            if (string.IsNullOrEmpty(path))
                throw new AppHostException($"{propertyName} must be set to write the {description} configuration.");

            try
            {
                config.Save(path);
                return path;
            }
            catch (IOException e)
            {
                throw new AppHostException($"Unable to save {description} configuration.", e);
            }
        }

        /// <summary>
        /// Prints out a summary of the application.
        /// </summary>
        void LogStart()
        {
            if (logger != null && appHostConfig != null)
                foreach (var site in appHostConfig.Root
                        .Elements("system.applicationHost")
                        .Elements("sites")
                        .Elements("site"))
                    LogStartSite(site);
        }

        /// <summary>
        /// Logs information related to a specific site.
        /// </summary>
        /// <param name="xml"></param>
        void LogStartSite(XElement xml)
        {
            var site = new
            {
                Id = (int)xml.Attribute("id"),
                Name = (string)xml.Attribute("name"),
                Applications = xml.Elements("application").Select(application => new
                {
                    Path = (string)application.Attribute("path"),
                    VirtualDirectories = application.Elements("virtualDirectory").Select(virtualDirectory => new
                    {
                        Path = (string)virtualDirectory.Attribute("path"),
                        PhysicalPath = (string)virtualDirectory.Attribute("physicalPath"),
                    }).ToArray(),
                }).ToArray(),
                Bindings = xml.Elements("bindings").Elements("binding").Select(binding => new
                {
                    Protocol = (string)binding.Attribute("protocol"),
                    BindingInformation = (string)binding.Attribute("bindingInformation")
                }).ToArray(),
            };

            // build nice user log message
            var m = new StringBuilder();
            m.AppendLine($"Starting site {site.Name} ({site.Id}):");

            foreach (var binding in site.Bindings)
                m.AppendLine($"    Binding: {binding.Protocol} {binding.BindingInformation}");

            foreach (var application in site.Applications)
            {
                m.AppendLine($"    Application: {application.Path}");

                foreach (var virtualDirectory in application.VirtualDirectories)
                    m.AppendLine($"        Virtual Directory: {virtualDirectory.Path} -> {virtualDirectory.PhysicalPath}");
            }

            // output log with object as data
            logger.LogInformation(m.ToString());
        }

        /// <summary>
        /// Stops the app host.
        /// </summary>
        public void Stop()
        {
            lock (sync)
            {
                // only the instance that started the server may stop it
                if (started == false)
                    return;

                logger?.LogInformation("Stopping AppHost...");

                // if shutdown fails the server may still be running, so its files stay and Stop can be retried
                AppServer.Stop();
                started = false;
                TryRemoveConfigFiles();

                // invoke the on-stopped hooks
                foreach (var h in onStoppedHooks ?? Enumerable.Empty<Action<AppHost>>())
                    h?.Invoke(this);
            }
        }

        /// <summary>
        /// Attempts to remove the temporary configuration files this instance wrote, and only those.
        /// </summary>
        void TryRemoveConfigFiles()
        {
            TryRemoveFile(ref writtenRootWebConfigPath, "web config");
            TryRemoveFile(ref writtenAppHostConfigPath, "application host");
        }

        /// <summary>
        /// Attempts to remove a file this instance wrote, forgetting it once it is gone.
        /// </summary>
        /// <param name="path"></param>
        /// <param name="description"></param>
        void TryRemoveFile(ref string path, string description)
        {
            if (path == null)
                return;

            try
            {
                if (File.Exists(path))
                    File.Delete(path);

                path = null;
            }
            catch (Exception e)
            {
                logger?.LogWarning(e, "Unable to delete temporary {Description} file {Path}.", description, path);
            }
        }

        /// <summary>
        /// Runs the web host until the token is cancelled.
        /// </summary>
        /// <param name="cancellationToken"></param>
        public async Task RunAsync(CancellationToken cancellationToken = default)
        {
            try
            {
                Start();

                while (cancellationToken.IsCancellationRequested == false)
                {
                    await Task.Delay(TimeSpan.FromSeconds(5), cancellationToken);

                    if (AppServer.IsActivated == false)
                        throw new AppHostException("Application host has unexpectedly stopped.");
                }
            }
            catch (OperationCanceledException)
            {
                // ignore
            }
            finally
            {
                Stop();
            }
        }

        /// <summary>
        /// Runs the web host until the token is cancelled.
        /// </summary>
        /// <param name="cancellationToken"></param>
        public void Run(CancellationToken cancellationToken = default)
        {
            Task.Run(() => RunAsync(cancellationToken)).Wait();
        }

        /// <summary>
        /// Stops the web host if this instance started it.
        /// </summary>
        public void Dispose()
        {
            Stop();
        }

    }

}
