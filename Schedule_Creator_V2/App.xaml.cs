using System.Configuration;
using System.Data;
using System.Windows;
using Schedule_Creator_V2;
using System.Threading;
using Schedule_Creator_V2.Services.Email;

namespace Schedule_Creator_V2
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            var splash = new SplashScreen("/Images/Logo.png");
            splash.Show(true);
            base.OnStartup(e);
            _ = Task.Run(TemporaryEmailDrafts.CleanupExpired);
            Thread.Sleep(1000);
        }
    }
}
