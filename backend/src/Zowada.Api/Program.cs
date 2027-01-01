using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Extensions.FileProviders;
using Zowada.Api;
using Zowada.Api.Endpoints;
using Zowada.Api.Realtime;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;
using Zowada.Infrastructure.Sqlite;

// Started from another folder (a service, a published copy)? Then settings and web files sit next to the program.
var root = File.Exists("appsettings.json") ? Directory.GetCurrentDirectory() : AppContext.BaseDirectory;
var b = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, ContentRootPath = root });
var data = AppPaths.Data(b.Configuration);

b.Services.AddSingleton(new Database(() => new SqliteConnection(Path.Combine(data, "zowada.db"))));
b.Services.AddSingleton<SettingsService>().AddSingleton<Live>().AddSingleton<OrderService>().AddSingleton<AuthService>().AddSingleton<ISmsSender, SmsSender>();
b.Services.AddHostedService<Dispatcher>();
b.Services.AddHttpClient("sms", c => c.Timeout = TimeSpan.FromSeconds(10));
b.Services.AddDataProtection().SetApplicationName("Zowada").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(data, "keys")));
b.Services.AddAuthentication(BearerTokenDefaults.AuthenticationScheme).AddBearerToken(o =>
{
    o.BearerTokenExpiration = AuthService.AccessLife;
    // WebSockets cannot send headers, so the hub alone also reads the token from the query string.
    o.Events.OnMessageReceived = c => { if (c.Request.Path.StartsWithSegments("/live")) c.Token = c.Request.Query["access_token"]; return Task.CompletedTask; };
});
b.Services.AddAuthorization();
b.Services.AddSignalR().AddJsonProtocol(o => o.PayloadSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
b.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
// Tokens travel in a header, never in cookies, so any origin (the packaged apps use http://localhost) is safe here.
b.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyHeader().AllowAnyMethod().SetIsOriginAllowed(_ => true).AllowCredentials()));
b.Services.AddResponseCompression();
b.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    var limit = b.Configuration.GetValue("AuthRequestsPerMinute", 30);
    o.AddPolicy("auth", c => RateLimitPartition.GetFixedWindowLimiter(c.Connection.RemoteIpAddress?.ToString() ?? "?", _ => new() { PermitLimit = limit, Window = TimeSpan.FromMinutes(1) }));
    o.AddPolicy("upload", c => RateLimitPartition.GetFixedWindowLimiter(c.User.Identity?.IsAuthenticated == true ? c.Me().Id.ToString() : "?", _ => new() { PermitLimit = 60, Window = TimeSpan.FromMinutes(1) }));
    o.OnRejected = async (c, t) => await c.HttpContext.Response.WriteAsJsonAsync(new { code = "rate", message = "محاولات كثيرة، انتظر دقيقة ثم أعد المحاولة" }, t);
});

var app = b.Build();
var db = app.Services.GetRequiredService<Database>();
Schema.Migrate(db);
Seeder.Run(db, app.Configuration, app.Logger);

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    // Business refusals ("restaurant is closed") are normal answers, not server faults, so they stay out of the error log.
    SuppressDiagnosticsCallback = c => c.Exception is AppException or BadHttpRequestException,
    ExceptionHandler = async c =>
{
    var e = c.Features.Get<IExceptionHandlerFeature>()?.Error;
    var (status, code, message) = e switch
    {
        AppException a => (a.Status, a.Code, a.Message),
        BadHttpRequestException r => (r.StatusCode, "bad_request", "البيانات المرسلة غير صحيحة"),
        _ => (500, "server", "حدث خطأ غير متوقع، أعد المحاولة")
    };
    c.Response.StatusCode = status;
    await c.Response.WriteAsJsonAsync(new { code, message });
}
});
app.UseCors();
app.UseResponseCompression();
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions { ServeUnknownFileTypes = false, ContentTypeProvider = Types() });
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(AppPaths.Uploads(app.Configuration)), RequestPath = "/uploads",
    OnPrepareResponse = c => { c.Context.Response.Headers.CacheControl = "public,max-age=31536000,immutable"; c.Context.Response.Headers.XContentTypeOptions = "nosniff"; }
});
app.UseAuthentication();
app.UseMiddleware<CurrentUserMiddleware>();
app.UseAuthorization();
app.UseRateLimiter();

var api = app.MapGroup("/api");
api.MapGet("/health", (SettingsService s) => new { ok = true, app = "zowada", name = s.Get().AppName, time = Clock.Now });
api.MapAuth();
api.MapCustomer();
api.MapCaptain();
api.MapAdmin();
api.MapMedia();
api.MapBanners();
api.MapTopUps();
// A machine-readable list of every endpoint and who may call it.
api.MapGet("/routes", (EndpointDataSource src) => src.Endpoints.OfType<RouteEndpoint>().Where(e => e.RoutePattern.RawText?.StartsWith("/api") == true)
    .Select(e => new { method = e.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods.FirstOrDefault(), path = e.RoutePattern.RawText, roles = e.Metadata.GetMetadata<RolesMeta>()?.Roles, auth = e.Metadata.GetMetadata<Microsoft.AspNetCore.Authorization.IAuthorizeData>() is not null })
    .OrderBy(e => e.path));
api.MapFallback(() => { throw AppException.NotFound("المسار"); });
app.MapHub<LiveHub>("/live", o => o.CloseOnAuthenticationExpiration = false);
app.Run();

static Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider Types()
{
    var p = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
    p.Mappings[".apk"] = "application/vnd.android.package-archive";
    return p;
}

public partial class Program;
