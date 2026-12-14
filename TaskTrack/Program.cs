using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using TaskTrack.Data;

var app = TaskHost.Create(args);
using (var scope = app.Services.CreateScope())
    await RoleInitializer.InitializeAsync(scope.ServiceProvider);
await app.RunAsync();

public static class TaskHost
{
    public static WebApplication Create(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
            Args = args, ApplicationName = typeof(TaskHost).Assembly.GetName().Name
        });

        // Add services to the container.
        var connectionString = builder.Configuration.GetConnectionString("DefaultConnection") ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");
        if (!builder.Environment.IsDevelopment() && connectionString.Contains("(localdb)", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("A hosted SQL Server connection must be configured outside Development.");

        builder.Services.AddDbContext<ApplicationDbContext>(options =>
            options.UseSqlServer(connectionString));
        builder.Services.AddDatabaseDeveloperPageExceptionFilter();

        builder.Services.AddDefaultIdentity<IdentityUser>(options =>
        {
            options.SignIn.RequireConfirmedAccount = builder.Configuration.GetValue<bool>(
                "Identity:RequireConfirmedAccount", !builder.Environment.IsDevelopment());
            options.User.RequireUniqueEmail = true;

            options.Password.RequireDigit = true;
            options.Password.RequireLowercase = true;
            options.Password.RequireUppercase = true;
            options.Password.RequiredLength = 12;
            options.Password.RequireNonAlphanumeric = true;

            // Explicit account lockout policy for password sign-in failures.
            options.Lockout.AllowedForNewUsers = true;
            options.Lockout.MaxFailedAccessAttempts = 5;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        })
        .AddRoles<IdentityRole>()
        .AddEntityFrameworkStores<ApplicationDbContext>();


        builder.Services.AddScoped<SignInManager<IdentityUser>, AccountSignInManager>();
        builder.Services.AddHealthChecks().AddCheck<DatabaseHealthCheck>("database");
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            if (!builder.Environment.IsDevelopment())
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;

            options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
            options.SlidingExpiration = true;
        });

        builder.Services.AddAntiforgery(options =>
        {
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Lax;
            if (!builder.Environment.IsDevelopment())
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        });

        // Apply a per-client limit to Identity Razor Pages (login, registration,
        // password management and confirmation endpoints). This is an in-memory
        // per-instance control; use a distributed limiter for multi-instance hosting.
        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("identity-account", httpContext =>
                !HttpMethods.IsPost(httpContext.Request.Method) ||
                httpContext.Request.Path.Equals("/Identity/Account/Logout", StringComparison.OrdinalIgnoreCase)
                ? RateLimitPartition.GetNoLimiter("read-or-logout")
                : RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 10,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    }));
        });
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddControllersWithViews(o =>
            o.Filters.Add(new Microsoft.AspNetCore.Mvc.AutoValidateAntiforgeryTokenAttribute()));
        builder.Services.AddRazorPages();
        builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.Zero);

        var app = builder.Build();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.UseMigrationsEndPoint();
        }
        else
        {
            app.UseExceptionHandler("/Home/Error");
            // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            app.UseHsts();
        }

        app.Use(async (context, next) =>
        {
            context.Response.Headers["X-Content-Type-Options"] = "nosniff";
            context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
            context.Response.Headers["X-Frame-Options"] = "DENY";
            context.Response.Headers["Content-Security-Policy"] = "frame-ancestors 'none'";
            context.Response.Headers["Permissions-Policy"] =
                "camera=(), microphone=(), geolocation=()";
            await next();
        });
        app.UseHttpsRedirection();
        app.UseRouting();
        app.UseRateLimiter();

        app.UseAuthentication();
        app.Use(async (ctx, next) =>
        {
            if (ctx.User.Identity?.IsAuthenticated == true)
                ctx.Response.OnStarting(() => {
                    ctx.Response.Headers.CacheControl = "private, no-store";
                    return Task.CompletedTask;
                });
            await next();
        });
        app.UseAuthorization();

        app.MapHealthChecks("/healthz");
        app.MapStaticAssets();

        app.MapControllerRoute(
            name: "default",
            pattern: "{controller=Home}/{action=Index}/{id?}")
            .WithStaticAssets();

        app.MapRazorPages()
           .WithStaticAssets()
           .RequireRateLimiting("identity-account");

        return app;
    }
}
