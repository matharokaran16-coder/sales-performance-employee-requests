using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using SalesPerformanceManagement.Data;
using SalesPerformanceManagement.Security;
using SalesPerformanceManagement.Services;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(ConfigureMvcSecurity);
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(ConfigureAntiforgery);
builder.Services.AddScoped<PerformanceReportService>();
builder.Services.AddScoped<RequestDecisionProcessor>();
builder.Services.AddRateLimiter(ConfigureRateLimiter);
builder.Services.Configure<ForwardedHeadersOptions>(ConfigureForwardedHeaders);

string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("DefaultConnection is missing.");

builder.Services.AddDbContext<ApplicationDbContext>(ConfigureDatabase);
builder.Services.AddAuthentication("CapstoneCookie").AddCookie("CapstoneCookie", ConfigureCookie);

var app = builder.Build();

using (IServiceScope scope = app.Services.CreateScope())
{
    ApplicationDbContext context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    DbInitializer.Initialize(context);
    RequestSetupService.Initialize(context);
}

// Read the original request scheme and client IP from the local Nginx proxy.
app.UseForwardedHeaders();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();
app.UseAuthentication();
app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseRateLimiter();
app.UseAuthorization();

app.MapControllers();
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

void ConfigureDatabase(DbContextOptionsBuilder options)
{
    options.UseSqlServer(connectionString);
}

void ConfigureForwardedHeaders(ForwardedHeadersOptions options)
{
    // Keep the default loopback trust settings for Nginx on this VM.
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
}

void ConfigureMvcSecurity(MvcOptions options)
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
}

void ConfigureAntiforgery(AntiforgeryOptions options)
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;
}

void ConfigureCookie(CookieAuthenticationOptions options)
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(15);
    options.SlidingExpiration = true;

    options.Cookie.Name = "__Host-CapstoneCookie";
    options.Cookie.Path = "/";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.IsEssential = true;

    options.Events = new CookieAuthenticationEvents
    {
        OnValidatePrincipal = CookieSessionValidator.ValidateAsync,
        OnRedirectToLogin = HandleLoginRedirect,
        OnRedirectToAccessDenied = HandleAccessDenied
    };
}

Task HandleLoginRedirect(RedirectContext<CookieAuthenticationOptions> context)
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        return Task.CompletedTask;
    }

    context.Response.Redirect(context.RedirectUri);
    return Task.CompletedTask;
}

Task HandleAccessDenied(RedirectContext<CookieAuthenticationOptions> context)
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        context.Response.StatusCode = StatusCodes.Status403Forbidden;
        return Task.CompletedTask;
    }

    context.Response.Redirect(context.RedirectUri);
    return Task.CompletedTask;
}

void ConfigureRateLimiter(RateLimiterOptions options)
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(SelectRateLimitPartition);
}

RateLimitPartition<string> SelectRateLimitPartition(HttpContext context)
{
    string address = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    string path = context.Request.Path.Value?.TrimEnd('/') ?? "";

    if (HttpMethods.IsPost(context.Request.Method) &&
        string.Equals(path, "/Account/Login", StringComparison.OrdinalIgnoreCase))
    {
        return RateLimitPartition.GetFixedWindowLimiter("login:" + address, ConfigureLoginLimit);
    }

    if (context.Request.Path.StartsWithSegments("/api"))
    {
        return RateLimitPartition.GetFixedWindowLimiter("api:" + address, ConfigureApiLimit);
    }

    return RateLimitPartition.GetNoLimiter("other");
}

FixedWindowRateLimiterOptions ConfigureLoginLimit(string partition)
{
    return new FixedWindowRateLimiterOptions
    {
        PermitLimit = 10,
        Window = TimeSpan.FromMinutes(5),
        QueueLimit = 0,
        AutoReplenishment = true
    };
}

FixedWindowRateLimiterOptions ConfigureApiLimit(string partition)
{
    return new FixedWindowRateLimiterOptions
    {
        PermitLimit = 120,
        Window = TimeSpan.FromMinutes(1),
        QueueLimit = 0,
        AutoReplenishment = true
    };
}