using System.Web;
using System.Web.Http;
using AdoNetCachedWebApi.App_Start;

namespace AdoNetCachedWebApi
{
    public class WebApiApplication : HttpApplication
    {
        protected void Application_Start()
        {
            GlobalConfiguration.Configure(WebApiConfig.Register);
        }
    }
}
