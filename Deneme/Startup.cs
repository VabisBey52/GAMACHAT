using Microsoft.AspNet.SignalR;
using Microsoft.Owin;
using Owin;

// Bu satır çok önemli! Uygulama başladığında bu sınıfın çalışmasını sağlar.
[assembly: OwinStartup(typeof(Deneme.Startup))]

namespace Deneme
{
    public class Startup
    {
        public void Configuration(IAppBuilder app)
        {
            // SignalR hub'larını (/signalr) yoluna bağlar
            GlobalHost.Configuration.MaxIncomingWebSocketMessageSize = 20 * 1024 * 1024;
            app.MapSignalR();
        }
    }
}