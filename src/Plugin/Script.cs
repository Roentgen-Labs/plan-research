using System;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Interop;
using PlanResearch.Core;
using PlanResearch.EclipseUi;
using PlanResearch.Ui;
using VMS.TPS.Common.Model.API;

// Read only: Eclipse itself then refuses every change that this script would try to make.
[assembly: ESAPIScript(IsWriteable = false)]

namespace VMS.TPS
{
    /// <summary>Compares the open plan with another plan of the same patient. It only looks; it saves nothing at all.</summary>
    public class Script
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        public void Execute(ScriptContext context)
        {
            try
            {
                PlanningItem open = context.PlanSetup ?? (PlanningItem)context.PlanSum;
                if (context.Patient == null || open == null) { MessageBox.Show("Open a patient and a plan first, then start the script again.", ToolInfo.Name); return; }
                var w = new PlanResearch.Plugin.CompareWindow(context.Patient, open);
                IntPtr host = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                if (host != IntPtr.Zero) new WindowInteropHelper(w).Owner = host;
                w.ShowDialog();
            }
            catch (Exception e) { MessageBox.Show("The comparison could not be finished. Nothing was changed.\n\n" + e.Message, ToolInfo.Name); }
        }
    }
}

namespace PlanResearch.Plugin
{
    internal sealed class CompareWindow : Window
    {
        public CompareWindow(Patient patient, PlanningItem open)
        {
            Title = ToolInfo.Name + ": compare two plans";
            Width = 960; Height = 900; Background = Kit.Page; WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Content = Kit.Scroll(new ComparePage(patient, open, new PlanChoice(), "Open plan", "Other plan"));
        }
    }
}
