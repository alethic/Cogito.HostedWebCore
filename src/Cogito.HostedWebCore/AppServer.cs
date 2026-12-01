using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace Cogito.HostedWebCore
{

    /// <summary>
    /// Provides operations to configure, start and stop the hosted IIS web server.
    /// </summary>
    public static class AppServer
    {

        static readonly object sync = new object();
        static readonly string HWEBCORE = Environment.ExpandEnvironmentVariables(@"%WINDIR%\system32\inetsrv\hwebcore.dll");

        /// <summary>
        /// Initializes the static instance.
        /// </summary>
        static AppServer()
        {
            RootWebConfigPath = DefaultRootWebConfigPath;
            InstanceName = Guid.NewGuid().ToString();
        }

        /// <summary>
        /// Path of the machine's root Web.config for ASP.NET 4, matching the bitness of this process. ASP.NET runs on
        /// .NET Framework even when the host does not, so this is the .NET Framework's file on every target.
        /// </summary>
        internal static string DefaultRootWebConfigPath =>
            Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.Windows),
                "Microsoft.NET",
                Environment.Is64BitProcess ? "Framework64" : "Framework",
                "v4.0.30319",
                "Config",
                "web.config");

        /// <summary>
        /// Path to the applicationHost.config file used to configure the IIS instance. The default value of this
        /// property is a temporary file which can be initialized with the desired file contents.
        /// </summary>
        public static string ApplicationHostConfigPath { get; set; }

        /// <summary>
        /// Path to the Web.config file that serves as the root in the Web.config hierarchy.
        /// </summary>
        public static string RootWebConfigPath { get; set; }

        /// <summary>
        /// Machine-unique instance name.
        /// </summary>
        public static string InstanceName { get; set; }

        /// <summary>
        /// Returns <c>true</c> if the hosted web core is currently activated.
        /// </summary>
        public static bool IsActivated
        {
            get { lock (sync) return HostedWebCoreInternal.IsActivated; }
        }

        /// <summary>
        /// Starts the hosted web server. 
        /// </summary>
        public static void Start()
        {
            lock (sync)
            {
                if (ApplicationHostConfigPath == null || ApplicationHostConfigPath == "")
                    throw new InvalidOperationException("ApplicationHostConfigPath cannot be blank.");
                if (RootWebConfigPath == null || RootWebConfigPath == "")
                    throw new InvalidOperationException("RootWebConfigPath cannot be blank.");
                if (InstanceName == null || InstanceName == "")
                    throw new InvalidOperationException("InstanceName cannot be blank.");
                if (HostedWebCoreInternal.IsActivated)
                    throw new InvalidOperationException("Hostable Web Core is already running.");

                if (File.Exists(HWEBCORE) == false)
                    throw new FileNotFoundException("Unable to find IIS Hostable Web Core entry point. Ensure IIS Hostable Web Core is installed.");
                if (File.Exists(ApplicationHostConfigPath) == false)
                    throw new FileNotFoundException("Cannot find ApplicationHostConfigPath file.");
                if (File.Exists(RootWebConfigPath) == false)
                    throw new FileNotFoundException("Cannot find RootWebConfigPath file.");

                ValidateFilesExist(
                    "configuration/system.webServer/globalModules",
                    XDocument.Load(ApplicationHostConfigPath)
                        .Elements("configuration")
                        .Elements("system.webServer")
                        .Elements("globalModules")
                        .Elements("add")
                        .Select(i => ((string)i.Attribute("name"), (string)i.Attribute("image")))
                        .Where(i => !string.IsNullOrWhiteSpace(i.Item2)));

                ValidateFilesExist(
                    "configuration/system.webServer/isapiFilters",
                    XDocument.Load(ApplicationHostConfigPath)
                        .Elements("configuration")
                        .Elements("system.webServer")
                        .Elements("isapiFilters")
                        .Elements("filter")
                        .Select(i => ((string)i.Attribute("name"), (string)i.Attribute("path")))
                        .Where(i => !string.IsNullOrWhiteSpace(i.Item2)));

                ValidateFilesExist(
                    "configuration/location/system.webServer/handlers",
                    XDocument.Load(ApplicationHostConfigPath)
                        .Elements("configuration")
                        .Elements("location")
                        .Elements("system.webServer")
                        .Elements("handlers")
                        .Elements("add")
                        .Select(i => ((string)i.Attribute("name"), (string)i.Attribute("scriptProcessor")))
                        .Where(i => !string.IsNullOrWhiteSpace(i.Item2)));

                HostedWebCoreInternal.Activate(
                    ApplicationHostConfigPath,
                    RootWebConfigPath,
                    InstanceName);
            }
        }

        /// <summary>
        /// Validate that each of the specified files exists.
        /// </summary>
        /// <param name="category"></param>
        /// <param name="namesAndPaths"></param>
        static void ValidateFilesExist(string category, IEnumerable<(string Name, string Path)> namesAndPaths)
        {
            foreach (var kvp in namesAndPaths)
                if (File.Exists(Environment.ExpandEnvironmentVariables(kvp.Path)) == false)
                    throw new FileNotFoundException($"Validating {category}. Missing file for {kvp.Name}. Ensure required IIS features are installed.", kvp.Path);
        }

        /// <summary>
        /// Stops the hosted web server.
        /// </summary>
        public static void Stop()
        {
            lock (sync)
            {
                if (HostedWebCoreInternal.IsActivated)
                    HostedWebCoreInternal.Shutdown(false);
            }
        }

        /// <summary>
        /// Interacts with the native HWEBCORE library.
        /// </summary>
        static class HostedWebCoreInternal
        {

            static bool isActivated;

            delegate int FnWebCoreActivate([In, MarshalAs(UnmanagedType.LPWStr)]string appHostConfig, [In, MarshalAs(UnmanagedType.LPWStr)]string rootWebConfig, [In, MarshalAs(UnmanagedType.LPWStr)]string instanceName);
            delegate int FnWebCoreShutdown(bool immediate);

            static FnWebCoreActivate WebCoreActivate;
            static FnWebCoreShutdown WebCoreShutdown;

            /// <summary>
            /// Loads the native library on first activation, so asking whether the core is running never needs it,
            /// and a machine without it gets a clear error instead of a type initialization failure.
            /// </summary>
            static void EnsureLoaded()
            {
                if (WebCoreActivate != null)
                    return;

                var hwc = NativeMethods.LoadLibrary(HWEBCORE);
                if (hwc == IntPtr.Zero)
                    throw new AppHostException($"Unable to load the IIS Hostable Web Core from {HWEBCORE}. Ensure the IIS Hostable Web Core feature is installed.", new Win32Exception(Marshal.GetLastWin32Error()));

                WebCoreShutdown = GetExport<FnWebCoreShutdown>(hwc, "WebCoreShutdown");
                WebCoreActivate = GetExport<FnWebCoreActivate>(hwc, "WebCoreActivate");
            }

            /// <summary>
            /// Gets a delegate for a function exported by the native library.
            /// </summary>
            /// <typeparam name="T"></typeparam>
            /// <param name="module"></param>
            /// <param name="name"></param>
            /// <returns></returns>
            static T GetExport<T>(IntPtr module, string name)
            {
                var proc = NativeMethods.GetProcAddress(module, name);
                if (proc == IntPtr.Zero)
                    throw new AppHostException($"The IIS Hostable Web Core at {HWEBCORE} does not export {name}.", new Win32Exception(Marshal.GetLastWin32Error()));

                return Marshal.GetDelegateForFunctionPointer<T>(proc);
            }

            /// <summary>
            /// Specifies if Hostable WebCore ha been activated
            /// </summary>
            public static bool IsActivated => isActivated;

            /// <summary>
            /// Activate the HWC.
            /// </summary>
            /// <param name="appHostConfig">Path to ApplicationHost.config to use</param>
            /// <param name="rootWebConfig">Path to the Root Web.config to use</param>
            /// <param name="instanceName">Name for this instance</param>
            public static void Activate(string appHostConfig, string rootWebConfig, string instanceName)
            {
                EnsureLoaded();

                int hr = WebCoreActivate(appHostConfig, rootWebConfig, instanceName);
                if (hr != 0)
                    Marshal.ThrowExceptionForHR(hr);

                isActivated = true;
            }

            /// <summary>
            /// Shutdown HWC.
            /// </summary>
            public static void Shutdown(bool immediate)
            {
                if (isActivated)
                {
                    int hr = WebCoreShutdown(immediate);
                    if (hr != 0)
                        Marshal.ThrowExceptionForHR(hr);

                    isActivated = false;
                }
            }

            static class NativeMethods
            {

                [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
                internal static extern IntPtr LoadLibrary(string dllname);

                [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
                internal static extern IntPtr GetProcAddress(IntPtr hModule, string procname);

            }

        }

    }

}
