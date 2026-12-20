using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

using Microsoft.AspNet.Identity;
using Microsoft.AspNet.Identity.Owin;
using Microsoft.Owin;
using Microsoft.Owin.Security.Cookies;
using Microsoft.Owin.Security.Google;

using Owin;

using RentalsNet.Models;

namespace RentalsNet
{
    public partial class Startup
    {
        public void ConfigureAuth(IAppBuilder app)
        {
            _ = app.CreatePerOwinContext(ApplicationDbContext.Create);
            _ = app.CreatePerOwinContext<ApplicationUserManager>(ApplicationUserManager.Create);
            _ = app.CreatePerOwinContext<ApplicationSignInManager>(ApplicationSignInManager.Create);

            var hd = (RentalHouses)HttpRuntime.Cache.Get("housedata") ?? Helpers.Global.HouseData();
            app.UseCookieAuthentication(new CookieAuthenticationOptions
            {
                AuthenticationType = DefaultAuthenticationTypes.ApplicationCookie,
                LoginPath = new PathString("/Account/Login"),
                CookieName = hd.ServerPath.TrimStart('/') + ".Auth",
                CookieSecure = CookieSecureOption.SameAsRequest,
                ExpireTimeSpan = TimeSpan.FromDays(15),
                SlidingExpiration = true,
                Provider = new CookieAuthenticationProvider
                {
                    OnValidateIdentity = SecurityStampValidator.OnValidateIdentity<ApplicationUserManager, ApplicationUser>(
                         validateInterval: TimeSpan.FromMinutes(30),
                         regenerateIdentity: (manager, user) => user.GenerateUserIdentityAsync(manager))
                }
            });
            app.UseExternalSignInCookie(DefaultAuthenticationTypes.ExternalCookie);

            app.UseTwoFactorSignInCookie(DefaultAuthenticationTypes.TwoFactorCookie, TimeSpan.FromMinutes(5));

            app.UseTwoFactorRememberBrowserCookie(DefaultAuthenticationTypes.TwoFactorRememberBrowserCookie);

            var third = (List<RentalThirdPartyData>)HttpRuntime.Cache.Get("3_data") ?? Helpers.Global.ThirdParty();
            var microsoftIdentity = third.Any(x => x.Partner == "MICROSOFT_IDENTITY") ?
                third.FirstOrDefault(x => x.Partner == "MICROSOFT_IDENTITY") : null;

            if (microsoftIdentity != null)
            {
                _ = app.UseMicrosoftAccountAuthentication(
                    clientId: microsoftIdentity?.confirmUrl ?? "",
                    clientSecret: microsoftIdentity?.secret ?? "");
            }

            //app.UseTwitterAuthentication(
            //   consumerKey: "",
            //   consumerSecret: "");

            var facebookIdentity = third.Any(x => x.Partner == "FACEBOOK_IDENTITY") ? third.FirstOrDefault(x => x.Partner == "FACEBOOK_IDENTITY") : null;
            if (facebookIdentity != null)
            {
                _ = app.UseFacebookAuthentication(
                appId: facebookIdentity?.confirmUrl ?? "",
                appSecret: facebookIdentity?.secret ?? "");
            }

            var googleIdentity = third.Any(x => x.Partner == "GOOGLE_IDENTITY") ? third.FirstOrDefault(x => x.Partner == "GOOGLE_IDENTITY") : null;
            if (googleIdentity != null)
            {
                _ = app.UseGoogleAuthentication(new GoogleOAuth2AuthenticationOptions()
                {
                    ClientId = googleIdentity?.confirmUrl ?? "",
                    ClientSecret = googleIdentity?.secret ?? ""
                });
            }
        }
    }
}