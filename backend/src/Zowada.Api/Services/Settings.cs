using System.Text.Json;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api.Services;

public sealed record AppSettings
{
    public string AppName { get; init; } = "زوّادة";
    public string Currency { get; init; } = "ر.س";
    public string SupportPhone { get; init; } = "920000000";
    public double CenterLat { get; init; } = 24.7136;
    public double CenterLng { get; init; } = 46.6753;
    public int UtcOffsetMinutes { get; init; } = 180;
    public long BaseFee { get; init; } = 900;
    public long PerKm { get; init; } = 150;
    public double FreeKm { get; init; } = 2;
    public double MaxRadiusKm { get; init; } = 15;
    public int ServiceBp { get; init; } = 300;
    public long CaptainBase { get; init; } = 800;
    public long CaptainPerKm { get; init; } = 120;
    public bool AutoDispatch { get; init; } = true;
    public int OfferSeconds { get; init; } = 30;
    public double DispatchRadiusKm { get; init; } = 10;
    public int MaxActivePerCaptain { get; init; } = 2;
    /// <summary>A captain who holds more collected cash than this gets no new offers until settling. 0 = no limit.</summary>
    public long CashLimit { get; init; } = 100000;
    public int AutoCancelMinutes { get; init; } = 15;
    public bool OrdersPaused { get; init; }
    public string PausedMessage { get; init; } = "نستقبل الطلبات بعد قليل";
    public string MapTileUrl { get; init; } = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
    public string MapAttribution { get; init; } = "© OpenStreetMap";

    public Tariff Tariff => new(BaseFee, PerKm, FreeKm, ServiceBp, CaptainBase, CaptainPerKm);
    public int MinuteOfDay(long now) => (int)((now / 60000 + UtcOffsetMinutes) % 1440);
    public long DayStart(long now) { var o = UtcOffsetMinutes * 60000L; return (now + o) / 86400000 * 86400000 - o; }
}

public sealed class SettingsService(Database db)
{
    private AppSettings? _cache;
    public AppSettings Get()
    {
        if (_cache is { } c) return c;
        var json = db.Read(s => s.Scalar<string>("SELECT Value FROM Settings WHERE Key='app'"));
        return _cache = json is null ? new() : JsonSerializer.Deserialize<AppSettings>(json) ?? new();
    }

    public void Save(AppSettings v)
    {
        void Need(bool ok, string m) { if (!ok) throw new AppException("settings", m); }
        Need(!string.IsNullOrWhiteSpace(v.AppName) && !string.IsNullOrWhiteSpace(v.Currency), "اسم التطبيق والعملة مطلوبان");
        Need(v.BaseFee >= 0 && v.PerKm >= 0 && v.FreeKm >= 0 && v.CaptainBase >= 0 && v.CaptainPerKm >= 0 && v.CashLimit >= 0, "الرسوم لا تكون سالبة");
        Need(v.ServiceBp is >= 0 and <= 3000, "رسوم الخدمة بين 0 و 30%");
        Need(v.OfferSeconds is >= 10 and <= 180, "مدة العرض بين 10 و 180 ثانية");
        Need(v.MaxRadiusKm is > 0 and <= 200 && v.DispatchRadiusKm is > 0 and <= 200, "نطاق المسافة غير صحيح");
        Need(v.MaxActivePerCaptain is >= 1 and <= 10, "عدد الطلبات للكابتن بين 1 و 10");
        Need(v.AutoCancelMinutes is >= 0 and <= 240, "مدة الإلغاء التلقائي غير صحيحة");
        Need(Geo.Valid(v.CenterLat, v.CenterLng), "موقع مركز المدينة غير صحيح");
        Need(v.UtcOffsetMinutes is >= -720 and <= 840, "فرق التوقيت غير صحيح");
        db.Write(s => { s.Exec("INSERT INTO Settings (Key,Value) VALUES ('app',@J) ON CONFLICT(Key) DO UPDATE SET Value=excluded.Value", new { J = JsonSerializer.Serialize(v) }); });
        _cache = v;
    }
}
