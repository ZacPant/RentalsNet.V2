using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data.Entity;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Caching;
using System.Web.Hosting;

using Newtonsoft.Json;

using RentalsNet.Models;

namespace RentalsNet.Helpers
{
    public static class Global
    {
        private static PLweb2Entities CreateDb() => new PLweb2Entities();

        public static int SiteId => 11;

        private static readonly Lazy<SiteProfileRecord> currentSite =
            new Lazy<SiteProfileRecord>(LoadSiteProfile);

        public static SiteProfileRecord SiteProfile =>
            currentSite.Value;

        public static int House => SiteProfile.HouseId;

        public static int LayoutVersion =>
            SiteProfile.LayoutVersion;

        private static SiteProfileRecord LoadSiteProfile()
        {
            using (var db = CreateDb())
            {
                var profile = db.Database.SqlQuery<SiteProfileRecord>(
                    @"SELECT SiteId, HouseId, LayoutVersion,
                             Template, Active
                      FROM dbo.RentalSiteProfiles
                      WHERE SiteId = @p0 AND Active = 1",
                    SiteId).SingleOrDefault();

                if (profile == null)
                    throw new InvalidOperationException(
                        "Site profile is not configured.");

                return profile;
            }
        }

        public static RentalHouses HouseData()
        {
            const string key = "h_data";
            if (HttpRuntime.Cache[key] is RentalHouses cachedHouse)
            {
                return cachedHouse;
            }

            using (var db = CreateDb())
            {
                var houseData = db.RentalHouses.AsNoTracking().FirstOrDefault(h => h.HouseId == House);
                HttpRuntime.Cache.Insert(key, houseData, null, DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return houseData;
            }
        }

        public static short MinDays => (short)MindaysCalc();

        public static int currentMedia
        {
            get
            {
                using (var db = CreateDb())
                {
                    return db.RentalMedia.AsNoTracking().Where(x => x.HouseId == House && x.Name == "Hotel&more").Select(x => x.MediaId).FirstOrDefault();
                }
            }
        }


        public static int Langu
        {
            get
            {
                try
                {
                    var cur = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
                    var cacheKey = "_lang:" + cur;
                    if (HttpRuntime.Cache[cacheKey] is int cached)
                    {
                        return cached;
                    }

                    using (var db = CreateDb())
                    {
                        var langRow = db.RentalLanguage.AsNoTracking()
                            .FirstOrDefault(x => x.UniqueSeoCode == cur)
                            ?? db.RentalLanguage.AsNoTracking().FirstOrDefault(x => x.Id == 1);

                        var lang = langRow?.Id ?? 1;
                        HttpRuntime.Cache[cacheKey] = lang;
                        return lang;
                    }
                }
                catch
                {
                    return 1;
                }
            }
        }

        public static LangModel langModel()
        {
            var cur = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var cacheKey = "_lang:" + cur;
            var lg = HttpRuntime.Cache[cacheKey] is int v ? v : Langu;
            using (var db = CreateDb())
            {
                var langs = db.RentalLanguage.AsNoTracking().Where(x => x.Active).ToList();
                var current = langs.First(x => x.Id == lg);
                return new LangModel
                {
                    CurrentId = lg,
                    CurrentIcon = current.Icon,
                    CurrentName = current.Name,
                    languages = langs.Where(x => x.Id != lg).ToList(),
                };
            }
        }

        public static CacheDependency langDependency()
        {
            var cur = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            return new CacheDependency(null, new[] { "_lang:" + cur });
        }

        public static List<RentalThirdPartyData> ThirdParty()
        {
            const string key = "3_data";
            if (HttpRuntime.Cache[key] is List<RentalThirdPartyData> cachedData)
            {
                return cachedData;
            }

            var hId = House;
            using (var db = CreateDb())
            {

                var thirdPartyData = db.RentalThirdPartyData.AsNoTracking().Where(x => x.HouseId == hId).ToList();
                HttpRuntime.Cache.Insert(key, thirdPartyData, null, DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return thirdPartyData;
            }
        }

        public static RentalThirdPartyData Vivadata()
        {
            var hId = House;
            using (var db = CreateDb())
            {
                return db.RentalThirdPartyData.AsNoTracking()
                     .FirstOrDefault(x => x.HouseId == hId && x.Partner == "VIVA");
            }
        }

        public static List<RentalDivisions> AllDivisions()
        {
            const string key = "alldivs";
            if (HttpRuntime.Cache[key] is List<RentalDivisions> cached)
            {
                return cached;
            }
            using (var db = CreateDb())
            {
                var list = db.RentalDivisions
                .AsNoTracking()
                .Where(x => x.Active && x.HouseId == House && x.Parent > 0)
                .OrderBy(x => x.DisplayOrder)
                .ToList();

                HttpRuntime.Cache.Insert(key, list, null, DateTime.UtcNow.AddMinutes(20), Cache.NoSlidingExpiration);
                return list;
            }
        }

        public static List<DivisionItems> RestDivivsions(int? divid)
        {
            var alldivs = HttpRuntime.Cache["alldivs"] as List<RentalDivisions> ?? AllDivisions();
            var parent = (int)alldivs.First(x => x.Id == divid).Parent;
            return CurrentDivisionItems(parent).OrderBy(x => x.DisplayOrder).ToList();
        }

        public static List<DivisionItems> CurrentDivisionItems(int? id)
        {
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var cacheKey = $"divitems:{id}:{cul}";
            if (HttpRuntime.Cache[cacheKey] is List<DivisionItems> cached)
            {
                return cached;
            }

            var alldivs = HttpRuntime.Cache["alldivs"] as List<RentalDivisions> ?? AllDivisions();
            var src = alldivs.Where(x => x.Parent == id).ToList();
            if (src.Count == 0)
            {
                return new List<DivisionItems>();
            }

            bool isMobile;
            var items = HttpContext.Current?.Items;
            if (items != null && items["__isMobile"] is bool b) { isMobile = b; }
            else
            {
                isMobile = IdentityExtensions.Utils.FBrowserIsMobile();
                if (items != null)
                {
                    items["__isMobile"] = isMobile;
                }
            }

            var ids = src.Select(d => d.Id).ToList();
            var fileIds = src.Select(d => d.FileTypeId).Distinct().ToList();
            var hId = House;
            var lg = Langu;
            var result = new List<DivisionItems>(src.Count);

            using (var db = CreateDb())
            {
                var mainPhotos = db.RentalPhotos.AsNoTracking().Where(p => ids.Contains(p.DivId) && p.Active && p.Main && !p.Orient && p.PhotoPath != null && p.PhotoPath != "").OrderBy(p => p.DisplayOrder).Select(p => new { p.DivId, p.PhotoPath }).ToList().GroupBy(p => p.DivId).ToDictionary(g => g.Key, g => g.First().PhotoPath);

                var glist = db.RentalGlobalization
                    .AsNoTracking()
                    .Where(g => g.HouseId == hId
                             && g.LanguageId == lg
                             && ids.Contains(g.EntityId)
                             && g.FileId.HasValue
                             && fileIds.Contains(g.FileId.Value))
                    .ToList()
                    .GroupBy(g => new { FileId = g.FileId.Value, g.EntityId })
                    .ToDictionary(
                        g => Tuple.Create(g.Key.FileId, g.Key.EntityId),
                        g =>
                        {
                            var title = g.FirstOrDefault(x => x.FieldType == "Title")?.Value ?? string.Empty;
                            var description = g.FirstOrDefault(x => x.FieldType == "Description")?.Value ?? string.Empty;
                            var text = g.FirstOrDefault(x => x.FieldType == "Text")?.Value ?? string.Empty;
                            return new { title, description, text };
                        });

                for (var i = 0; i < src.Count; i++)
                {
                    var a = src[i];

                    var iconPath = !string.IsNullOrEmpty(a.Icon) ? PicMemoGallery(a.Icon) : (mainPhotos.TryGetValue(a.Id, out var p) ? PicMemoGallery(p) : string.Empty);

                    var key = Tuple.Create(a.FileTypeId, a.Id);
                    var loc = glist.TryGetValue(key, out var locVal) ? locVal : new { title = string.Empty, description = string.Empty, text = string.Empty };

                    result.Add(new DivisionItems
                    {
                        DivId = a.Id,
                        Name = a.Name,
                        FileType = a.FileTypeId,
                        Parent = a.Parent,
                        htmlStyle = a.HtmlStyle,
                        Reference = a.Refer,
                        FilePath = a.FilePath,
                        Title = loc.title,
                        Description = loc.description,
                        Text = loc.text,
                        IsMain = a.MainMenu,
                        IsFooter = a.FooterMenu,
                        IconPath = iconPath,
                        Indx = isMobile ? 1 : (i % 2 == 0 ? 2 : 1),
                        DisplayOrder = a.DisplayOrder ?? 0
                    });
                }
            }

            HttpRuntime.Cache.Insert(cacheKey, result, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
            return result;
        }

        public static int HomePage
        {
            get
            {
                const string key = "_homepage";
                if (HttpRuntime.Cache[key] is int cached)
                {
                    return cached;
                }

                var hp = 1;
                var hId = House;

                using (var db = CreateDb())
                {
                    var division = db.RentalDivisions
                    .AsNoTracking()
                    .FirstOrDefault(x => x.FileTypeId == 8 && x.Parent != null && x.HouseId == hId && x.Active);
                    if (division != null)
                    {
                        hp = (int)division.Parent;
                    }
                }
                HttpRuntime.Cache.Insert(key, hp, null, DateTime.UtcNow.AddHours(1), Cache.NoSlidingExpiration);
                return hp;
            }
        }

        public static List<DivisionItems> HomeDivs()
        {
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var key = "homedivs:" + cul;

            if (HttpRuntime.Cache[key] is List<DivisionItems> cached)
            {
                return cached;
            }

            var divs = CurrentDivisionItems(HomePage);
            HttpRuntime.Cache.Insert(key, divs, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
            return divs;
        }

        public static HomeViewModel HomeView()
        {
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var key = "_homeView:" + cul;
            if (HttpRuntime.Cache[key] is HomeViewModel cached)
            {
                return cached;
            }

            var divs = HttpRuntime.Cache["homedivs:" + cul] as List<DivisionItems> ?? HomeDivs();
            var houseData = HttpRuntime.Cache["h_data"] as RentalHouses ?? HouseData();
            var offersAny = false;

            using (var db = CreateDb())
            {
                offersAny = db.RentalPrice.AsNoTracking().Any(x => x.HouseId == houseData.HouseId && x.WeekEndDate > DateTime.Now && !x.Blocked && (x.Offer > 0 || x.Discount > 0));
            }
            var reviews = ReviewsModelCached();
            var others = OthersCached();

            var vm = new HomeViewModel
            {
                houseData = houseData,
                divisions = divs.Where(x => x.IsMain).ToList(),
                divisionContents = divs.Where(x => x.FileType == 8).ToList(),
                otherRentals = others,
                Offers = offersAny,
                reviews = reviews,
            };

            HttpRuntime.Cache.Insert(key, vm, langDependency(), DateTime.UtcNow.AddMinutes(5), Cache.NoSlidingExpiration);
            return vm;
        }

        public static LayoutViewModel LayoutView()
        {
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var layoutKey = "_layoutView:" + cul;

            if (HttpRuntime.Cache[layoutKey] is LayoutViewModel cached)
            {
                return cached;
            }

            var galleryKey = "_galleryPhotos:" + cul;
            var divsKey = "homedivs:" + cul;

            var gallery = HttpRuntime.Cache[galleryKey] as List<GalleryPhotos> ?? GalleryPhotos();
            var divs = HttpRuntime.Cache[divsKey] as List<DivisionItems> ?? HomeDivs();

            var thirdParty = HttpRuntime.Cache["3_data"] as List<RentalThirdPartyData> ?? ThirdParty();
            var houseData = HttpRuntime.Cache["h_data"] as RentalHouses ?? HouseData();

            var currentPhoto = (gallery != null && gallery.Any()) ? gallery.First() : new GalleryPhotos();
            var facebookId = thirdParty?.FirstOrDefault(x => x.Partner == "FACEBOOK_IDENTITY")?.confirmUrl ?? "";
            var google = thirdParty?.FirstOrDefault(x => x.Partner == "GOOGLE")?.secret?.Trim() ?? "";
            var divisions = divs != null && divs.Any() ? divs.Where(x => x.IsMain).ToList() : new List<DivisionItems>();

            var vm = new LayoutViewModel
            {
                houseData = houseData,
                galleryPhotos = gallery ?? new List<GalleryPhotos>(),
                currentPhoto = currentPhoto,
                FacebookId = facebookId,
                Google = google,
                divisions = divisions,
                footerData = FooterView(),
            };

            HttpRuntime.Cache.Insert(layoutKey, vm, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
            return vm;
        }

        public static FooterViewModel FooterView()
        {
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var key = "_footerView:" + cul;
            if (HttpRuntime.Cache[key] is FooterViewModel cached)
            {
                return cached;
            }

            var hData = HttpRuntime.Cache["h_data"] as RentalHouses ?? HouseData();
            var divs = HttpRuntime.Cache["homedivs:" + cul] as List<DivisionItems> ?? HomeDivs();

            int hId = House;

            using (var db = CreateDb())
            {
                var rawAwards = db.RentalAwards.AsNoTracking().Where(x => x.HouseId == hId).OrderByDescending(o => o.InsDate).ToList();

                // Ensure unique entities by primary key to avoid duplicate-key materialization errors.
                // Replace 'AwardId' with the real PK property name if different (e.g. 'Id').
                var awlist = rawAwards.GroupBy(a => a.Id).Select(g => g.First()).ToList();

                var mainAward = "";
                var main = awlist.FirstOrDefault(x => x.Main);
                if (main != null)
                {
                    mainAward = ImageDisplayBase64(main.Contents);
                }

                var _socials = db.RentalThirdPartyData.Where(x => x.Social && x.HouseId == House).ToList();

                var vm = new FooterViewModel
                {
                    divisionContents = divs.Where(x => x.IsFooter).ToList(),
                    awards = awlist,
                    houseData = hData,
                    awardmain = mainAward,
                    contactForm = new ContactFormModel(),
                    rentalThirdParties = _socials
                };
                HttpRuntime.Cache.Insert(key, vm, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return vm;
            }
        }

        public static MainViewModel MainView(string name)
        {
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var key = $"_mainView:{name}:{cul}";
            if (HttpRuntime.Cache[key] is MainViewModel cached)
            {
                return cached;
            }

            var alldivs = HttpRuntime.Cache["alldivs"] as List<RentalDivisions> ?? AllDivisions();
            var div = alldivs.FirstOrDefault(x => x.Name == name && x.FileTypeId == 1);
            if (div == null)
            {
                return new MainViewModel { divisionContents = new List<DivisionItems>(), restdivisions = new List<DivisionItems>() };
            }

            var contents = CurrentDivisionItems(div.Id);
            var rest = RestDivivsions(div.Id).Where(x => x.DivId != div.Id && x.IsMain).ToList();

            var vm = new MainViewModel
            {
                divData = FileData(div.Id),
                divisionContents = contents,
                restdivisions = rest,
                serviceForm = ServiceViewModel(House),
            };

            HttpRuntime.Cache.Insert(key, vm, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
            return vm;
        }

        public static PageViewModel PageView(string name)
        {
            var hId = House;
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var cacheKey = $"_pageView:{name}:{cul}";
            if (HttpRuntime.Cache[cacheKey] is PageViewModel cachedVm)
            {
                return cachedVm;
            }

            var alldivs = HttpRuntime.Cache["alldivs"] as List<RentalDivisions> ?? AllDivisions();
            var div = alldivs.FirstOrDefault(x => x.Name == name && x.FileTypeId == 2 && !string.IsNullOrEmpty(x.FilePath));
            if (div == null)
            {
                return new PageViewModel();
            }

            var photos = Imagelist(div.Id);
            var firstImage = photos.FirstOrDefault()?.ImagePath;
            var fImage = new featuredImage { imageUrl = firstImage };

            var ucl = (HttpContext.Current.User.IsInRole("Customer") || HttpContext.Current.User.IsInRole("Administrator")) ? "2" : "3";
            var texts = KeimenaList(div.Id).Where(x => x.uClass == ucl || x.uClass == "3").ToList();

            var vm = new PageViewModel
            {
                divData = FileData(div.Id),
                featuredImage = fImage,
                photos = photos,
                keimena = texts,
                suggestions = SuggestionsCached(),
            };

            HttpRuntime.Cache.Insert(cacheKey, vm, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
            return vm;
        }

        public static bool DivisionExists(string name, int id)
        {
            var alldivs = HttpRuntime.Cache["alldivs"] as List<RentalDivisions> ?? AllDivisions();
            return alldivs.Any(x => x.Name == name && x.FileTypeId == id);
        }

        public static ServiceFormModel ServiceViewModel(int hId)
        {
            var model = new ServiceFormModel();
            using (var db = CreateDb())
            {
                var servicesDiv = db.RentalDivisions
                .AsNoTracking()
                .FirstOrDefault(x => x.HouseId == hId && x.Active && x.Name == "services");
                var items = servicesDiv != null ? CurrentDivisionItems(servicesDiv.Id) : Enumerable.Empty<DivisionItems>();
                model.Services = items ?? Enumerable.Empty<DivisionItems>();
            }
            return model;
        }

        public static List<GalleryPhotos> GalleryPhotos()
        {
            var hId = House;
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var key = "_galleryPhotos:" + cul;

            if (HttpRuntime.Cache[key] is List<GalleryPhotos> cached)
            {
                return cached;
            }

            using (var db = CreateDb())
            {
                var gallery = db.RentalPhotos.AsNoTracking().Where(x => x.HouseId == hId && x.Main && x.Gallery && !string.IsNullOrEmpty(x.PhotoPath)).OrderBy(o => o.DisplayOrder).ToList();
                var list = new List<GalleryPhotos>(gallery.Count);
                foreach (var a in gallery)
                {
                    var data = GlobalData(a.FileTypeId, a.Id);
                    list.Add(new GalleryPhotos
                    {
                        ImagePath = PicMemoGallery(a.PhotoPath),
                        Title = data[0],
                        Text = data[2],
                        DispOrder = a.DisplayOrder,
                    });
                }

                HttpRuntime.Cache.Insert(key, list, langDependency(), DateTime.UtcNow.AddMinutes(5), Cache.NoSlidingExpiration);
                return list;
            }

        }

        public static List<GalleryPhotos> Imagelist(int divid)
        {
            var hId = House;
            var lg = Langu;
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var cacheKey = $"_imagelist:{divid}:{cul}";
            if (HttpRuntime.Cache[cacheKey] is List<GalleryPhotos> cached)
            {
                return cached;
            }

            using (var db = CreateDb())
            {
                var photos = db.RentalPhotos.AsNoTracking().Where(x => x.DivId == divid && x.Active && x.HouseId == hId && x.PhotoPath != null && x.PhotoPath != "").OrderByDescending(x => x.Main).ThenBy(x => x.DisplayOrder).Select(x => new { x.Id, x.DivId, x.FileTypeId, x.PhotoPath, x.DisplayOrder }).ToList();

                if (photos.Count == 0)
                {
                    HttpRuntime.Cache.Insert(cacheKey, new List<GalleryPhotos>(), langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                    return new List<GalleryPhotos>();
                }

                var ids = photos.Select(p => p.Id).ToList();
                var fileIds = photos.Select(p => p.FileTypeId).Distinct().ToList();

                var loc = db.RentalGlobalization
                    .AsNoTracking()
                    .Where(g => g.HouseId == hId
                             && g.LanguageId == lg
                             && ids.Contains(g.EntityId)
                             && g.FileId.HasValue
                             && fileIds.Contains(g.FileId.Value)
                             && (g.FieldType == "Title" || g.FieldType == "Text"))
                    .Select(g => new { FileId = g.FileId.Value, g.EntityId, g.FieldType, g.Value })
                    .ToList()
                    .GroupBy(g => new { g.FileId, g.EntityId })
                    .ToDictionary(
                        k => Tuple.Create(k.Key.FileId, k.Key.EntityId),
                        v => new
                        {
                            Title = v.FirstOrDefault(x => x.FieldType == "Title")?.Value ?? string.Empty,
                            Text = v.FirstOrDefault(x => x.FieldType == "Text")?.Value ?? string.Empty
                        });

                var result = new List<GalleryPhotos>(photos.Count);
                foreach (var a in photos)
                {
                    var fId = a.FileTypeId;
                    var key = Tuple.Create(fId, a.Id);
                    string title = string.Empty, text = string.Empty;
                    if (fId != 0 && loc.TryGetValue(key, out var val))
                    {
                        title = val.Title;
                        text = val.Text;
                    }

                    result.Add(new GalleryPhotos
                    {
                        PhotoId = a.Id,
                        DivId = a.DivId,
                        FileTypeId = a.FileTypeId,
                        ImagePath = PicMemoGallery(a.PhotoPath),
                        Title = title,
                        Text = text,
                        DispOrder = a.DisplayOrder,
                    });
                }

                HttpRuntime.Cache.Insert(cacheKey, result, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return result;
            }
        }

        public static string[] GlobalData(int fileId, int entityId)
        {
            var hId = House;
            var lg = Langu;

            try
            {
                using (var db = CreateDb())
                {

                    var query = db.RentalGlobalization
                        .AsNoTracking()
                        .Where(x => x.HouseId == hId && x.LanguageId == lg && x.FileId == fileId && x.EntityId == entityId);

                    // materialize and catch store/SQL errors
                    var glist = query.ToList();

                    var title = glist.FirstOrDefault(x => x.FieldType == "Title")?.Value ?? string.Empty;
                    var description = glist.FirstOrDefault(x => x.FieldType == "Description")?.Value ?? string.Empty;
                    var text = glist.FirstOrDefault(x => x.FieldType == "Text")?.Value ?? string.Empty;

                    return new[] { title, description, text };
                }
            }
            catch (Exception ex)
            {
                Logger.LogException(ex, "Global.GlobalData - query");

                return new[] { string.Empty, string.Empty, string.Empty };
            }
        }

        public static DivData FileData(int id)
        {
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var key = $"_fileData:{id}:{cul}";
            if (HttpRuntime.Cache[key] is DivData cached)
            {
                return cached;
            }

            using (var db = CreateDb())
            {
                var div = db.RentalDivisions.AsNoTracking().Where(d => d.Id == id).Select(d => new { d.Id, d.Parent, d.HtmlStyle, d.FileTypeId }).FirstOrDefault();

                if (div == null || div.Parent == null)
                {
                    return new DivData();
                }
                var names = GlobalData(div.FileTypeId, div.Id);

                var dto = new DivData
                {
                    Id = div.Id,
                    Parentid = div.Parent,
                    Html = div.HtmlStyle,
                    Title = names[0],
                    Description = names[1],
                    Text = names[2],
                    Viewtitle = names[0],
                };

                HttpRuntime.Cache.Insert(key, dto, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return dto;
            }
        }


        public static List<KeimenaList> KeimenaList(int parentDivId)
        {
            var hId = House;
            var lg = Langu;
            var cul = (System.Threading.Thread.CurrentThread.CurrentUICulture?.TwoLetterISOLanguageName ?? "en").ToLowerInvariant();
            var key = $"_keimena:{parentDivId}:{cul}";
            if (HttpRuntime.Cache[key] is List<KeimenaList> cached)
            {
                return cached;
            }

            var alldivs = HttpRuntime.Cache["alldivs"] as List<RentalDivisions> ?? AllDivisions();
            var childDivs = alldivs.Where(d => d.Parent == parentDivId)
                                   .OrderBy(x => x.DisplayOrder).ToList();

            if (childDivs.Count == 0)
            {
                HttpRuntime.Cache.Insert(key, new List<KeimenaList>(), langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return new List<KeimenaList>();
            }

            var childDivIds = childDivs.Select(d => d.Id).ToList();
            var childFileTypes = childDivs.Select(d => d.FileTypeId).Distinct().ToList();

            using (var db = CreateDb())
            {
                var headers = db.RentalGlobalization
.AsNoTracking()
.Where(g => g.HouseId == hId
            && g.LanguageId == lg
            && childDivIds.Contains(g.EntityId)
            && g.FileId.HasValue
            && childFileTypes.Contains(g.FileId.Value)
            && g.FieldType == "Title")
.Select(g => new { FileId = g.FileId.Value, g.EntityId, g.Value })
.ToList()
.GroupBy(g => new { g.FileId, g.EntityId })
.ToDictionary(k => Tuple.Create(k.Key.FileId, k.Key.EntityId), v => v.First().Value ?? string.Empty);

                var items = db.RentalKeimena.AsNoTracking().Where(x => childDivIds.Contains(x.DivId) && x.Active && x.HouseId == hId).OrderBy(x => x.DisplayOrder).Select(x => new { x.Id, x.DivId, x.FileTypeId, x.Icon, x.uClass }).ToList();

                var itemIds = items.Select(i => i.Id).ToList();
                var itemFileTypes = items.Select(i => i.FileTypeId).Distinct().ToList();

                var texts = db.RentalGlobalization
                    .AsNoTracking()
                    .Where(g => g.HouseId == hId
                                && g.LanguageId == lg
                                && itemIds.Contains(g.EntityId)
                                && g.FileId.HasValue
                                && itemFileTypes.Contains(g.FileId.Value)
                                && g.FieldType == "Text")
                    .Select(g => new { FileId = g.FileId.Value, g.EntityId, g.Value })
                    .ToList()
                    .GroupBy(g => new { g.FileId, g.EntityId })
                    .ToDictionary(k => Tuple.Create(k.Key.FileId, k.Key.EntityId), v => v.First().Value ?? string.Empty);

                var result = new List<KeimenaList>(childDivs.Count + items.Count);

                foreach (var d in childDivs)
                {
                    if (d.HasCategories)
                    {
                        var hdrKey = Tuple.Create(d.FileTypeId, d.Id);
                        _ = headers.TryGetValue(hdrKey, out var headerTitle);
                        result.Add(new KeimenaList
                        {
                            Text = headerTitle ?? string.Empty,
                            liClass = "headers",
                            uClass = "3"
                        });
                    }

                    foreach (var it in items.Where(i => i.DivId == d.Id))
                    {
                        var tKey = Tuple.Create(it.FileTypeId, it.Id);
                        _ = texts.TryGetValue(tKey, out var txt);
                        result.Add(new KeimenaList
                        {
                            KeimId = it.Id,
                            DivId = it.DivId,
                            FileTypeId = it.FileTypeId,
                            IconPath = it.Icon,
                            uClass = it.uClass,
                            Text = txt ?? string.Empty
                        });
                    }
                }

                HttpRuntime.Cache.Insert(key, result, langDependency(), DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return result;
            }
        }


        public static List<OtherRentals> Others(int? take = null)
        {
            var hId = House;

            using (var db = CreateDb())
            {
                var qHouses = db.RentalHouses.AsNoTracking().Where(x => x.HouseId != hId && x.Mite != null).Select(s => new { s.Website, s.Name, s.Address, s.HouseId });

                var others = (take.HasValue ? qHouses.Take(take.Value) : qHouses).ToList();
                if (others.Count == 0)
                {
                    return new List<OtherRentals>();
                }

                var ids = others.Select(o => o.HouseId).ToList();

                var photos = db.RentalPhotos
                    .AsNoTracking()
                    .Where(p => ids.Contains(p.HouseId) && p.Gallery && p.Active && p.PhotoPath != null)
                    .OrderByDescending(p => p.Main)
                    .ThenBy(p => p.DisplayOrder)
                    .Select(p => new { p.HouseId, p.PhotoPath })
                    .ToList()
                    .GroupBy(p => p.HouseId)
                    .ToDictionary(g => g.Key, g => g.First().PhotoPath);

                var result = others.Select(oth => new OtherRentals
                {
                    website = oth.Website,
                    rname = oth.Name,
                    address = oth.Address,
                    photo = photos.TryGetValue(oth.HouseId, out var path) ? PictureForGallery(path, oth.HouseId) : string.Empty
                }).ToList();

                return result;
            }
        }

        public static List<OtherRentals> OthersCached(int? take = null)
        {
            var key = take.HasValue ? "_others:take=" + take.Value : "_others";
            if (HttpRuntime.Cache[key] is List<OtherRentals> cached)
            {
                return cached;
            }

            var list = Others(take);
            HttpRuntime.Cache.Insert(key, list, null, DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
            return list;
        }

        public static ReviewsFeat ReviewsModel()
        {
            var act = reviews();
            if (act.Count == 0)
            {
                return new ReviewsFeat { reviewsList = new List<RentalReviews>(), feature = new RentalReviews(), countRevs = 0 };
            }

            var featured = act.FirstOrDefault(x => (x.Rating ?? string.Empty).Trim() == "5" && (x.Comment ?? string.Empty).Length > 150) ?? new RentalReviews();
            return new ReviewsFeat { reviewsList = act, feature = featured, countRevs = act.Count };
        }

        public static List<RentalReviews> reviews()
        {
            const string key = "_reviews";
            if (HttpRuntime.Cache[key] is List<RentalReviews> cached)
            {
                return cached;
            }
            var hId = House;

            using (var db = CreateDb())
            {
                var list = db.RentalReviews.AsNoTracking().Where(x => x.HouseId == hId && x.Active).Include(r => r.RentalMedia).OrderByDescending(o => o.ComDate).ToList();

                HttpRuntime.Cache.Insert(key, list, null, DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return list;
            }
        }

        public static ReviewsFeat ReviewsModelCached()
        {
            const string key = "_reviews_feat";
            if (HttpRuntime.Cache[key] is ReviewsFeat cached)
            {
                return cached;
            }

            var r = ReviewsModel();
            HttpRuntime.Cache.Insert(key, r, null, DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
            return r;
        }

        public static List<RentalSuggestions> SuggestionsCached()
        {
            const string key = "_suggestions";
            if (HttpRuntime.Cache[key] is List<RentalSuggestions> cached)
            {
                return cached;
            }

            var hId = House;
            using (var db = CreateDb())
            {
                var list = db.RentalSuggestions.AsNoTracking().Where(x => x.HouseId == hId).Include(r => r.RentalSugCat).ToList();

                HttpRuntime.Cache.Insert(key, list, null, DateTime.UtcNow.AddMinutes(10), Cache.NoSlidingExpiration);
                return list;
            }
        }

        public static List<RentalBookTemp> bookFinal()
        {
            var hId = House;

            using (var db = CreateDb())
            {
                return db.RentalBookTemp.Include(i => i.RentalGuest).Where(x => x.HouseId == hId && x.EndDate > DateTime.Now && x.Confirmed).ToList();
            }
        }

        public static bool validOffers()
        {
            var hId = House;
            var offerDays = new List<DateTime>();

            using (var db = CreateDb())
            {
                var offers = db.RentalPrice.AsNoTracking().Where(x => x.HouseId == hId && x.WeekEndDate > DateTime.Now && !x.Blocked && (x.Offer > 0 || x.Discount > 0)).OrderBy(o => o.WeekEndDate).ToList();

                foreach (var row in offers)
                {
                    for (var d = (DateTime)row.WeekStartDate; d <= row.WeekEndDate; d = d.AddDays(1))
                    {
                        offerDays.Add(d.Date);
                    }
                }
            }
            var booked = new List<DateTime>();
            foreach (var b in bookFinal())
            {
                for (var d = b.StartDate; d <= b.EndDate; d = d.AddDays(1))
                {
                    booked.Add(d.Date);
                }
            }

            return offerDays.Any(x => !booked.Contains(x));
        }

        public static List<RentalPrice> priceOffers()
        {
            var hId = House;
            var list = new List<RentalPrice>();
            if (validOffers())
            {
                using (var db = CreateDb())
                {
                    list = db.RentalPrice.AsNoTracking().Where(x => x.HouseId == hId && x.WeekEndDate > DateTime.Now && !x.Blocked && (x.Offer > 0 || x.Discount > 0)).OrderBy(o => o.WeekEndDate).ToList();
                }
            }
            return list;
        }

        public static int BookGetStatus(RentalBookTemp rbook)
        {
            return rbook.Canceled ? 4 : rbook.Paid > 0 ? (rbook.Paid == rbook.Amount) ? 3 : 2 : 1;
        }

        public static BookViewModel BookView(NewReservation reservation)
        {
            var hId = House;
            var isAdmin = HttpContext.Current.User.IsInRole("Administrator");

            var alldivs = HttpRuntime.Cache["alldivs"] as List<RentalDivisions> ?? AllDivisions();
            var bookDiv = alldivs.FirstOrDefault(x => string.Equals(x.FilePath, "Book", StringComparison.OrdinalIgnoreCase));
            var bookDivId = bookDiv?.Id ?? 0;

            var rest = bookDivId > 0
                ? RestDivivsions(bookDivId).Where(x => x.DivId != bookDivId && x.IsMain).ToList()
                : new List<DivisionItems>();

            var offers = priceOffers();
            var dataAll = bookFinal();

            var data = dataAll
                .Where(x => x.Details == "House reservation")
                .Select(s => new
                {
                    title = isAdmin ? s.RentalGuest.Name : Resources.Resources.Unavailable,
                    start = s.StartDate,
                    end = s.EndDate,
                    backgroundColor = "gray",
                    allDay = true,
                    extendedProps = new { description = "" },
                })
                .ToList();

            var data2 = dataAll
                .Where(x => x.Details == "CLOSED - Not available")
                .Select(s => new
                {
                    title = "",
                    start = s.StartDate,
                    end = Convert.ToDateTime(s.EndDate).AddDays(1),
                    backgroundColor = "gray",
                    allDay = true,
                    extendedProps = new { description = "" },
                    display = "background",
                })
                .ToList();

            var d0 = data.Count > 0 ? JsonConvert.SerializeObject(data).Trim('[', ']') : "";
            var d2 = data2.Count > 0 ? JsonConvert.SerializeObject(data2).Trim('[', ']') : "";
            var json = string.IsNullOrEmpty(d0)
                ? (string.IsNullOrEmpty(d2) ? "" : d2)
                : (string.IsNullOrEmpty(d2) ? d0 : d0 + "," + d2);

            using (var db = CreateDb())
            {
                var lday = db.RentalPrice.AsNoTracking().Where(x => x.HouseId == hId && x.WeekDays > 0).OrderByDescending(o => o.WeekStartDate).Select(s => s.WeekEndDate).FirstOrDefault();

                var months = 0;
                if (lday.HasValue)
                {
                    months = (int)Math.Floor((lday.Value - DateTime.Now).Days / (365.25 / 12));
                }
                var vm = new BookViewModel
                {
                    events = json,
                    mindays = MindaysCalc(),
                    lastday = lday.HasValue
                        ? (lday.Value.ToUniversalTime() - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalMilliseconds
                        : 0,
                    offers = offers.ToList(),
                    monthcount = months,
                    restdivisions = rest,
                    newReservation = reservation,
                    reviews = ReviewsModelCached(),
                };

                HttpRuntime.Cache.Insert("_bookView", vm, langDependency(), DateTime.UtcNow.AddMinutes(5), Cache.NoSlidingExpiration);
                return vm;
            }
        }

        public static int InsertOrUpdateGuest(RentalTemporary newtemp)
        {
            using (var db = CreateDb())
            {
                var guest = newtemp.GuestId > 0 ? db.RentalGuest.Find(newtemp.GuestId) : new RentalGuest();
                guest.Name = newtemp.GuestName;
                guest.Email = newtemp.Email;
                guest.CountryId = newtemp.CountryId;
                guest.Language = HttpRuntime.Cache["_lang"] != null ? (int)HttpRuntime.Cache.Get("_lang") : Langu;
                guest.tel1 = newtemp.tel == null ? null : Regex.Replace(newtemp.tel, @"\s+", "");
                guest.AcceptsEmail = true;

                try
                {
                    if (newtemp.GuestId > 0)
                    {
                        db.Entry(guest).State = EntityState.Modified;
                    }
                    else
                    {
                        _ = db.RentalGuest.Add(guest);
                    }
                    _ = db.SaveChanges();
                }
                catch (Exception ex)
                {
                    Logger.LogException(ex, "Global.cs - InsertOrUpdateGuest");
                }
                return guest.GuestId;
            }
        }


        public static int MindaysCalc()
        {
            var hId = House;
            var lday = DateTime.Now.Date;

            using (var db = CreateDb())
            {
                int housemin = (short)db.RentalHouses.AsNoTracking().Where(x => x.HouseId == hId).Select(s => s.MinDays).FirstOrDefault();
                var newmin = housemin;

                var checkdays = db.RentalBookTemp.AsNoTracking().Where(x => x.HouseId == hId && x.EndDate > DateTime.Now).OrderBy(o => o.StartDate).ToList();

                foreach (var day in checkdays)
                {
                    var diff = (day.StartDate - lday).Days;
                    if (diff >= (housemin / 2) && diff < housemin && diff < newmin)
                    {
                        if (!db.RentalExceptions.Any(x => x.StartDate == lday && x.EndDate == day.StartDate && x.HouseId == hId))
                        {
                            var exce = new RentalExceptions
                            {
                                StartDate = lday,
                                EndDate = day.StartDate,
                                HouseId = hId,
                                Active = true,
                                DayDiff = diff
                            };
                            _ = db.RentalExceptions.Add(exce);
                            _ = db.SaveChanges();
                        }
                    }
                    lday = day.EndDate;
                }
                return newmin;
            }
        }

        public static void FixExceptions()
        {
            using (var db = CreateDb())
            {
                db.RentalExceptions.Where(x => x.StartDate < DateTime.Now).ToList().ForEach(f => f.Active = false);
                _ = db.SaveChanges();
            }
        }


        public static string ImageDisplayBase64(byte[] photo)
        {
            if (photo == null)
            {
                return "";
            }

            var base64 = Convert.ToBase64String(photo);
            return $"data:image/png;base64,{base64}";
        }

        public static string GetGuestLanguage(RentalTemporary temp)
        {
            using (var db = CreateDb())
            {
                var languageId = db.RentalCountry.Find(temp.CountryId)?.LanguageId ?? 0;
                var languageCode = languageId > 0 ? db.RentalLanguage.Find(languageId)?.UniqueSeoCode : "en";
                return languageCode;
            }
        }

        // WebP existence memo (κοινό για όλα τα helpers)
        private static readonly ConcurrentDictionary<string, bool> WebpExists =
            new ConcurrentDictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        // Memoized mapping για gallery/imagelist εικόνες (χωρίς DB)
        private static readonly ConcurrentDictionary<string, string> GalleryMap =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static bool AcceptsWebp()
        {
            var ctx = HttpContext.Current;
            if (ctx == null)
            {
                return false;
            }

            var items = ctx.Items;
            if (items["__accepts_webp"] is bool b)
            {
                return b;
            }

            var accept = ctx.Request?.Headers?["Accept"] ?? string.Empty;
            var res = accept.IndexOf("image/webp", StringComparison.OrdinalIgnoreCase) >= 0;
            items["__accepts_webp"] = res;
            return res;
        }

        public sealed class PhotoPathMappingRow
        {
            public string PhotoPath { get; set; }
            public string PhotoPathV2 { get; set; }
        }

        public static string LocalPhotoPath(
            string rawPath, int houseId)
        {
            if (string.IsNullOrWhiteSpace(rawPath))
                return string.Empty;

            var path = rawPath.Trim().Replace('\\', '/');

            if (!path.StartsWith("/img/", StringComparison.OrdinalIgnoreCase) &&
                !path.StartsWith("~/img/", StringComparison.OrdinalIgnoreCase))
                return rawPath;

            path = "/" + path.TrimStart('~', '/');

            var key = "_photoPathsV2:" + houseId;

            var map = HttpRuntime.Cache[key]
                as Dictionary<string, string>;

            if (map == null)
            {
                using (var db = CreateDb())
                {
                    map = db.Database.SqlQuery<PhotoPathMappingRow>(
                        @"SELECT PhotoPath, PhotoPathV2
                          FROM dbo.RentalPhotos
                          WHERE HouseId = @p0
                            AND PhotoPath IS NOT NULL
                            AND PhotoPathV2 IS NOT NULL
                          ORDER BY Id", houseId)
                        .ToList()
                        .GroupBy(x => x.PhotoPath,
                            StringComparer.OrdinalIgnoreCase)
                        .ToDictionary(g => g.Key,
                            g => g.First().PhotoPathV2,
                            StringComparer.OrdinalIgnoreCase);
                }

                HttpRuntime.Cache.Insert(key, map, null,
                    DateTime.UtcNow.AddMinutes(5),
                    Cache.NoSlidingExpiration);
            }

            string mapped;
            if (map.TryGetValue(path, out mapped))
                return mapped;

            if (Regex.IsMatch(path, @"\.(jpg|webp)$",
                RegexOptions.IgnoreCase))
            {
                string folder = null;

                if (houseId == 1) folder = "/img/11/";
                if (houseId == 2) folder = "/img/12/";

                if (folder != null &&
                    !File.Exists(HostingEnvironment.MapPath("~" + path)))
                {
                    var candidate = folder + Path.GetFileName(path);

                    if (File.Exists(HostingEnvironment.MapPath("~" + candidate)))
                        return candidate;
                }
            }
            return rawPath;
        }

        public static string PictureForGallery(string picturePath)
        {
            return PictureForGallery(picturePath, House);
        }

        private static string PictureForGallery(
            string picturePath, int houseId)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(picturePath))
                {
                    return string.Empty;
                }

                picturePath = LocalPhotoPath(picturePath, houseId);
                if (!string.Equals(Path.GetExtension(picturePath), ".jpg", StringComparison.OrdinalIgnoreCase))
                {
                    return picturePath;
                }

                var accepts = AcceptsWebp();
                var webpRel = Path.ChangeExtension(picturePath, ".webp");

                var hasWebp = WebpExists.GetOrAdd(webpRel, rel =>
                {
                    try
                    {
                        var abs = HostingEnvironment.MapPath(rel);
                        return !string.IsNullOrEmpty(abs) && File.Exists(abs) && new FileInfo(abs).Length > 100;
                    }
                    catch { return false; }
                });

                return accepts && hasWebp ? webpRel : picturePath;
            }
            catch { return picturePath ?? string.Empty; }
        }

        public static string PicMemoGallery(string rawPath)
        {
            return string.IsNullOrWhiteSpace(rawPath) ? string.Empty : PictureForGallery(rawPath);
        }

    }
}
