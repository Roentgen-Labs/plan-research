using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Windows;
using PlanResearch.Core;
using VMS.TPS.Common.Model.API;

// Read only: Eclipse itself then refuses every change that this program would try to make.
[assembly: ESAPIScript(IsWriteable = false)]

namespace PlanResearch.Collector
{
    internal static class Program
    {
        private const string Head = ToolInfo.Name + ", Collector";

        /// <summary>
        /// No window code may stand here. While the window system of .NET loads, it reads the marks of this program, and one of them (ESAPIScript) lies in the files of Eclipse.
        /// So these must be found first, or the program ends without a word.
        /// </summary>
        [STAThread]
        private static int Main(string[] args)
        {
            EsapiFiles.Use(args.Length > 0 ? args[0] : null);
            try { foreach (string part in new[] { "API", "Types" }) Assembly.Load("VMS.TPS.Common.Model." + part); }
            catch (Exception e) when (e is IOException || e is BadImageFormatException)
            {
                // The simple message window of the older window system does not need the files of Eclipse.
                System.Windows.Forms.MessageBox.Show("The Eclipse scripting files were not found.\n\nThis program must run on a computer with Eclipse. If Eclipse is in an unusual place, start the program with the folder behind it, for example:\nPlanResearch.Collector.exe \"E:\\Varian\\RTM\\16.1\\esapi\\API\"", Head);
                return 3;
            }
            return Start(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location));
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Start(string folder)
        {
            var app = new System.Windows.Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += (s, e) => { e.Handled = true; Tell("Something went wrong. Nothing was changed in Eclipse.\n\n" + e.Exception.Message); };
            return Run(app, folder);
        }

        private static void Tell(string text) { MessageBox.Show(text, Head, MessageBoxButton.OK, MessageBoxImage.Warning); }

        /// <summary>Connects to Eclipse and shows the window.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private static int Run(System.Windows.Application app, string folder)
        {
            VMS.TPS.Common.Model.API.Application eclipse;
            try { eclipse = VMS.TPS.Common.Model.API.Application.CreateApplication(); }
            catch (Exception e) { Tell("Eclipse could not be reached.\n\n" + e.Message + "\n\nOn a clinical system, a stand-alone program may have to be approved first. Ask the administrator of Eclipse."); return 3; }
            using (eclipse) return app.Run(new CollectorWindow(eclipse, folder));
        }
    }

    /// <summary>Finds the files of the Eclipse installation. They belong to Varian, so they are not part of this program.</summary>
    internal static class EsapiFiles
    {
        public static void Use(string chosen)
        {
            var folders = new List<string>();
            if (chosen != null) folders.Add(chosen);
            var programs = new List<string> { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles) };
            try { foreach (DriveInfo d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed)) foreach (string p in new[] { "Program Files (x86)", "Program Files" }) programs.Add(Path.Combine(d.Name, p)); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            foreach (string rtm in programs.Distinct(StringComparer.OrdinalIgnoreCase).Select(p => Path.Combine(p, "Varian", "RTM")).Where(Directory.Exists))
                folders.AddRange(Directory.GetDirectories(rtm).OrderByDescending(d => Path.GetFileName(d) == "16.1").ThenByDescending(Number).Select(d => Path.Combine(d, "esapi", "API")).Where(Directory.Exists));
            AppDomain.CurrentDomain.AssemblyResolve += (s, e) =>
            {
                string file = folders.Select(d => Path.Combine(d, new AssemblyName(e.Name).Name + ".dll")).FirstOrDefault(File.Exists);
                return file == null ? null : Assembly.LoadFrom(file);
            };
        }

        private static Version Number(string folder) { Version v; return Version.TryParse(Path.GetFileName(folder), out v) ? v : new Version(0, 0); }
    }
}
