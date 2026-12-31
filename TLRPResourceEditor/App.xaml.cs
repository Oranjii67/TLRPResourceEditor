using System;
using System.IO;
using System.Windows;

namespace TLRPResourceEditor
{
    /// <summary>
    /// Interaktionslogik für "App.xaml"
    /// </summary>
    public partial class App
    {
        private int shown;

        public App()
        {
            DispatcherUnhandledException += (s, e) =>
            {
                Report(e.Exception);
                // An error on a page should not cost the changes made so far; an error while opening ends the program.
                e.Handled = MainWindow != null && MainWindow.IsLoaded;
            };
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Write(e.ExceptionObject as Exception);
        }

        private static string LogFile => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "crash_log.txt");

        private void Report(Exception e)
        {
            Write(e);
            if (++shown > 3) return;
            var first = e;
            while (first.InnerException != null) first = first.InnerException;
            MessageBox.Show("Something went wrong in the editor:\n\n" + first.Message + "\n\nDetails are in\n" + LogFile, "The Last Remnant Editor", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private static void Write(Exception e)
        {
            try { File.AppendAllText(LogFile, DateTime.Now + "\r\n" + e + "\r\n\r\n"); }
            catch (Exception) { }
        }
    }
}

//using System;
//using System.CodeDom.Compiler;
//using System.Diagnostics;
//using System.Windows;

//namespace TLRPResourceEditor
//{
//    public partial class App : Application
//    {
//        private bool _contentLoaded;

//        [DebuggerNonUserCode]
//        [GeneratedCode("PresentationBuildTasks", "4.0.0.0")]
//        public void InitializeComponent()
//        {
//            if (!_contentLoaded)
//            {
//                _contentLoaded = true;
//                base.StartupUri = new Uri("MainWindow.xaml", UriKind.Relative);
//                Uri resourceLocator = new Uri("/TLRPResourceEditor;component/app.xaml", UriKind.Relative);
//                Application.LoadComponent(this, resourceLocator);
//            }
//        }

//        [DebuggerNonUserCode]
//        [GeneratedCode("PresentationBuildTasks", "4.0.0.0")]
//        [STAThread]
//        public static void Main()
//        {
//            App app = new App();
//            app.InitializeComponent();
//            app.Run();
//        }
//    }
//}