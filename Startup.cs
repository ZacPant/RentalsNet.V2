using Microsoft.Owin;

using Owin;

[assembly: OwinStartup(typeof(RentalsNet.Startup))]
namespace RentalsNet
{
    public partial class Startup
    {
        public void Configuration(IAppBuilder app)
        {
            ConfigureAuth(app);
        }
    }
}
