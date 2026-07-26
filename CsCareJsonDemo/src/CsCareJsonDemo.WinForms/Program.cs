using System;
using System.Windows.Forms;
using CsCareJsonDemo.WinForms.Forms;

namespace CsCareJsonDemo.WinForms
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new frmDemoPhieuChamSoc());
        }
    }
}
