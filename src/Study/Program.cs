using System;
using System.Windows;
using PlanResearch.Core;

namespace PlanResearch.Study
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            app.DispatcherUnhandledException += (s, e) =>
            {
                e.Handled = true;
                MessageBox.Show("Something went wrong. Your study file was not changed.\n\n" + e.Exception.Message, ToolInfo.Name, MessageBoxButton.OK, MessageBoxImage.Warning);
            };
            var w = new StudyWindow();
            if (args.Length == 1 && args[0] == "--demo") w.OpenDemo();
            else if (args.Length == 1) w.OpenFile(args[0]);
            return app.Run(w);
        }
    }
}
