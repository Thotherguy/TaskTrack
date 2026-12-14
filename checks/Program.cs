using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using TaskTrack.Data;
void Check(bool ok,string name){
    if (!ok) throw new Exception(name);
    Console.WriteLine("PASS "+name);
}
await using var app = TaskHost.Create(["--environment","Staging","--urls","http://127.0.0.1:0",
    "--ConnectionStrings:DefaultConnection","Server=localhost;Database=Unused;Integrated Security=True",
    "--Logging:LogLevel:Default","Error"]);
using var scope = app.Services.CreateScope();
var services = scope.ServiceProvider;
var id=services.GetRequiredService<IOptions<IdentityOptions>>().Value;
Check(id.SignIn.RequireConfirmedAccount,"Confirmed sign-in required");
Check(id.Password.RequiredLength==12 && id.Password.RequireDigit && id.Password.RequireNonAlphanumeric,"Password policy");
Check(id.Lockout.MaxFailedAccessAttempts==5 && id.Lockout.DefaultLockoutTimeSpan.TotalMinutes==15,"Lockout configuration");
Check(services.GetRequiredService<SignInManager<IdentityUser>>() is AccountSignInManager,"Sign-in handler");
var c=services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
Check(c.Cookie.HttpOnly && c.Cookie.SecurePolicy==CookieSecurePolicy.Always && c.Cookie.SameSite==SameSiteMode.Lax && c.ExpireTimeSpan.TotalMinutes==30,"Hosted cookie policy");
await app.StartAsync();
using var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=new Uri(app.Urls.Single())};
var r=await client.GetAsync("/");
Check(r.IsSuccessStatusCode,"Home page");
Check((await r.Content.ReadAsStringAsync()).Contains("group14-part2"),"Release marker");
Check(r.Headers.GetValues("X-Frame-Options").Single()=="DENY" && r.Headers.GetValues("Content-Security-Policy").Single()=="frame-ancestors 'none'","Frame protection");
Check(r.Headers.Contains("Permissions-Policy") && r.Headers.Contains("X-Content-Type-Options"),"Permissions and content headers");
Check((await client.GetAsync("/Projects")).Headers.Location?.AbsolutePath=="/Identity/Account/Login","Guest projects redirect");
await app.StopAsync();

