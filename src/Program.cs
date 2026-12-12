// Make my Web Compressor
// Makes videos and images smaller, on your own computer. Videos become MP4 (H.264 + AAC, with the same
// encoder settings as Make my Web Screen Recorder); images become JPEG, PNG or WebP.
//
// Copyright (C) 2026 shivoulis. Licensed under the GNU General Public License v3 or later; see LICENSE.
//
// This file: entry point and error log.

using System;
using System.IO;
using System.Reflection;
using System.Runtime.Versioning;
using System.Threading;
using System.Windows;

[assembly: AssemblyTitle("Make my Web Compressor")]
[assembly: AssemblyProduct("Make my Web Compressor")]
[assembly: AssemblyDescription("Video and image compressor")]
[assembly: AssemblyCopyright("Copyright (C) 2026 shivoulis. Licensed under the GNU GPL v3 or later.")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]
[assembly: TargetFramework(".NETFramework,Version=v4.8", FrameworkDisplayName = ".NET Framework 4.8")]

namespace MakeMyWebCompressor {

static class Program {
    public const string AppName = "Make my Web Compressor";

    public static string DataDir {
        get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MakeMyWebCompressor"); }
    }

    public static void Log(object error) {
        try {
            Directory.CreateDirectory(DataDir);
            File.AppendAllText(Path.Combine(DataDir, "error.log"), DateTime.Now + "\r\n" + error + "\r\n\r\n");
        } catch { }
    }

    // Files and folders given on the command line (e.g. from Explorer's "Send to" menu) are added to the list.
    [STAThread]
    static void Main(string[] args) {
        System.Windows.Forms.Application.EnableVisualStyles();     // for the folder picker

        FF.FFmpeg = FF.Locate("ffmpeg.exe");
        if (FF.FFmpeg == null) {
            MessageBox.Show("FFmpeg was not found. Please reinstall " + AppName + ".", AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log(e.ExceptionObject); };

        // Lets "await" in the window code resume on the UI thread even before the message loop starts.
        SynchronizationContext.SetSynchronizationContext(
            new System.Windows.Threading.DispatcherSynchronizationContext(System.Windows.Threading.Dispatcher.CurrentDispatcher));

        var app = new Application();
        app.ShutdownMode = ShutdownMode.OnMainWindowClose;
        app.Resources.MergedDictionaries.Add(Theme.Load());
        app.DispatcherUnhandledException += delegate(object s, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e) {
            Log(e.Exception);
            MessageBox.Show("Something went wrong:\n\n" + e.Exception.Message, AppName, MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
        app.Run(new MainWindow(args));
    }
}

}
