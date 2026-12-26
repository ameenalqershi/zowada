using System.Security.Cryptography;
using System.Text.Json;
using Zowada.Api.Security;
using Zowada.Api.Services;
using Zowada.Domain;
using Zowada.Infrastructure;

namespace Zowada.Api;

/// <summary>Creates the first admin on an empty database, plus a full demo city when Seed:Demo is true.</summary>
public static class Seeder
{
    private sealed record D(string Name, string Desc, int Price, string Icon, bool Popular = false, string Opt = "", int Old = 0, int Cal = 0);
    private sealed record Shop(string Name, string Desc, int Cat, string Icon, string Color, double DLat, double DLng, int Prep, int Min, bool Star, string Area, (string Section, D[] Items)[] Menu);

    private static readonly OptionGroup Size = new("size", "الحجم", 1, 1, [new("s-m", "وسط", 0), new("s-l", "كبير", 600)]);
    private static readonly OptionGroup Extras = new("extra", "إضافات", 0, 4, [new("x-cheese", "جبن", 300), new("x-jal", "هلابينو", 200), new("x-sauce", "صوص خاص", 250), new("x-mush", "فطر", 350)]);
    private static readonly OptionGroup Spice = new("spice", "درجة الحرارة", 1, 1, [new("p-mild", "بارد", 0), new("p-mid", "وسط", 0), new("p-hot", "حار", 0)]);
    private static readonly OptionGroup Rice = new("rice", "نوع الأرز", 1, 1, [new("r-kabsa", "كبسة", 0), new("r-white", "أبيض", 0), new("r-bukhari", "بخاري", 200)]);
    private static readonly OptionGroup Milk = new("milk", "الحليب", 1, 1, [new("m-full", "كامل الدسم", 0), new("m-oat", "شوفان", 400), new("m-lact", "خالي اللاكتوز", 200)]);

    public static void Run(Database db, IConfiguration cfg, ILogger log)
    {
        db.Write(s =>
        {
            if (s.Scalar<long>("SELECT COUNT(*) FROM Users") > 0) return;
            var pass = cfg["Admin:Password"];
            if (string.IsNullOrWhiteSpace(pass))
            {
                pass = Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
                log.LogWarning("First run. Admin phone {Phone}, temporary password {Password}. Sign in and change it now.", cfg["Admin:Phone"], pass);
            }
            s.Insert("Users", new User { Role = Role.Admin, Realm = "staff", Name = cfg["Admin:Name"] ?? "المدير", Phone = Text.Phone(cfg["Admin:Phone"]!), PasswordHash = AuthService.HashPassword(pass), CreatedAt = Clock.Now });
            if (cfg.GetValue<bool>("Seed:Demo")) Demo(s);
        });
        if (cfg.GetValue<bool>("Seed:Demo")) db.Write(Art);
    }

    /// <summary>Adds the demo pictures once, also to a demo database made by an earlier version.</summary>
    private static void Art(Session s)
    {
        if (s.Scalar<long>("SELECT COUNT(*) FROM Settings WHERE Key='demoArt'") > 0) return;
        s.Exec("INSERT INTO Settings (Key,Value) VALUES ('demoArt','1')");
        var now = Clock.Now;
        void Add(string url, string kind, long? rid, int w, int h) => s.Exec("INSERT OR IGNORE INTO Media (Url,RestaurantId,Kind,Bytes,Width,Height,CreatedAt) VALUES (@url,@rid,@kind,40000,@w,@h,@now)", new { url, rid, kind, w, h, now });
        long? Rid(string name) => s.One<Restaurant>("SELECT Id FROM Restaurants WHERE Name=@name", new { name })?.Id;
        foreach (var (name, key) in new[] { ("جمرة وتنّور", "jamra"), ("قِدر الجدّة", "qidr"), ("برجر الزاوية", "zawya"), ("فرن نابل", "napoli"), ("شاورما المنعطف", "munataf"), ("خَضرا", "khadra"), ("وعاء سو", "so"), ("حلا الغيم", "ghaim"), ("قهوة الدَّرب", "darb"), ("صيد اليوم", "sayd"), ("فطور الحارة", "hara") })
        {
            if (Rid(name) is not { } id) continue;
            string logo = $"/seed/{key}-logo.webp", cover = $"/seed/{key}-cover.webp";
            s.Exec("UPDATE Restaurants SET ImageUrl=COALESCE(ImageUrl,@logo), CoverUrl=COALESCE(CoverUrl,@cover) WHERE Id=@id", new { logo, cover, id });
            Add(logo, "logo", id, 512, 512); Add(cover, "cover", id, 1280, 720);
        }
        s.Exec("UPDATE Banners SET Layout='photo', ImageUrl='/seed/zawya-ad.webp', Color='#C4461A' WHERE CouponCode='AHLAN' AND ImageUrl IS NULL");
        s.Exec("UPDATE Banners SET Layout='photo', ImageUrl='/seed/qidr-ad.webp', OwnerId=RestaurantId WHERE Icon='curry' AND ImageUrl IS NULL");
        Add("/seed/zawya-ad.webp", "banner", null, 1280, 640); Add("/seed/qidr-ad.webp", "banner", Rid("قِدر الجدّة"), 1280, 640);
        s.Exec("UPDATE Banners SET Views=640+Id*211, Clicks=38+Id*17, CreatedAt=@now", new { now });
        if (Rid("فرن نابل") is { } n) { s.Insert("Banners", new Banner { Title = "بيتزا الخميس", Subtitle = "الثانية بنصف السعر", Icon = "pizza", Color = "#A3281E", Layout = "full", ImageUrl = "/seed/napoli-ad.webp", RestaurantId = n, OwnerId = n, Sort = 4, Views = 512, Clicks = 61, CreatedAt = now }); Add("/seed/napoli-ad.webp", "banner", n, 1280, 640); }
        if (Rid("حلا الغيم") is { } g) { s.Insert("Banners", new Banner { Title = "كيكة لكل مناسبة", Subtitle = "تُخبز في يومها وتصل مغلفة", Icon = "cake", Color = "#A8446B", Layout = "photo", ImageUrl = "/seed/ghaim-ad.webp", RestaurantId = g, OwnerId = g, Status = AdStatus.Pending, Sort = 50, CreatedAt = now }); Add("/seed/ghaim-ad.webp", "banner", g, 1280, 640); }
        if (Rid("وعاء سو") is { } o) Add("/seed/so-ad.webp", "banner", o, 1280, 640);
    }

    private static void Demo(Session s)
    {
        var set = new AppSettings(); var rnd = new Random(20); var now = Clock.Now;
        string[] cats = ["مشويات:skewer", "أرز وكبسة:curry", "برجر:burger", "بيتزا:pizza", "شاورما:wrap", "صحي:salad", "آسيوي:noodles", "حلويات:cake", "قهوة:coffee", "بحريات:shrimp", "فطور:egg"];
        for (var i = 0; i < cats.Length; i++) s.Insert("Categories", new Category { Name = cats[i].Split(':')[0], Icon = cats[i].Split(':')[1], Sort = i + 1 });

        Shop[] shops =
        [
            new("جمرة وتنّور", "لحم على الفحم وخبز يخرج من التنّور مع طلبك", 1, "skewer", "#8E2B1F", .012, .018, 25, 3000, true, "حي العليا",
                [("من الجمر", [new("مشكّل جمرة", "أوصال وكباب وشيش طاووق مع خبز تنّور وثوم", 6200, "skewer", true, "spice", 7000, 980), new("كباب لحم", "ستة أسياخ بلحم الغنم والبقدونس", 4200, "skewer", false, "spice", 0, 720), new("ريش غنم", "أربع قطع متبّلة ليلة كاملة", 7800, "meat", true, "spice", 0, 890), new("نصف دجاج على الفحم", "دجاج طازج مع بطاطس وثوم", 3100, "chicken", false, "spice", 0, 640)]),
                 ("مقبلات", [new("حمص باللحم", "حمص ناعم ولحم مفروم وصنوبر", 1900, "pot", false, "", 0, 380), new("فتوش", "خضار اليوم ودبس رمان", 1500, "salad", false, "", 0, 210), new("خبز تنّور", "رغيفان ساخنان", 500, "flatbread")])]),
            new("قِدر الجدّة", "كبسة ومندي تُطبخ على مهل كل صباح", 2, "curry", "#B26A12", -.015, .009, 30, 2500, true, "حي السليمانية",
                [("القدور", [new("كبسة لحم حاشي", "أرز معطر ولحم حاشي طري", 5400, "curry", true, "rice", 0, 1100), new("مندي دجاج", "نصف دجاجة على أرز بالزعفران", 2900, "chicken", true, "rice", 3400, 860), new("مضغوط ربيان", "أرز وربيان وكزبرة", 4600, "shrimp", false, "rice", 0, 790), new("جريش", "قمح مجروش بالبصل والسمن", 1800, "bowl", false, "", 0, 450)]),
                 ("جنب القدر", [new("مرق خضار", "كوسا وجزر وبطاطس", 1000, "pot"), new("سلطة دقّوس", "طماطم حارة طازجة", 400, "tomato"), new("لبن بارد", "كوب كبير", 500, "milk")])]),
            new("برجر الزاوية", "لحم يُفرم في اليوم نفسه وخبز بريوش", 3, "burger", "#C4461A", .021, -.012, 18, 2000, true, "حي الورود",
                [("برجر", [new("الزاوية المزدوج", "قطعتا لحم وجبن شيدر وبصل مكرمل", 3400, "burger", true, "extra", 0, 920), new("برجر دجاج مقرمش", "صدر دجاج وملفوف وصوص حار", 2700, "burger", true, "extra", 3100, 760), new("برجر فطر وسويسري", "فطر سوتيه وجبن سويسري", 3200, "burger", false, "extra", 0, 810)]),
                 ("مع البرجر", [new("بطاطس بالجبن", "شيدر سائل وهلابينو", 1500, "fries", true, "size", 0, 540), new("هوت دوق الزاوية", "نقانق بقري وصوص خردل", 1700, "hotdog"), new("ميلك شيك فانيلا", "آيس كريم وحليب بارد", 1600, "shake", false, "size", 0, 480)])]),
            new("فرن نابل", "عجينة تختمر 48 ساعة وفرن حطب", 4, "pizza", "#A3281E", -.022, -.017, 22, 2500, false, "حي الملقا",
                [("بيتزا", [new("مارغريتا", "طماطم سان مارزانو وموزاريلا وريحان", 3300, "pizza", true, "size", 0, 780), new("بيبروني بقري", "شرائح مقرمشة وعسل حار", 4100, "pizza", true, "size", 4600, 940), new("أربعة أجبان", "موزاريلا وفيتا وبارميزان وشيدر", 4300, "pizza", false, "size", 0, 990)]),
                 ("باستا وحلى", [new("سباغيتي بولونيز", "لحم يُطهى أربع ساعات", 3600, "pasta", false, "", 0, 700), new("خبز بالثوم", "زبدة وثوم وبقدونس", 1200, "baguette"), new("كاسترد إيطالي", "كراميل خفيف", 1700, "custard")])]),
            new("شاورما المنعطف", "سيخ واحد، طازج، إلى أن ينفد", 5, "wrap", "#9A5B13", .006, -.021, 12, 1500, true, "حي النخيل",
                [("شاورما", [new("شاورما دجاج عربي", "صاج وثوم ومخلل وبطاطس", 1900, "wrap", true, "extra", 0, 650), new("شاورما لحم", "لحم بقري وطحينة وسماق", 2300, "wrap", true, "extra", 0, 690), new("صحن عائلي", "كيلو شاورما مع كل الإضافات", 6900, "wrap", false, "", 7900, 2400)]),
                 ("خفايف", [new("فلافل", "ثماني حبات مع طحينة", 900, "falafel", false, "", 0, 410), new("بطاطس", "مقرمشة ومملحة", 800, "fries", false, "size")])]),
            new("خَضرا", "أطباق محسوبة السعرات دون أن تفقد طعمها", 6, "salad", "#4C7A2E", .017, .027, 15, 2500, false, "حي الياسمين",
                [("أطباق", [new("طبق السلمون", "سلمون وكينوا وأفوكادو", 4900, "avocado", true, "", 0, 520), new("سيزر دجاج", "خس وبارميزان وصدر مشوي", 3200, "salad", true, "", 0, 430), new("طبق الحمص المشوي", "بطاطا حلوة وحمص وطحينة", 2800, "bowl", false, "", 0, 460)]),
                 ("عصائر", [new("برتقال مضغوط", "ست حبات دون سكر", 1400, "orange"), new("مانجو وليمون", "بارد ومنعش", 1600, "mango"), new("بطيخ ونعناع", "عصير موسمي", 1300, "watermelon")])]),
            new("وعاء سو", "نودلز تُسحب باليد وسوشي يُلف عند الطلب", 6 + 1, "noodles", "#7A2048", -.009, .031, 20, 3000, true, "حي الصحافة",
                [("أوعية", [new("رامن بقري", "مرق عشرون ساعة وبيض متبّل", 4400, "noodles", true, "spice", 0, 740), new("نودلز ربيان", "صوص صويا وفلفل حلو", 3900, "noodles", false, "spice", 0, 680), new("كاري دجاج ياباني", "أرز ياباني وكاري خفيف", 3700, "curry", false, "spice", 0, 710)]),
                 ("سوشي وديم سم", [new("تشكيلة سوشي 12", "سلمون وتونة وروبيان", 5900, "sushi", true, "", 6800, 560), new("ديم سم دجاج", "ست قطع على البخار", 2200, "dumpling", false, "", 0, 340), new("صندوق بينتو", "تشكيلة يومية من المطبخ", 4800, "bento", false, "", 0, 820)])]),
            new("حلا الغيم", "كيك وكوكيز تُخبز ثلاث مرات في اليوم", 8, "cake", "#A8446B", .028, .006, 14, 2000, false, "حي الربيع",
                [("كيك", [new("كيك الفراولة", "كريمة خفيفة وفراولة طازجة", 2400, "cake", true, "", 0, 480), new("كب كيك فانيلا", "حبتان بكريمة الزبدة", 1600, "cupcake"), new("فطيرة التفاح", "دافئة مع قرفة", 2100, "pie")]),
                 ("مقرمشات وبارد", [new("كوكيز ذائب", "شوكولاتة بلجيكية وملح بحري", 1300, "cookie", true, "", 0, 390), new("دونات مزجج", "ثلاث حبات", 1500, "donut"), new("وافل بالعسل", "عسل سدر وزبدة", 2300, "waffle"), new("آيس كريم", "كرتان من اختيارك", 1400, "icecream")])]),
            new("قهوة الدَّرب", "محمصة صغيرة وحبوب من الخولاني إلى إثيوبيا", 9, "coffee", "#5A3A24", -.004, -.008, 8, 1200, true, "حي المروج",
                [("ساخن", [new("لاتيه", "حبوب محمصة هذا الأسبوع", 1500, "coffee", true, "milk", 0, 180), new("كابتشينو", "رغوة كثيفة", 1500, "coffee", false, "milk", 0, 150), new("شاي كرك", "هيل وزعفران", 700, "tea", true, "", 0, 160)]),
                 ("بارد ومخبوزات", [new("آيس سبانش لاتيه", "بارد بحليب مكثف", 1900, "iced", true, "milk", 0, 290), new("بوبا الحليب", "لؤلؤ التابيوكا والكراميل", 1800, "boba", false, "milk", 0, 330), new("كرواسون زبدة", "سبع وعشرون طبقة", 1100, "croissant", false, "", 0, 270)])]),
            new("صيد اليوم", "ما يصل فجرًا من الدمام وجازان يُطبخ ظهرًا", 10, "shrimp", "#1D5C73", -.03, .02, 28, 4000, false, "حي الملز",
                [("بحري", [new("ربيان مقلي", "نصف كيلو مع صوص الليمون", 5600, "shrimp", true, "spice", 0, 610), new("سمك مشوي", "سمكة كاملة بالكمون والليمون", 6400, "fish", true, "spice", 0, 540), new("شوربة بحرية", "ربيان وكاليماري وكريمة", 2400, "pot", false, "", 0, 320)])]),
            new("فطور الحارة", "فول وبيض وخبز ساخن من الفجر", 11, "egg", "#B07A10", .01, .004, 12, 1200, false, "حي الفلاح",
                [("الصباح", [new("شكشوكة", "بيض وطماطم وفلفل في المقلاة", 1600, "egg", true, "spice", 0, 380), new("فول بالسمن", "فول مدمس وليمون وكمون", 1200, "pot", true, "", 0, 340), new("بان كيك", "خمس قطع بالعسل", 1900, "pancakes", false, "", 0, 590), new("ساندويتش حلوم", "جبن حلوم مشوي وزعتر", 1500, "sandwich", false, "", 0, 420)])]),
        ];
        var items = new Dictionary<long, List<MenuItem>>(); var rest = new List<Restaurant>();
        foreach (var x in shops)
        {
            var count = rnd.Next(60, 220);
            var r = new Restaurant { Name = x.Name, Description = x.Desc, CategoryId = x.Cat, Icon = x.Icon, Color = x.Color, Phone = $"01140{rnd.Next(10000, 99999)}", Address = x.Area, Lat = set.CenterLat + x.DLat, Lng = set.CenterLng + x.DLng, PrepMinutes = x.Prep, MinOrder = x.Min, IsFeatured = x.Star, CommissionBp = rnd.Next(12, 20) * 100, RatingCount = count, RatingSum = (long)(count * (4.2 + rnd.NextDouble() * .7)), CreatedAt = now - 90 * 86400000L };
            r.Id = s.Insert("Restaurants", r); rest.Add(r); items[r.Id] = [];
            var sec = 0;
            foreach (var (name, dishes) in x.Menu)
            {
                var sid = s.Insert("MenuSections", new MenuSection { RestaurantId = r.Id, Name = name, Sort = ++sec });
                var k = 0;
                foreach (var d in dishes)
                {
                    List<OptionGroup> o = d.Opt switch { "size" => [Size], "extra" => [Extras], "spice" => [Spice], "rice" => [Rice, Spice], "milk" => [Size, Milk], _ => [] };
                    var m = new MenuItem { RestaurantId = r.Id, SectionId = sid, Name = d.Name, Description = d.Desc, Price = d.Price, OldPrice = d.Old, Icon = d.Icon, Calories = d.Cal, IsPopular = d.Popular, Sort = ++k, OptionsJson = JsonSerializer.Serialize(o, Json.Web) };
                    m.Id = s.Insert("MenuItems", m); items[r.Id].Add(m);
                }
            }
        }

        string cap = AuthService.HashPassword("Captain@123"), staff = AuthService.HashPassword("Admin@123");
        s.Insert("Users", new User { Role = Role.Support, Realm = "staff", Name = "نورة الدعم", Phone = "0500000001", PasswordHash = staff, CreatedAt = now });
        s.Insert("Users", new User { Role = Role.Manager, Realm = "staff", Name = "مدير برجر الزاوية", Phone = "0500000002", PasswordHash = staff, RestaurantId = rest[2].Id, CreatedAt = now });

        string[] capNames = ["سالم الحربي", "ياسر العتيبي", "ماجد القحطاني", "فهد الدوسري", "عمر الشهري", "ناصر المطيري"]; var caps = new List<long>();
        for (var i = 0; i < capNames.Length; i++)
        {
            var id = s.Insert("Users", new User { Role = Role.Captain, Realm = "captain", Name = capNames[i], Phone = $"051000000{i + 1}", PasswordHash = cap, CreatedAt = now - (60 - i) * 86400000L });
            var ok = i < 5; if (ok) caps.Add(id);
            s.Insert("Captains", new Captain { UserId = id, Vehicle = i % 3 == 2 ? "car" : "motorcycle", PlateNo = $"{"أبحدرس"[i]} ك م {rnd.Next(1000, 9999)}", NationalId = $"10{rnd.Next(10000000, 99999999)}", Status = ok ? CaptainStatus.Approved : CaptainStatus.Pending, RatingCount = ok ? 40 + i * 9 : 0, RatingSum = ok ? (long)((40 + i * 9) * 4.7) : 0 });
        }

        string[] first = ["ريم", "خالد", "سارة", "عبدالله", "هند", "تركي", "لمى", "فيصل", "منيرة", "بدر", "جود", "سلطان"], last = ["الشمري", "الغامدي", "الزهراني", "السبيعي", "العنزي", "الرشيد"], areas = ["حي العليا", "حي الملقا", "حي النرجس", "حي الياسمين", "حي السليمانية", "حي الورود"];
        var customers = new List<Address>();
        for (var i = 0; i < 40; i++)
        {
            var demo = i == 0;
            var id = s.Insert("Users", new User { Role = Role.Customer, Realm = "customer", Name = demo ? "ليان الأحمد" : $"{first[rnd.Next(first.Length)]} {last[rnd.Next(last.Length)]}", Phone = demo ? "0550000001" : $"055{rnd.Next(1000000, 9999999)}", CreatedAt = now - rnd.Next(1, 60) * 86400000L });
            var a = new Address { UserId = id, Label = "البيت", Line = $"{areas[rnd.Next(areas.Length)]}، شارع {rnd.Next(10, 90)}", Details = $"الدور {rnd.Next(1, 5)}، شقة {rnd.Next(1, 20)}", Lat = set.CenterLat + (rnd.NextDouble() - .5) * .05, Lng = set.CenterLng + (rnd.NextDouble() - .5) * .05, IsDefault = true };
            a.Id = s.Insert("Addresses", a); customers.Add(a);
            if (demo)
            {
                OrderService.Wallet(s, id, 15000, "رصيد ترحيبي", null);
                s.Insert("Addresses", new Address { UserId = id, Label = "العمل", Line = "حي الصحافة، طريق الملك فهد", Details = "برج الأعمال، الدور 7", Lat = set.CenterLat + .02, Lng = set.CenterLng - .01 });
                s.Exec("INSERT INTO Favorites (UserId,RestaurantId) VALUES (@id,@a),(@id,@b)", new { id, a = rest[2].Id, b = rest[8].Id });
            }
        }

        s.Insert("Coupons", new Coupon { Code = "AHLAN", Description = "خصم 25% على طلبك الأول", Kind = CouponKind.Percent, Value = 25, MinOrder = 3000, MaxDiscount = 2500, PerUserLimit = 1, EndsAt = now + 60 * 86400000L });
        s.Insert("Coupons", new Coupon { Code = "TAWSEEL", Description = "توصيل مجاني للطلبات من 40", Kind = CouponKind.FreeDelivery, MinOrder = 4000, PerUserLimit = 3, EndsAt = now + 30 * 86400000L });
        s.Insert("Coupons", new Coupon { Code = "ESHA10", Description = "خصم 10 على العشاء", Kind = CouponKind.Fixed, Value = 1000, MinOrder = 6000, UsageLimit = 500, PerUserLimit = 2, EndsAt = now + 14 * 86400000L });
        s.Insert("Banners", new Banner { Title = "ربع الحساب علينا", Subtitle = "خصم 25% على أول طلب", Icon = "burger", Color = "#A3123A", CouponCode = "AHLAN", Sort = 1 });
        s.Insert("Banners", new Banner { Title = "القِدر جاهز من الظهر", Subtitle = "كبسة ومندي من قِدر الجدّة", Icon = "curry", Color = "#B26A12", RestaurantId = rest[1].Id, Sort = 2 });
        s.Insert("Banners", new Banner { Title = "التوصيل مجانًا الليلة", Subtitle = "للطلبات من 40 فأكثر", Icon = "scooter", Color = "#2F6B4F", CouponCode = "TAWSEEL", Sort = 3 });

        // Two weeks of finished orders so reports have something to show.
        string[] good = ["وصل ساخنًا والتغليف مرتب", "الطعم مثل كل مرة، ممتاز", "الكابتن محترم وسريع", "الكمية كبيرة وتستاهل", "أفضل طلب هذا الأسبوع"], bad = ["تأخر قليلًا لكن الطعم جيد", "نسوا الصوص الإضافي"];
        int[] hours = [8, 9, 12, 13, 13, 14, 14, 15, 18, 19, 20, 20, 21, 21, 21, 22, 22, 23]; var day0 = set.DayStart(now); var plan = new List<long>();
        for (var d = 13; d >= 0; d--)
            for (var i = rnd.Next(26, 40) + (13 - d); i > 0; i--)
            {
                var at = day0 - d * 86400000L + hours[rnd.Next(hours.Length)] * 3600000L + rnd.Next(3600) * 1000L;
                if (at < now - 90 * 60000L) plan.Add(at);
            }
        foreach (var at in plan.Order())
        {
            var r = rest[(int)(Math.Pow(rnd.NextDouble(), 1.4) * rest.Count)]; var a = customers[rnd.Next(1, customers.Count)]; var menu = items[r.Id];
            var lines = Enumerable.Range(0, rnd.Next(1, 4)).Select(_ => menu[rnd.Next(menu.Count)]).DistinctBy(m => m.Id).Select(m => new OrderItem { ItemId = m.Id, Name = m.Name, Icon = m.Icon, Qty = rnd.Next(1, 3), UnitPrice = m.Price }).ToList();
            var dist = Geo.DistanceMeters(r.Lat, r.Lng, a.Lat, a.Lng); var q = Pricing.Calculate(lines.Sum(l => l.UnitPrice * l.Qty), dist, rnd.Next(4) == 0 ? 500 : 0, set.Tariff, r.CommissionBp, null);
            var cancelled = rnd.Next(100) < 6; var c = caps[rnd.Next(caps.Count)]; var picked = at + (r.PrepMinutes + rnd.Next(2, 9)) * 60000L; var done = picked + (6 + dist / 400 + rnd.Next(8)) * 60000L;
            var o = new Order { Number = Guid.NewGuid().ToString("N"), RequestId = Guid.NewGuid().ToString("N"), CustomerId = a.UserId, RestaurantId = r.Id, CaptainId = cancelled ? null : c, Status = cancelled ? OrderStatus.Cancelled : OrderStatus.Delivered, Payment = PaymentMethod.Cash, Subtotal = q.Subtotal, DeliveryFee = q.DeliveryFee, ServiceFee = q.ServiceFee, Tip = q.Tip, Total = q.Total, CaptainFee = q.CaptainFee, Commission = q.Commission, AddressLine = a.Line, AddressDetails = a.Details, Lat = a.Lat, Lng = a.Lng, DistanceM = dist, DeliveryPin = "0000", EtaMinutes = OrderService.Eta(r, dist), CreatedAt = at, AcceptedAt = at + 60000, ReadyAt = cancelled ? null : picked - 60000, PickedAt = cancelled ? null : picked, DeliveredAt = cancelled ? null : done, CancelledAt = cancelled ? at + 240000 : null, CancelReason = cancelled ? "الصنف غير متوفر" : null };
            o.Id = s.Insert("Orders", o); s.Exec("UPDATE Orders SET Number=@N WHERE Id=@Id", new { N = (10000 + o.Id).ToString(), o.Id });
            foreach (var l in lines) { l.OrderId = o.Id; s.Insert("OrderItems", l); }
            s.Exec("INSERT INTO OrderEvents (OrderId,Status,At,Note) VALUES (@Id,0,@at,''),(@Id,@Status,@end,'')", new { o.Id, at, o.Status, end = o.DeliveredAt ?? o.CancelledAt });
            if (cancelled) continue;
            s.Exec("UPDATE Captains SET CompletedCount=CompletedCount+1, Balance=Balance+@E, CashInHand=CashInHand+@Total WHERE UserId=@c", new { E = o.CaptainFee + o.Tip, o.Total, c });
            s.Exec("INSERT INTO CaptainLedger (CaptainId,OrderId,Kind,Amount,Note,CreatedAt) VALUES (@c,@Id,'earning',@CaptainFee,@N,@done),(@c,@Id,'cash',@Total,@M,@done)", new { c, o.Id, o.CaptainFee, o.Total, N = $"توصيل {10000 + o.Id}", M = $"نقد محصّل {10000 + o.Id}", done });
            if (rnd.Next(3) == 0)
            {
                var stars = rnd.Next(10) < 8 ? 5 : rnd.Next(3, 5);
                s.Exec("INSERT INTO Reviews (OrderId,RestaurantId,CaptainId,CustomerId,FoodStars,CaptainStars,Comment,CreatedAt) VALUES (@Id,@RestaurantId,@c,@CustomerId,@stars,5,@Cm,@done)", new { o.Id, o.RestaurantId, c, o.CustomerId, stars, Cm = stars == 5 ? good[rnd.Next(good.Length)] : bad[rnd.Next(bad.Length)], done });
            }
        }
        // Captains settled at the start of today, so only today's cash is still with them.
        foreach (var c in caps)
        {
            s.Exec("INSERT INTO CaptainLedger (CaptainId,Kind,Amount,Note,CreatedAt) SELECT @c,'settlement',Balance-CashInHand,'تسوية: سلّم الكابتن النقد',@day0 FROM Captains WHERE UserId=@c", new { c, day0 });
            s.Exec("UPDATE Captains SET Balance=(SELECT COALESCE(SUM(CaptainFee+Tip),0) FROM Orders WHERE CaptainId=@c AND Status=5 AND DeliveredAt>=@day0), CashInHand=(SELECT COALESCE(SUM(Total),0) FROM Orders WHERE CaptainId=@c AND Status=5 AND DeliveredAt>=@day0) WHERE UserId=@c", new { c, day0 });
        }
        var tid = s.Insert("Tickets", new Ticket { UserId = customers[3].UserId, Subject = "صنف ناقص من الطلب", CreatedAt = now - 7200000, UpdatedAt = now - 7200000 });
        s.Exec("INSERT INTO TicketMessages (TicketId,SenderId,IsStaff,Body,CreatedAt) VALUES (@tid,@U,0,'وصل الطلب بدون البطاطس، أرجو المعالجة',@T)", new { tid, U = customers[3].UserId, T = now - 7200000 });
    }
}
