using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace BackupFoldersRAR
{
    internal static class Program
    {
        /// <summary>
        /// The main entry point for the application.
        /// With no arguments the WinForms user interface is shown, with any
        /// argument the text menu is started instead.
        /// </summary>
        [STAThread]
        private static void Main(string[] args)
        {
            if (args.Length == 0)
            {
                Application.SetHighDpiMode(HighDpiMode.SystemAware);
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new frmMain());
            }
            else
            {
                if (NativeMethods.GetConsoleWindow() == IntPtr.Zero)
                    NativeMethods.AllocConsole();

                try
                {
                    Console.OutputEncoding = Encoding.UTF8;
                }
                catch
                {
                    // Not possible when the output is redirected to a pipe.
                }

                Environment.ExitCode = ConsoleMenu.Run();
            }
        }
    }

    internal static class NativeMethods
    {
        [DllImport("kernel32.dll")]
        internal static extern bool AllocConsole();

        [DllImport("kernel32.dll")]
        internal static extern IntPtr GetConsoleWindow();
    }
}
