using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Web;
using System.Web.Mvc;
using NikooSystem.Helpers;
using NikooSystem.Models.Store;
using NikooSystem.Services;

namespace NikooSystem.Controllers
{
    /// <summary>
    /// The store owner's panel. This file holds sign-in, the dashboard, the setup wizard and settings; the catalogue, sales
    /// and content sections are in the other ShopAdminController.*.cs files.
    /// </summary>
    [ShopAdminOnly]
    [NoIndex]
    public partial class ShopAdminController : ShopBaseController
    {
        [HttpGet]
        [AllowAnonymous]
        public ActionResult Login()
        {
            if (IsShopAdmin) return ToAction("Index");
            RememberCompany();
            return View(new StoreLoginVm());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public ActionResult Login(StoreLoginVm model)
        {
            if (!ModelState.IsValid) return View(model);
            if (string.Equals(model.Username, CurrentSettings.AdminUsername, StringComparison.OrdinalIgnoreCase) &&
                PasswordHelper.Verify(model.Password, CurrentSettings.AdminPasswordHash))
            {
                SignInOwner(CurrentSettings.AdminUsername);
                return ToAction("Index");
            }
            var staff = TenantStore.AuthenticatePanelUser(CompanyCode, model.Username, model.Password);
            if (staff != null)
            {
                SignInPanelUser(staff);
                return ToAction("Index");
            }
            ModelState.AddModelError("", "نام کاربری یا رمز عبور اشتباه است.");
            return View(model);
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<ActionResult> ForgotPassword(string mobile)
        {
            mobile = BookingTime.NormalizeMobile(mobile);
            if (mobile == null)
            {
                ModelState.AddModelError("", "شماره موبایل معتبر نیست.");
                return View("Login", new StoreLoginVm());
            }
            if (string.IsNullOrWhiteSpace(Tenant?.OwnerMobile) || !string.Equals(Tenant.OwnerMobile.Trim(), mobile, StringComparison.Ordinal))
            {
                ModelState.AddModelError("", "این موبایل با مالک فروشگاه تطبیق ندارد.");
                return View("Login", new StoreLoginVm { Username = mobile });
            }
            var temporary = PasswordHelper.GenerateTemporaryPassword();
            var settings = CurrentSettings;
            settings.AdminPasswordHash = PasswordHelper.Hash(temporary);
            TenantStore.SaveSettings(settings);

            var siteName = BaleNotifier.SiteName(CompanyCode);
            var sms = await SmsService.SendPasswordAsync(CompanyCode, mobile, temporary, siteName);
            if (sms.Success)
            {
                Ok("رمز موقت مدیر پیامک شد.");
                return ToAction("Login");
            }

            if (BaleNotifier.Recipients(CompanyCode).Count > 0)
            {
                var text = "🔐 بازیابی رمز مدیر فروشگاه\n"
                    + "فروشگاه: " + siteName + "\n"
                    + "موبایل مالک: " + mobile + "\n"
                    + "رمز موقت جدید: " + temporary + "\n"
                    + "بعد از ورود، رمز را عوض کنید.";
                var error = await BaleNotifier.SendToRecipientsAsync(CompanyCode, text);
                if (error == null)
                {
                    Ok("رمز موقت مدیر در بله ارسال شد.");
                    return ToAction("Login");
                }
                ModelState.AddModelError("", "ارسال رمز ممکن نشد. پیامک: " + sms.Error + " — بله: " + error);
                return View("Login", new StoreLoginVm { Username = mobile });
            }

            ModelState.AddModelError("", sms.Error
                ?? "برای بازیابی رمز، اعتبار پیامک را شارژ کنید یا حساب بله را در «اطلاع‌رسانی بله» وصل کنید.");
            return View("Login", new StoreLoginVm { Username = mobile });
        }

        /// <summary>Remembers a real store for the main-menu login. Sample sites are left out so that menu does not open a demo.</summary>
        private void RememberCompany()
        {
            if (TenantStore.IsDemo(CompanyCode)) return;
            Response.Cookies.Add(new HttpCookie("nk_last_company", CompanyCode ?? "")
            {
                Expires = DateTime.Now.AddMonths(6),
                HttpOnly = true,
                Path = "/"
            });
        }

        /// <summary>Opens the sample site's admin panel for a visitor of the product page. Real stores stay behind the login.</summary>
        [HttpGet]
        [AllowAnonymous]
        public ActionResult Visit()
        {
            if (!TenantStore.IsDemo(CompanyCode) || CurrentSettings == null)
                return HttpNotFound();
            SignInOwner(string.IsNullOrWhiteSpace(CurrentSettings.AdminUsername) ? "admin" : CurrentSettings.AdminUsername);
            return ToAction("Index");
        }

        [AllowAnonymous]
        public ActionResult Logout()
        {
            RememberCompany();
            IsShopAdmin = false;
            return ToAction("Login");
        }

        /// <summary>Tutorial pages with their current and recorded fingerprints; read by tools/tutorials/record.mjs.</summary>
        [HttpGet]
        public ActionResult TutorialIndex()
        {
            return Json(TutorialService.Statuses(), JsonRequestBehavior.AllowGet);
        }

        public ActionResult Index()
        {
            ViewBag.DashboardPins = ResolveDashboardPins();
            ViewBag.Checklist = BuildChecklist();
            ViewBag.Visits = VisitStats.Report(CompanyCode);
            if (Kind.IsCoach)
            {
                CoachStore.Ensure(CompanyCode);
                var members = CoachStore.Members(CompanyCode);
                ViewBag.MemberCount = members.Count;
                ViewBag.ActivePackages = members.Count(NikooSystem.Helpers.CoachProgram.PackageOpen);
                ViewBag.StoppedCount = members.Count(m => m.Safety == "stopped");
                ViewBag.CheckInsToday = CoachStore.CheckInsToday(CompanyCode);
                ViewBag.UnreadMessages = TenantStore.CountUnreadMessages(CompanyCode);
                return View();
            }
            if (Kind.IsContent)
            {
                ViewBag.PostCount = TenantStore.CountPosts(CompanyCode);
                ViewBag.PostViews = TenantStore.TotalPostViews(CompanyCode);
                ViewBag.PendingComments = TenantStore.CountPendingComments(CompanyCode);
                ViewBag.UnreadMessages = TenantStore.CountUnreadMessages(CompanyCode);
                ViewBag.LatestPosts = TenantStore.PostGrid(CompanyCode, new PostGridQuery { Size = 10 }).ToList();
                return View();
            }
            if (Kind.Schedules)
            {
                KeepDemoAppointmentsFresh();
                var today = DateTime.Today;
                var monthStart = TenantStore.PersianMonthStart(today);
                var active = new[] { AppointmentStatus.Confirmed, AppointmentStatus.Completed, AppointmentStatus.PendingPayment };
                ViewBag.TodayCount = TenantStore.CountAppointmentsToday(CompanyCode);
                ViewBag.WeekCount = TenantStore.CountAppointments(CompanyCode, DateTime.Now, today.AddDays(8), active);
                ViewBag.MonthRevenue = TenantStore.BookingRevenue(CompanyCode, monthStart, today.AddDays(1));
                ViewBag.MonthNoShows = TenantStore.CountAppointments(CompanyCode, monthStart, today.AddDays(1), AppointmentStatus.NoShow);
                ViewBag.UnreadMessages = TenantStore.CountUnreadMessages(CompanyCode);
                ViewBag.TodayAgenda = TenantStore.AppointmentsBetween(CompanyCode, today, today.AddDays(1))
                    .Where(a => a.Status != AppointmentStatus.Cancelled).ToList();
                if (Kind.IsCampus)
                {
                    ViewBag.ClassCount = TenantStore.CountClasses(CompanyCode);
                    ViewBag.FacilityCount = TenantStore.CountFacilities(CompanyCode);
                    ViewBag.EnrollmentToday = TenantStore.CountEnrollmentsToday(CompanyCode);
                    ViewBag.FacilityToday = TenantStore.CountFacilityBookingsToday(CompanyCode);
                }
                return View();
            }
            if (Kind.IsRepair)
            {
                var jobs = TenantStore.GetRepairJobs(CompanyCode);
                ViewBag.OpenCount = jobs.Count(j => j.IsOpen);
                ViewBag.ReadyCount = jobs.Count(j => j.Status == RepairStatus.Ready);
                ViewBag.PickupCount = jobs.Count(j => j.Status == RepairStatus.Requested || j.Status == RepairStatus.PickupAssigned || j.Status == RepairStatus.PickedUp);
                ViewBag.UnreadMessages = TenantStore.CountUnreadMessages(CompanyCode);
                ViewBag.RecentRepairs = jobs.Take(8).ToList();
                return View();
            }
            if (Kind.IsMenu)
            {
                ViewBag.ItemCount = TenantStore.CountProducts(CompanyCode);
                ViewBag.OpenCalls = TenantStore.OpenWaiterCallCount(CompanyCode);
                ViewBag.UnreadMessages = TenantStore.CountUnreadMessages(CompanyCode);
                ViewBag.RecentCalls = TenantStore.GetWaiterCalls(CompanyCode).Take(8).ToList();
                return View();
            }

            ViewBag.ProductCount = TenantStore.CountProducts(CompanyCode);
            ViewBag.OrderCount = TenantStore.CountOrders(CompanyCode);
            ViewBag.CustomerCount = TenantStore.CountCustomers(CompanyCode);
            ViewBag.Revenue = TenantStore.Revenue(CompanyCode);
            ViewBag.UnreadMessages = TenantStore.CountUnreadMessages(CompanyCode);
            ViewBag.RecentOrders = TenantStore.RecentOrders(CompanyCode, 8);
            ViewBag.LowStock = Kind.IsShop
                ? TenantStore.LowStockProducts(CompanyCode, CurrentSettings.LowStockThreshold, 8).ToList()
                : new List<StoreProduct>();
            return View();
        }

        [HttpGet]
        public ActionResult MyDashboard()
        {
            var nav = BuildPanelNav();
            var saved = TenantStore.GetDashboardPins(CompanyCode, CurrentPanelUserId);
            var selected = saved.Count > 0 ? saved : ShopAdminNav.DefaultPins(Kind).ToList();
            ViewBag.NavGroups = nav;
            ViewBag.SelectedPins = selected;
            ViewBag.MaxPins = ShopAdminNav.MaxPins;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult MyDashboard(string[] pins)
        {
            var allowed = new HashSet<string>(
                ShopAdminNav.Flatten(BuildPanelNav()).Select(i => i.Action),
                StringComparer.OrdinalIgnoreCase);
            var cleaned = (pins ?? new string[0])
                .Where(p => !string.IsNullOrWhiteSpace(p) && allowed.Contains(p.Trim())
                    && !string.Equals(p, "Index", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(p, "MyDashboard", StringComparison.OrdinalIgnoreCase))
                .Select(p => p.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(ShopAdminNav.MaxPins)
                .ToList();
            TenantStore.SaveDashboardPins(CompanyCode, CurrentPanelUserId, cleaned);
            return Ok("داشبورد شخصی ذخیره شد.", "Index");
        }

        private List<ShopAdminNavItem> ResolveDashboardPins()
        {
            var nav = BuildPanelNav();
            var saved = TenantStore.GetDashboardPins(CompanyCode, CurrentPanelUserId);
            var keys = saved.Count > 0 ? saved : ShopAdminNav.DefaultPins(Kind).ToList();
            var pins = ShopAdminNav.ResolvePins(nav, keys);
            if (pins.Count == 0)
                pins = ShopAdminNav.ResolvePins(nav, ShopAdminNav.DefaultPins(Kind));
            return pins;
        }

        private List<ShopAdminNavGroup> BuildPanelNav()
        {
            var tenant = ViewBag.Tenant as TenantInfo;
            return ShopAdminNav.Build(
                Kind,
                CompanyCode,
                null,
                CurrentPanelRole,
                PanelAccess.IsOwner(CurrentPanelRole),
                CurrentSettings,
                tenant != null && tenant.IsRenewalDue(),
                tenant?.StoreType);
        }

        private List<SetupChecklistItem> BuildChecklist()
        {
            var s = CurrentSettings;
            var items = new List<SetupChecklistItem>
            {
                new SetupChecklistItem
                {
                    Title = "لوگو و نام سایت",
                    Hint = "لوگوی خودتان را بارگذاری کنید تا مخاطب سایت را بشناسد.",
                    Done = TenantProvisioningService.HasCustomLogo(s),
                    Url = SetupUrl(1)
                },
                new SetupChecklistItem
                {
                    Title = "اطلاعات تماس",
                    Hint = "تلفن و آدرس در فوتر و صفحه تماس نمایش داده می‌شود.",
                    Done = !string.IsNullOrWhiteSpace(s.Phone) && !string.IsNullOrWhiteSpace(s.Address),
                    Url = SetupUrl(1)
                }
            };

            if (Kind.IsContent)
            {
                items.Add(new SetupChecklistItem
                {
                    Title = "انتشار اولین مطلب واقعی",
                    Hint = "خبر یا مقاله خودتان را با تصویر و خلاصه منتشر کنید.",
                    Done = TenantStore.CountPosts(CompanyCode, false) > 0,
                    Url = SetupUrl(3)
                });
                items.Add(new SetupChecklistItem
                {
                    Title = "حذف مطالب نمونه",
                    Hint = "مطالب نمونه فقط برای نمایش ظاهر سایت هستند.",
                    Done = TenantStore.CountPosts(CompanyCode, true) == 0,
                    Url = SetupUrl(3)
                });
            }
            else if (Kind.Schedules)
            {
                items.Add(new SetupChecklistItem
                {
                    Title = Kind.IsCampus ? "تعریف کلاس خصوصی واقعی" : "تعریف خدمات واقعی",
                    Hint = Kind.IsCampus
                        ? "جلسه خصوصی را با مدت، هزینه و حضوری یا آنلاین بودن تعریف کنید."
                        : "خدمت خودتان را با مدت و هزینه تعریف کنید تا مراجعان برایش نوبت بگیرند.",
                    Done = TenantStore.CountServices(CompanyCode, false) > 0,
                    Url = SetupUrl(3)
                });
                items.Add(new SetupChecklistItem
                {
                    Title = Kind.IsCampus ? "معرفی مدرس‌ها و ساعت کاری" : "معرفی متخصصان و ساعت کاری",
                    Hint = Kind.IsCampus
                        ? "مدرس و مربی واقعی را با ساعت کاری‌شان جایگزین کنید؛ کلاس خصوصی از همین ساعت‌ها ساخته می‌شود."
                        : "متخصصان نمونه را با افراد واقعی و ساعت کاری‌شان جایگزین کنید؛ نوبت‌ها از همین ساعت‌ها ساخته می‌شوند.",
                    Done = TenantStore.CountStaff(CompanyCode, false) > 0 && TenantStore.CountStaff(CompanyCode, true) == 0,
                    Url = Url.Action("Staff", new { company = CompanyCode })
                });
                if (Kind.IsCampus)
                {
                    items.Add(new SetupChecklistItem
                    {
                        Title = "یک کلاس گروهی واقعی",
                        Hint = "دوره یا کلاس را با روز، ساعت، ظرفیت و شهریه تعریف کنید.",
                        Done = TenantStore.CountClasses(CompanyCode, false) > 0,
                        Url = Url.Action("Classes", new { company = CompanyCode })
                    });
                    items.Add(new SetupChecklistItem
                    {
                        Title = "یک سالن یا زمین واقعی",
                        Hint = "سالن فوتبال، میز پینگ‌پونگ یا هر فضای ساعتی را با قیمت و ساعت باز بودن تعریف کنید.",
                        Done = TenantStore.CountFacilities(CompanyCode, false) > 0,
                        Url = Url.Action("Facilities", new { company = CompanyCode })
                    });
                }
                items.Add(new SetupChecklistItem
                {
                    Title = Kind.IsCampus ? "حذف نمونه‌ها" : "حذف خدمات نمونه",
                    Hint = "موارد نمونه فقط برای نمایش ظاهر سایت هستند.",
                    Done = TenantStore.CountServices(CompanyCode, true) == 0
                        && (!Kind.IsCampus || (TenantStore.CountClasses(CompanyCode, true) == 0 && TenantStore.CountFacilities(CompanyCode, true) == 0)),
                    Url = SetupUrl(3)
                });
                items.Add(new SetupChecklistItem
                {
                    Title = Kind.IsCampus ? "دریافت شهریه و بیعانه" : "دریافت بیعانه آنلاین",
                    Hint = Kind.IsCampus
                        ? "با اتصال زرین‌پال، شهریه کلاس و اجاره سالن آنلاین گرفته می‌شود و برای کلاس خصوصی درصد بیعانه را تعیین می‌کنید."
                        : "با اتصال زرین‌پال و تعیین درصد بیعانه، نوبت‌های بدون مراجعه کم می‌شود.",
                    Done = s.EnablePayment && TenantProvisioningService.HasValidMerchant(s) && (Kind.IsCampus || s.BookingDepositPercent > 0),
                    Optional = true,
                    Url = SetupUrl(4)
                });
            }
            else if (Kind.IsRepair)
            {
                items.Add(new SetupChecklistItem
                {
                    Title = "ثبت اولین پذیرش واقعی",
                    Hint = "دستگاهی را که نمونه نیست در پذیرش جدید ثبت کنید.",
                    Done = TenantStore.CountRepairs(CompanyCode, false) > 0,
                    Url = Url.Action("NewRepair", new { company = CompanyCode })
                });
                items.Add(new SetupChecklistItem
                {
                    Title = "حذف برگه‌های نمونه",
                    Hint = "برگه‌های نمونه فقط برای دیدن مسیر کار هستند. وضعیت‌شان را تحویل‌شده یا لغو بگذارید، یا همان را در کار واقعی ویرایش کنید.",
                    Done = TenantStore.CountRepairs(CompanyCode, true) == 0,
                    Optional = true,
                    Url = Url.Action("Repairs", new { company = CompanyCode })
                });
                items.Add(new SetupChecklistItem
                {
                    Title = "اتصال درگاه پرداخت زرین‌پال",
                    Hint = "برای تعمیرگاه اختیاری است؛ دریافت نقد و کارت از صفحه برگه انجام می‌شود.",
                    Done = s.EnablePayment && TenantProvisioningService.HasValidMerchant(s),
                    Optional = true,
                    Url = SetupUrl(4)
                });
            }
            else if (Kind.IsCoach)
            {
                items.Add(new SetupChecklistItem
                {
                    Title = "قیمت دوره ۸ هفته",
                    Hint = "اگر صفر بماند، فروش آنلاین بسته است و دسترسی را می‌توانید برای هر عضو دستی باز کنید.",
                    Done = CoachStore.Price(CompanyCode) > 0,
                    Optional = true,
                    Url = Url.Action("CoachProgram", new { company = CompanyCode })
                });
                items.Add(new SetupChecklistItem
                {
                    Title = "درگاه پرداخت دوره",
                    Hint = "پرداخت دوره به حساب زرین‌پال خود برنامه می‌رود. بدون درگاه، هفته اول باز می‌ماند.",
                    Done = s.EnablePayment && TenantProvisioningService.HasValidMerchant(s),
                    Optional = true,
                    Url = SetupUrl(4)
                });
            }
            else if (Kind.IsMenu)
            {
                items.Add(new SetupChecklistItem
                {
                    Title = "افزودن اولین آیتم واقعی منو",
                    Hint = "غذا یا نوشیدنی خودتان را با قیمت اضافه کنید. موجودی صفر یعنی روی منو ناموجود است.",
                    Done = TenantStore.CountProducts(CompanyCode, false) > 0,
                    Url = SetupUrl(3)
                });
                items.Add(new SetupChecklistItem
                {
                    Title = "حذف نمونه‌ها",
                    Hint = "آیتم‌های نمونه فقط برای نمایش ظاهر منو هستند.",
                    Done = TenantStore.CountProducts(CompanyCode, true) == 0,
                    Url = SetupUrl(3)
                });
                items.Add(new SetupChecklistItem
                {
                    Title = "چاپ کارت QR میزها",
                    Hint = "کارت هر میز را چاپ کنید تا مشتری با دوربین موبایل منو را باز کند.",
                    Done = false,
                    Optional = true,
                    Url = Url.Action("MenuQr", new { company = CompanyCode })
                });
            }
            else
            {
                var itemName = Kind.IsDigital ? "دوره یا کتاب" : "محصول";
                items.Add(new SetupChecklistItem
                {
                    Title = "افزودن اولین " + itemName + " واقعی",
                    Hint = Kind.IsDigital ? "کتاب یا دوره خودتان را اضافه کنید و فایل‌ها و جلسه‌هایش را بارگذاری کنید." : "محصول خودتان را با عکس و قیمت اضافه کنید.",
                    Done = TenantStore.CountProducts(CompanyCode, false) > 0,
                    Url = SetupUrl(3)
                });
                items.Add(new SetupChecklistItem
                {
                    Title = "حذف نمونه‌ها",
                    Hint = "موارد نمونه فقط برای نمایش ظاهر سایت هستند.",
                    Done = TenantStore.CountProducts(CompanyCode, true) == 0,
                    Url = SetupUrl(3)
                });
                items.Add(new SetupChecklistItem
                {
                    Title = "اتصال درگاه پرداخت زرین‌پال",
                    Hint = Kind.IsDigital
                        ? "بدون درگاه، خریدار تا تأیید دستی شما به فایل‌ها دسترسی ندارد."
                        : "بدون درگاه، سفارش ثبت می‌شود ولی پرداخت آنلاین انجام نمی‌شود.",
                    Done = s.EnablePayment && TenantProvisioningService.HasValidMerchant(s),
                    Url = SetupUrl(4)
                });
            }

            var domainState = Tenant?.DomainStatus() ?? DomainState.None;
            items.Add(new SetupChecklistItem
            {
                Title = "اتصال دامنه اختصاصی",
                Hint = domainState == DomainState.WaitingDns ? "دامنه ثبت شده؛ رکوردهای DNS را طبق راهنما تنظیم کنید."
                    : domainState == DomainState.WaitingSupport ? "DNS درست است؛ پشتیبانی نیکو در حال فعال‌سازی SSL است."
                    : "اختیاری؛ سایت همین حالا با آدرس رایگان در دسترس است.",
                Done = domainState == DomainState.Active,
                Optional = true,
                Url = Url.Action("Domain", new { company = CompanyCode })
            });
            return items;
        }

        private string SetupUrl(int step) => Url.Action("Setup", new { company = CompanyCode, step });

        // ---- Setup wizard

        [HttpGet]
        public ActionResult Setup(int step = 1)
        {
            step = Math.Max(1, Math.Min(5, step));
            ViewBag.Step = step;
            ViewBag.Categories = TenantStore.GetCategories(CompanyCode);
            ViewBag.SampleCount = Kind.IsContent ? TenantStore.CountPosts(CompanyCode, true)
                : Kind.IsCampus ? TenantStore.CountServices(CompanyCode, true) + TenantStore.CountStaff(CompanyCode, true) + TenantStore.CountClasses(CompanyCode, true) + TenantStore.CountFacilities(CompanyCode, true)
                : Kind.IsBooking ? TenantStore.CountServices(CompanyCode, true) + TenantStore.CountStaff(CompanyCode, true)
                : TenantStore.CountProducts(CompanyCode, true);
            ViewBag.RealCount = Kind.IsContent ? TenantStore.CountPosts(CompanyCode, false)
                : Kind.IsCampus ? TenantStore.CountServices(CompanyCode, false) + TenantStore.CountClasses(CompanyCode, false) + TenantStore.CountFacilities(CompanyCode, false)
                : Kind.IsBooking ? TenantStore.CountServices(CompanyCode, false)
                : TenantStore.CountProducts(CompanyCode, false);
            ViewBag.StoreUrl = TenantProvisioningService.DefaultStoreUrl(CompanyCode, Request);
            ViewBag.Welcome = TempData["Welcome"] != null;
            return View(CurrentSettings);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SetupInfo(string storeName, string tagline, string phone, string address, HttpPostedFileBase logoFile)
        {
            if (string.IsNullOrWhiteSpace(storeName))
                return SetupError(1, "نام سایت را وارد کنید.");

            var s = CurrentSettings;
            var imageError = SaveBrandImage(logoFile, BrandImageKind.Logo, url => s.LogoUrl = url);
            if (imageError != null) return SetupError(1, imageError);

            var oldName = s.StoreName;
            s.StoreName = storeName.Trim();
            if (!string.IsNullOrEmpty(oldName) && oldName != s.StoreName)
            {
                if (s.About != null) s.About = s.About.Replace(oldName, s.StoreName);
                if (s.FooterText != null) s.FooterText = s.FooterText.Replace(oldName, s.StoreName);
            }
            s.Tagline = (tagline ?? "").Trim();
            s.Phone = (phone ?? "").Trim();
            s.Address = (address ?? "").Trim();
            TenantStore.SaveSettings(s);

            if (Tenant != null && Tenant.Name != s.StoreName)
            {
                Tenant.Name = s.StoreName;
                TenantStore.UpdateTenant(Tenant);
            }
            return ToAction("Setup", new { step = 2 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SetupLook(string layoutStyle, string primaryColor, string secondaryColor, string heroTitle, string heroSubtitle, HttpPostedFileBase heroFile)
        {
            var s = CurrentSettings;
            var imageError = SaveBrandImage(heroFile, BrandImageKind.Hero, url => s.HeroImageUrl = url);
            if (imageError != null) return SetupError(2, imageError);

            s.LayoutStyle = StoreTemplates.NormalizeFor(layoutStyle, Kind.Id);
            if (!string.IsNullOrWhiteSpace(primaryColor)) s.PrimaryColor = primaryColor;
            if (!string.IsNullOrWhiteSpace(secondaryColor)) s.SecondaryColor = secondaryColor;
            if (!string.IsNullOrWhiteSpace(heroTitle)) s.HeroTitle = heroTitle.Trim();
            if (heroSubtitle != null) s.HeroSubtitle = heroSubtitle.Trim();
            TenantStore.SaveSettings(s);
            return ToAction("Setup", new { step = 3 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Shop, SiteKinds.Digital, SiteKinds.Menu)]
        public ActionResult SetupProduct(string title, long? price, int? categoryId, int? stock, string shortDescription, string author,
            HttpPostedFileBase imageFile, StoreProductType productType = StoreProductType.Physical, bool removeSamples = false)
        {
            if (removeSamples)
                TenantStore.DeleteSampleProducts(CompanyCode);

            if (!string.IsNullOrWhiteSpace(title))
            {
                if (!price.HasValue || price.Value < 0)
                    return SetupError(3, "قیمت را به تومان وارد کنید.");

                var product = new StoreProduct
                {
                    Title = title.Trim(),
                    ProductType = AllowedProductType(productType),
                    ShortDescription = (shortDescription ?? "").Trim(),
                    Description = (shortDescription ?? "").Trim(),
                    Author = string.IsNullOrWhiteSpace(author) ? null : author.Trim(),
                    Price = price.Value,
                    CategoryId = ExistingCategory(categoryId),
                    Stock = stock ?? 10,
                    IsActive = true,
                    IsFeatured = true
                };

                try
                {
                    AddImages(product, new[] { ImageService.SaveProductImage(CompanyCode, imageFile) });
                }
                catch (InvalidOperationException ex)
                {
                    return SetupError(3, ex.Message);
                }

                product = TenantStore.SaveProduct(CompanyCode, product);
                TorobWebhookService.NotifyProductChanged(CompanyCode, product);
                Ok("«" + product.Title + "» اضافه شد." + (product.IsDigital() ? " فایل‌ها و جلسه‌ها را از صفحه ویرایش آن بارگذاری کنید." : ""));
            }

            return ToAction("Setup", new { step = 4 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Content)]
        public ActionResult SetupPost(string title, string summary, int? categoryId, HttpPostedFileBase coverFile, bool removeSamples = false)
        {
            if (removeSamples)
                TenantStore.DeleteSamplePosts(CompanyCode);

            if (!string.IsNullOrWhiteSpace(title))
            {
                var post = new StorePost
                {
                    Title = title.Trim(),
                    Summary = (summary ?? "").Trim(),
                    BodyHtml = "<p>" + HttpUtility.HtmlEncode((summary ?? "").Trim()) + "</p>",
                    CategoryId = ExistingCategory(categoryId),
                    Author = CurrentSettings.StoreName,
                    IsFeatured = true,
                    PublishedAt = DateTime.Now
                };
                try
                {
                    post.CoverImageUrl = ImageService.SaveProductImage(CompanyCode, coverFile)?.LargeUrl;
                }
                catch (InvalidOperationException ex)
                {
                    return SetupError(3, ex.Message);
                }
                post = TenantStore.SavePost(CompanyCode, post);
                Ok("مطلب «" + post.Title + "» منتشر شد.");
            }
            return ToAction("Setup", new { step = 4 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Booking, SiteKinds.Campus)]
        public ActionResult SetupService(string title, int? durationMinutes, long? price, bool removeSamples = false)
        {
            if (!string.IsNullOrWhiteSpace(title))
            {
                if (!durationMinutes.HasValue || durationMinutes.Value < 5)
                    return SetupError(3, "مدت خدمت را به دقیقه وارد کنید.");
                var service = TenantStore.SaveService(CompanyCode, new StoreService
                {
                    Title = Clip(title, 150),
                    DurationMinutes = Math.Min(480, durationMinutes.Value),
                    Price = Math.Max(0, price ?? 0),
                    IsActive = true,
                    SortOrder = 0
                });
                Ok("خدمت «" + service.Title + "» اضافه شد؛ همه متخصصان آن را ارائه می‌دهند و از صفحه خدمات می‌توانید تغییرش دهید.");
            }
            if (removeSamples)
            {
                if (TenantStore.CountServices(CompanyCode, false) == 0)
                    return SetupError(3, "پیش از حذف خدمات نمونه دست‌کم یک خدمت واقعی تعریف کنید؛ وگرنه نوبت‌دهی متوقف می‌شود.");
                foreach (var sample in TenantStore.GetServices(CompanyCode).Where(x => x.IsSample))
                    TenantStore.DeleteService(CompanyCode, sample.Id);
                if (TenantStore.CountStaff(CompanyCode, false) > 0)
                {
                    foreach (var sample in TenantStore.GetStaff(CompanyCode).Where(x => x.IsSample))
                        TenantStore.DeleteStaff(CompanyCode, sample.Id);
                }
                else
                {
                    Fail("خدمات نمونه حذف شد. متخصصان نمونه ماندند تا نوبت‌دهی قطع نشود؛ از صفحه «متخصصان و ساعت کاری» آن‌ها را با افراد واقعی جایگزین کنید.");
                }
                if (Kind.IsCampus)
                {
                    foreach (var sample in TenantStore.GetClasses(CompanyCode).Where(x => x.IsSample))
                        TenantStore.DeleteClass(CompanyCode, sample.Id);
                    foreach (var sample in TenantStore.GetFacilities(CompanyCode).Where(x => x.IsSample))
                        TenantStore.DeleteFacility(CompanyCode, sample.Id);
                }
            }
            return ToAction("Setup", new { step = 4 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Shop, SiteKinds.Digital, SiteKinds.Booking, SiteKinds.Campus)]
        public ActionResult SetupPayment(string merchantId, bool enablePayment = false, int? depositPercent = null)
        {
            var s = CurrentSettings;
            merchantId = (merchantId ?? "").Trim();

            if (merchantId.Length > 0 && !Guid.TryParse(merchantId, out _))
                return SetupError(4, "مرچنت کد زرین‌پال ۳۶ کاراکتر است؛ آن را دقیقاً از پنل زرین‌پال کپی کنید.");
            if (enablePayment && merchantId.Length == 0)
                return SetupError(4, "برای فعال‌سازی پرداخت آنلاین، مرچنت کد را وارد کنید.");

            s.ZarinPalMerchantId = merchantId;
            s.ZarinPalSandbox = false;
            s.EnablePayment = enablePayment && merchantId.Length > 0;
            if (Kind.Schedules && depositPercent.HasValue) s.BookingDepositPercent = Math.Max(0, Math.Min(100, depositPercent.Value));
            TenantStore.SaveSettings(s);
            TenantStore.SyncGatewayBank(CompanyCode, s.ZarinPalMerchantId);
            return ToAction("Setup", new { step = 5 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Content)]
        public ActionResult SetupEngagement(string email, bool moderateComments = false)
        {
            var s = CurrentSettings;
            s.ModerateComments = moderateComments;
            if (!string.IsNullOrWhiteSpace(email)) s.Email = email.Trim();
            TenantStore.SaveSettings(s);
            return ToAction("Setup", new { step = 5 });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public ActionResult SetupDomain(string customDomain)
        {
            var error = SaveCustomDomain(customDomain);
            if (error != null) return SetupError(5, error);

            var s = CurrentSettings;
            s.OnboardingCompleted = true;
            TenantStore.SaveSettings(s);
            return Ok("تبریک! سایت شما آماده است.", "Index");
        }

        private ActionResult SetupError(int step, string message)
        {
            return Fail(message, "Setup", new { step });
        }

        /// <summary>The category when it belongs to the store, else the store's first category (0 when there is none).</summary>
        private int ExistingCategory(int? categoryId)
        {
            var categories = TenantStore.GetCategories(CompanyCode);
            return categoryId.HasValue && categories.Any(c => c.Id == categoryId.Value)
                ? categoryId.Value
                : categories.Select(c => c.Id).FirstOrDefault();
        }

        /// <summary>Physical shops sell physical goods only; digital stores sell books, courses and files.</summary>
        private StoreProductType AllowedProductType(StoreProductType requested)
        {
            if (!Kind.IsDigital) return StoreProductType.Physical;
            return requested == StoreProductType.Physical ? StoreProductType.Ebook : requested;
        }

        /// <summary>ذخیره دامنه اختصاصی در رجیستری؛ پیام خطا یا null</summary>
        private string SaveCustomDomain(string input)
        {
            if (Tenant == null) return null;
            if (TenantStore.IsDemo(CompanyCode) && !string.IsNullOrWhiteSpace(input))
                return "به سایت‌های نمایشی دامنه وصل نمی‌شود؛ این کار را در سایت خودتان انجام دهید.";
            return CustomDomains.Change(Tenant, input);
        }

        /// <summary>Saves an uploaded store image and hands its URL to <paramref name="apply"/>; returns the error message, or null.</summary>
        private string SaveBrandImage(HttpPostedFileBase file, BrandImageKind kind, Action<string> apply)
        {
            try
            {
                var url = ImageService.SaveBrandImage(CompanyCode, file, kind);
                if (url != null) apply(url);
                return null;
            }
            catch (InvalidOperationException ex)
            {
                return ex.Message;
            }
        }

        private static string ImageErrors(IEnumerable<string> errors) => "این تصاویر ذخیره نشدند — " + string.Join(" | ", errors);

        // ---- Settings. Each menu opens one section and saves only that section, so the others stay as stored.

        [HttpGet]
        public ActionResult Settings() => SettingsPage("identity");

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public ActionResult Settings(StoreSettings model, HttpPostedFileBase logoFile, HttpPostedFileBase heroFile, bool removeLogo = false)
        {
            var existing = EditableSettings();
            existing.StoreName = model.StoreName;
            existing.Tagline = model.Tagline;
            existing.About = model.About;
            existing.Phone = model.Phone;
            existing.Email = model.Email;
            existing.Address = model.Address;
            existing.HeroTitle = model.HeroTitle;
            existing.HeroSubtitle = model.HeroSubtitle;
            existing.InstagramUrl = model.InstagramUrl;
            existing.TelegramUrl = model.TelegramUrl;
            existing.WhatsAppUrl = model.WhatsAppUrl;
            existing.LinkedInUrl = model.LinkedInUrl;
            existing.TwitterUrl = model.TwitterUrl;
            existing.FacebookUrl = model.FacebookUrl;
            existing.AparatUrl = model.AparatUrl;
            existing.YouTubeUrl = model.YouTubeUrl;
            if (Kind.IsMenu)
            {
                existing.OpeningHours = Clip(model.OpeningHours, 120);
                existing.DailyNote = Clip(model.DailyNote, 300);
                existing.WifiName = Clip(model.WifiName, 80);
                existing.WifiPassword = Clip(model.WifiPassword, 80);
            }
            existing.LogoUrl = removeLogo ? null : existing.LogoUrl;
            if (!string.IsNullOrWhiteSpace(model.HeroImageUrl))
                existing.HeroImageUrl = model.HeroImageUrl;

            var imageError = SaveBrandImage(logoFile, BrandImageKind.Logo, url => existing.LogoUrl = url)
                ?? SaveBrandImage(heroFile, BrandImageKind.Hero, url => existing.HeroImageUrl = url);
            if (imageError != null) return Fail(imageError, "Settings");
            return SaveSettings(existing, "اطلاعات ذخیره شد.", "Settings");
        }

        [HttpGet]
        public ActionResult StoreLook() => SettingsPage("look");

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public ActionResult StoreLook(StoreSettings model)
        {
            var existing = EditableSettings();
            if (!string.IsNullOrWhiteSpace(model.PrimaryColor)) existing.PrimaryColor = model.PrimaryColor;
            if (!string.IsNullOrWhiteSpace(model.SecondaryColor)) existing.SecondaryColor = model.SecondaryColor;
            existing.FooterText = model.FooterText;
            existing.HidePoweredBy = model.HidePoweredBy;
            existing.LayoutStyle = StoreTemplates.NormalizeFor(model.LayoutStyle, Kind.Id);
            existing.ImageFit = StoreImageFit.Normalize(model.ImageFit);
            return SaveSettings(existing, "قالب و رنگ ذخیره شد.", "StoreLook");
        }

        [HttpGet]
        public ActionResult StoreSeo() => SettingsPage("seo");

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public ActionResult StoreSeo(StoreSettings model)
        {
            var existing = EditableSettings();
            existing.SeoTitle = model.SeoTitle;
            existing.SeoDescription = model.SeoDescription;
            CleanSeo(existing);
            var verification = Seo.VerificationCode(model.GoogleVerification);
            var rejected = !string.IsNullOrWhiteSpace(model.GoogleVerification) && verification == null;
            if (!rejected) existing.GoogleVerification = verification;
            TenantStore.SaveSettings(existing);
            return rejected
                ? Fail("بقیه ذخیره شد، اما کد تأیید گوگل شناخته نشد؛ تگ meta یا مقدار content آن را از سرچ کنسول کپی کنید.", "StoreSeo")
                : Ok("سئو صفحه اول ذخیره شد.", "StoreSeo");
        }

        [HttpGet]
        public ActionResult StoreShipping()
        {
            if (!Kind.IsShop) return ToAction("Settings");
            return SettingsPage("shipping");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public ActionResult StoreShipping(StoreSettings model)
        {
            if (!Kind.IsShop) return ToAction("Settings");
            var existing = EditableSettings();
            existing.ShippingCost = Math.Max(0, model.ShippingCost);
            existing.FreeShippingThreshold = Math.Max(0, model.FreeShippingThreshold);
            existing.ShippingMethod = Clip(model.ShippingMethod, 80);
            if (string.IsNullOrWhiteSpace(existing.ShippingMethod)) existing.ShippingMethod = "پست پیشتاز";
            existing.ShippingNote = Clip(model.ShippingNote, 500);
            existing.EnableReturns = model.EnableReturns;
            existing.ReturnDays = Math.Max(0, Math.Min(90, model.ReturnDays));
            existing.ReturnPolicy = Clip(model.ReturnPolicy, 1000);
            existing.LowStockThreshold = Math.Max(0, model.LowStockThreshold);
            return SaveSettings(existing, "ارسال و مرجوعی ذخیره شد.", "StoreShipping");
        }

        [HttpGet]
        public ActionResult StoreComments()
        {
            if (!Kind.IsContent) return ToAction("Settings");
            return SettingsPage("comments");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public ActionResult StoreComments(StoreSettings model)
        {
            if (!Kind.IsContent) return ToAction("Settings");
            var existing = EditableSettings();
            existing.ModerateComments = model.ModerateComments;
            return SaveSettings(existing, "تنظیم نظرات ذخیره شد.", "StoreComments");
        }

        [HttpGet]
        public ActionResult StoreBooking()
        {
            if (!Kind.Schedules) return ToAction("Settings");
            return SettingsPage("booking");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public ActionResult StoreBooking(StoreSettings model)
        {
            if (!Kind.Schedules) return ToAction("Settings");
            var existing = EditableSettings();
            existing.BookingSlotMinutes = Math.Max(5, Math.Min(120, model.BookingSlotMinutes));
            existing.BookingDaysAhead = Math.Max(1, Math.Min(90, model.BookingDaysAhead));
            existing.BookingMinNoticeMinutes = Math.Max(0, Math.Min(7 * 24 * 60, model.BookingMinNoticeMinutes));
            existing.BookingDepositPercent = Math.Max(0, Math.Min(100, model.BookingDepositPercent));
            existing.BookingCancelHours = Math.Max(0, Math.Min(14 * 24, model.BookingCancelHours));
            existing.SmsBookingConfirm = model.SmsBookingConfirm;
            existing.SmsBookingReminderHours = Math.Max(0, Math.Min(7 * 24, model.SmsBookingReminderHours));
            existing.BookingNotice = model.BookingNotice?.Trim();
            if (existing.BookingNotice?.Length > 1000) existing.BookingNotice = existing.BookingNotice.Substring(0, 1000);
            return SaveSettings(existing, "تنظیم نوبت ذخیره شد.", "StoreBooking");
        }

        [HttpGet]
        public ActionResult StorePay()
        {
            if (!Kind.TakesPayments) return ToAction("Settings");
            return SettingsPage("pay");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public ActionResult StorePay(StoreSettings model)
        {
            if (!Kind.TakesPayments) return ToAction("Settings");
            var existing = EditableSettings();
            var previousMerchant = existing.ZarinPalMerchantId;
            existing.ZarinPalMerchantId = model.ZarinPalMerchantId;
            existing.ZarinPalSandbox = model.ZarinPalSandbox;
            existing.EnablePayment = model.EnablePayment;
            TenantStore.SaveSettings(existing);
            if (previousMerchant != existing.ZarinPalMerchantId) TenantStore.SyncGatewayBank(CompanyCode, existing.ZarinPalMerchantId);
            return Ok("پرداخت ذخیره شد.", "StorePay");
        }

        [HttpGet]
        public ActionResult StoreAccount()
        {
            if (!PanelAccess.IsOwner(CurrentPanelRole)) return ToAction("Settings");
            return SettingsPage("account");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ValidateInput(false)]
        public ActionResult StoreAccount(StoreSettings model, string newPassword)
        {
            if (!PanelAccess.IsOwner(CurrentPanelRole))
                return Fail("فقط مالک می‌تواند رمز پنل را عوض کند.", "Settings");
            var existing = EditableSettings();
            existing.AdminUsername = string.IsNullOrWhiteSpace(model.AdminUsername)
                ? (existing.AdminUsername ?? "admin")
                : model.AdminUsername.Trim();
            var changedPassword = !string.IsNullOrWhiteSpace(newPassword);
            if (changedPassword) existing.AdminPasswordHash = PasswordHelper.Hash(newPassword);
            return SaveSettings(existing, changedPassword ? "رمز عبور ذخیره شد." : "نام کاربری ذخیره شد.", "StoreAccount");
        }

        private ActionResult SettingsPage(string section)
        {
            ViewBag.Section = section;
            ViewBag.StoreUrl = TenantProvisioningService.DefaultStoreUrl(CompanyCode, Request);
            return View("Settings", CurrentSettings);
        }

        private StoreSettings EditableSettings()
        {
            var existing = CurrentSettings ?? TenantStore.GetSettings(CompanyCode);
            var copy = existing != null ? existing.Clone() : new StoreSettings();
            copy.CompanyCode = CompanyCode;
            return copy;
        }

        private ActionResult SaveSettings(StoreSettings settings, string message, string action)
        {
            TenantStore.SaveSettings(settings);
            return Ok(message, action);
        }
    }
}
