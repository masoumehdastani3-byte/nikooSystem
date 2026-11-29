using System;
using System.Linq;
using System.Threading.Tasks;
using System.Web.Mvc;
using NikooSystem.Helpers;
using NikooSystem.Models.Store;
using NikooSystem.Services;

namespace NikooSystem.Controllers
{
    /// <summary>The member-facing relationship coach. The panel stays in ShopAdmin; this surface does not look like a shop.</summary>
    public partial class ShopController
    {
        private static bool CoachOpen(string action)
        {
            switch ((action ?? "").ToLowerInvariant())
            {
                case "index":
                case "coachstart":
                case "coachenter":
                case "coachleave":
                case "coachsafety":
                case "coachintake":
                case "coachtoday":
                case "coachcheck":
                case "coachprogress":
                case "coachbuy":
                case "coachpaycallback":
                case "coachbale":
                case "coachbalelink":
                case "coachbaletry":
                    return true;
                default:
                    return false;
            }
        }

        private ActionResult CoachHome()
        {
            CoachStore.Ensure(CompanyCode);
            ViewBag.Title = CoachProgram.Brand;
            ViewBag.MetaDescription = "برنامه روزانه ۳ تا ۵ دقیقه‌ای برای بهتر شدن گفتگو و تفاهم. درمان یا مشاوره بالینی نیست.";
            ViewBag.SignedIn = CurrentCustomer != null;
            return View("CoachHome");
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachStart()
        {
            if (CurrentCustomer != null) return NextCoachStep();
            return View("CoachStart");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachStart(string fullName, string mobile, string password)
        {
            var phone = BookingTime.NormalizeMobile(mobile);
            if (string.IsNullOrWhiteSpace(fullName)) return Fail("نام را بنویسید.", "CoachStart");
            if (phone == null) return Fail("شماره موبایل معتبر نیست.", "CoachStart");
            if (string.IsNullOrWhiteSpace(password) || password.Length < 6)
                return Fail("رمز حداقل شش حرف باشد.", "CoachStart");
            if (TenantStore.GetCustomerByMobile(CompanyCode, phone) != null)
                return Fail("این موبایل قبلاً ثبت شده. از ورود استفاده کنید.", "CoachStart");

            var customer = TenantStore.SaveCustomer(CompanyCode, new StoreCustomer
            {
                FullName = CoachStore.Clip(fullName, 80),
                Mobile = phone,
                PasswordHash = PasswordHelper.Hash(password)
            });
            CurrentCustomerId = customer.Id;
            CoachStore.SaveMember(CompanyCode, new CoachMember { CustomerId = customer.Id, Safety = "pending" });
            return ToAction("CoachSafety");
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachEnter()
        {
            if (CurrentCustomer != null) return NextCoachStep();
            return View("CoachEnter");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachEnter(string mobile, string password)
        {
            var phone = BookingTime.NormalizeMobile(mobile);
            var customer = phone == null ? null : TenantStore.GetCustomerByMobile(CompanyCode, phone);
            if (customer == null || string.IsNullOrEmpty(customer.PasswordHash) || !PasswordHelper.Verify(password, customer.PasswordHash))
                return Fail("موبایل یا رمز درست نیست.", "CoachEnter");
            CurrentCustomerId = customer.Id;
            if (CoachStore.Member(CompanyCode, customer.Id) == null)
                CoachStore.SaveMember(CompanyCode, new CoachMember { CustomerId = customer.Id, Safety = "pending" });
            return NextCoachStep();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachLeave()
        {
            CurrentCustomerId = null;
            return ToAction("Index");
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachSafety()
        {
            var member = NeedMember();
            if (member == null) return ToAction("CoachStart");
            if (member.Safety == "stopped") return ToAction("CoachToday");
            if (member.Safety == "clear") return ToAction(string.IsNullOrEmpty(member.Goal) ? "CoachIntake" : "CoachToday");
            return View("CoachSafety");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachSafety(string fear, string threat, string selfHarm, string substances, string stop)
        {
            var member = NeedMember();
            if (member == null) return ToAction("CoachStart");
            var answers = new[] { fear, threat, selfHarm, substances };
            if (answers.Any(a => a != "yes" && a != "no"))
                return Fail("هر چهار سؤال را جواب دهید. اگر مطمئن نیستید و احساس خطر می‌کنید، بله را انتخاب کنید.", "CoachSafety");
            if (stop == "yes" || answers.Any(a => a == "yes"))
            {
                member.Safety = "stopped";
                CoachStore.SaveMember(CompanyCode, member);
                return ToAction("CoachToday");
            }
            member.Safety = "clear";
            CoachStore.SaveMember(CompanyCode, member);
            return ToAction("CoachIntake");
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachIntake()
        {
            var gate = GateMember(false);
            if (gate != null) return gate;
            return View("CoachIntake", NeedMember());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachIntake(string stage, string timing, string pattern, string history, string lens, string control, string load, string tension, string comfort, string practice)
        {
            var gate = GateMember(false);
            if (gate != null) return gate;
            if (stage != "fresh" && stage != "apart" && stage != "home" && stage != "return")
                return Fail("بگویید رابطه‌تان الان چه شکلی است.", "CoachIntake");
            if (timing != "sudden" && timing != "tired" && timing != "message" && timing != "matter" && timing != "varies")
                return Fail("بگویید دعوا یا ناراحتی بیشتر کی پیش می‌آید.", "CoachIntake");
            if (pattern != "tone" && pattern != "loop" && pattern != "cutoff" && pattern != "blow")
                return Fail("بگویید معمولاً کار به کجا می‌کشد.", "CoachIntake");
            if (load != "sometimes" && load != "often" && load != "stuck")
                return Fail("بگویید این اتفاق چقدر تکرار شده.", "CoachIntake");
            if (history != "both" && history != "split" && history != "harshoff" && history != "quiet")
                return Fail("بگویید تا حالا موقع ناراحتی چه کار می‌کنید.", "CoachIntake");
            if (lens != "unclear" && lens != "pressure" && lens != "cold" && lens != "defend")
                return Fail("بگویید واکنش طرف مقابل را چطور می‌بینید.", "CoachIntake");
            if (control != "pause" && control != "return" && control != "owns" && control != "ask")
                return Fail("بگویید دفعه بعد خودتان چه کار متفاوتی می‌خواهید بکنید.", "CoachIntake");
            if (tension != "talk" && tension != "space" && tension != "depends" && tension != "harsh" && tension != "harshoff")
                return Fail("بگویید وقتی بحث بالا می‌گیرد معمولاً چه می‌شود.", "CoachIntake");
            if (comfort != "low" && comfort != "mid" && comfort != "high") return Fail("بگویید گفتن احساس برایتان سخت است یا راحت.", "CoachIntake");
            if (practice != "solo" && practice != "pair") return Fail("بگویید تمرین را تنهایی انجام می‌دهید یا با هم.", "CoachIntake");

            var member = NeedMember();
            member.Stage = stage;
            member.Timing = timing;
            member.Pattern = pattern;
            member.History = history;
            member.Lens = lens;
            member.Control = control;
            member.Load = load;
            member.Tension = tension;
            member.Comfort = comfort;
            member.Practice = practice;
            member.Goal = CoachProgram.ChooseGoal(stage, pattern, history, control);
            CoachStore.SaveMember(CompanyCode, member);
            return View("CoachMirror", member);
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachToday()
        {
            var member = NeedMember();
            if (member == null) return ToAction("CoachStart");
            if (member.Safety == "stopped") return View("CoachHold");
            if (member.Safety != "clear") return ToAction("CoachSafety");
            if (string.IsNullOrEmpty(member.Goal)) return ToAction("CoachIntake");

            var done = CoachStore.CheckIns(CompanyCode, member.CustomerId);
            if (done.Count == 0 && string.IsNullOrEmpty(member.Stage)) return ToAction("CoachIntake");
            var plan = CoachProgram.Plan(member, CoachStore.Exercises(CompanyCode), done);
            var picture = done.Count == 0 ? CoachProgram.Picture(member) : null;
            ViewBag.Start = picture == null ? null : picture.Start;
            ViewBag.Score = CoachProgram.Score(done);
            ViewBag.Package = CoachProgram.PackageOpen(member);
            ViewBag.Price = CoachStore.Price(CompanyCode);
            return View("CoachToday", plan);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public async Task<ActionResult> CoachCheck(string done, string moment, int hard, int close, string note)
        {
            var gate = GateMember(true);
            if (gate != null) return gate;
            if (done != "yes" && done != "part" && done != "no")
                return Fail("بگویید تمرین را انجام دادید، نصفش را انجام دادید، یا نه.", "CoachToday");
            if (moment != "none" && moment != "used" && moment != "missed")
                return Fail("بگویید آن اتفاق امروز افتاد یا نه.", "CoachToday");
            if (hard < 1 || hard > 5 || close < 1 || close > 5)
                return Fail("سختی تمرین و حالتان را از ۱ تا ۵ انتخاب کنید.", "CoachToday");

            var member = NeedMember();
            if (CoachProgram.Crisis(note))
            {
                member.Safety = "stopped";
                CoachStore.SaveMember(CompanyCode, member);
                return ToAction("CoachToday");
            }

            var rows = CoachStore.CheckIns(CompanyCode, member.CustomerId);
            var plan = CoachProgram.Plan(member, CoachStore.Exercises(CompanyCode), rows);
            if (plan.Finished) return Fail("دوره ۸ هفته را تمام کرده‌اید. عادت‌ها را کوچک نگه دارید.", "CoachProgress");
            if (plan.Locked) return Fail("ادامه مسیر با دوره ۸ هفته باز می‌شود. هفته اول همچنان برای شما مانده بود.", "CoachBuy");
            if (plan.Exercise == null) return Fail("تمرین امروز پیدا نشد.", "CoachToday");
            if (rows.Any(r => r.Week == plan.Exercise.Week && r.Day == plan.Exercise.Day))
                return Fail("این تمرین قبلاً ثبت شده است.", "CoachToday");

            var reply = await CoachAi.ReplyAsync(plan.Exercise, done, moment, hard, close, note);
            CoachStore.AddCheckIn(CompanyCode, new CoachCheckIn
            {
                CustomerId = member.CustomerId,
                Week = plan.Exercise.Week,
                Day = plan.Exercise.Day,
                Axis = plan.Exercise.Axis,
                Done = done,
                Moment = moment,
                Hard = hard,
                Close = close,
                Note = note,
                Reply = reply.Text,
                FromAi = reply.FromModel
            });
            Ok(reply.Text + (reply.FromModel
                ? " این نکته را هوش مصنوعی نوشته و جای مشاوره تخصصی نیست."
                : " این نکته از بانک تمرین تأییدشده است."));
            return ToAction("CoachToday");
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachProgress()
        {
            var gate = GateMember(true);
            if (gate != null) return gate;
            var member = NeedMember();
            var rows = CoachStore.CheckIns(CompanyCode, member.CustomerId);
            ViewBag.Score = CoachProgram.Score(rows);
            ViewBag.Recent = rows.OrderByDescending(r => r.At).Take(7).ToList();
            ViewBag.Plan = CoachProgram.Plan(member, CoachStore.Exercises(CompanyCode), rows);
            return View("CoachProgress", member);
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachBale()
        {
            var gate = GateMember(true);
            if (gate != null) return gate;
            var member = NeedMember();
            ViewBag.Linked = member.BaleChatId > 0;
            ViewBag.Morning = NikooSystem.Services.CoachBale.Morning(member);
            ViewBag.Evening = NikooSystem.Services.CoachBale.Evening(member);
            ViewBag.Link = member.BaleCodeUntil.HasValue && member.BaleCodeUntil.Value >= DateTime.Now
                ? NikooSystem.Services.CoachBale.LinkUrl(member.BaleLinkCode)
                : null;
            ViewBag.BotReady = BaleNotifier.BotToken != null && !string.IsNullOrEmpty(BaleNotifier.Settings(BaleNotifier.SiteScope).BotUsername);
            return View("CoachBale", member);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachBale(int morningHour, int eveningHour)
        {
            var gate = GateMember(true);
            if (gate != null) return gate;
            if (morningHour < 0 || morningHour > 23 || eveningHour < 0 || eveningHour > 23)
                return Fail("ساعت را از ۰ تا ۲۳ انتخاب کنید.", "CoachBale");
            if (morningHour == eveningHour)
                return Fail("ساعت صبح و شب باید فرق داشته باشد.", "CoachBale");
            var member = NeedMember();
            member.MorningHour = morningHour;
            member.EveningHour = eveningHour;
            CoachStore.SaveMember(CompanyCode, member);
            return Ok("ساعت‌ها ذخیره شد. صبح ساعت " + morningHour.ToFa() + " تمرین می‌آید و شب ساعت " + eveningHour.ToFa() + " نتیجه را می‌پرسم.", "CoachBale");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachBaleLink()
        {
            var gate = GateMember(true);
            if (gate != null) return gate;
            if (BaleNotifier.BotToken == null || string.IsNullOrEmpty(BaleNotifier.Settings(BaleNotifier.SiteScope).BotUsername))
                return Fail("بازوی بله هنوز وصل نشده. میزبان برنامه باید توکن را در اطلاع‌رسانی بله بگذارد.", "CoachBale");
            var member = NeedMember();
            member.BaleLinkCode = NikooSystem.Services.CoachBale.NewCode();
            member.BaleCodeUntil = DateTime.Now.AddMinutes(NikooSystem.Services.CoachBale.CodeMinutes);
            CoachStore.SaveMember(CompanyCode, member);
            return Ok("کد وصل شدن آماده است. تا ۱۵ دقیقه از بله بازش کنید.", "CoachBale");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public async Task<ActionResult> CoachBaleTry()
        {
            var gate = GateMember(true);
            if (gate != null) return gate;
            var error = await NikooSystem.Services.CoachBale.SendTestAsync(CompanyCode, NeedMember());
            if (error != null) return Fail(error, "CoachBale");
            return Ok("پیام آزمایشی به بله رفت. در گفتگو روز را بزنید، بعد بله یا بخشی یا نه، بعد حال همان روز.", "CoachBale");
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachBuy()
        {
            var gate = GateMember(true);
            if (gate != null) return gate;
            ViewBag.Price = CoachStore.Price(CompanyCode);
            ViewBag.Open = CoachProgram.PackageOpen(NeedMember());
            ViewBag.CanPay = CurrentSettings.EnablePayment && TenantProvisioningService.HasValidMerchant(CurrentSettings);
            return View("CoachBuy", NeedMember());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public async Task<ActionResult> CoachBuyNow()
        {
            var gate = GateMember(true);
            if (gate != null) return gate;
            var price = CoachStore.Price(CompanyCode);
            if (price <= 0) return Fail("فروش دوره هنوز باز نشده. میزبان برنامه قیمت را در پنل می‌گذارد.", "CoachBuy");
            if (!CurrentSettings.EnablePayment || !TenantProvisioningService.HasValidMerchant(CurrentSettings))
                return Fail("درگاه پرداخت این برنامه هنوز وصل نیست.", "CoachBuy");

            var member = NeedMember();
            var callback = Request.Url.GetLeftPart(UriPartial.Authority) + "/Shop/" + CompanyCode + "/CoachPayCallback";
            var pay = await Gateway().RequestPaymentAsync(price, "دوره ۸ هفته " + CoachProgram.Brand, null, CurrentCustomer.Mobile, member.Id.ToString(), callback);
            if (!pay.Success) return Fail("اتصال به درگاه انجام نشد.", "CoachBuy");
            member.PayAuthority = pay.Authority;
            member.PayAmount = price;
            CoachStore.SaveMember(CompanyCode, member);
            return Redirect(pay.PaymentUrl);
        }

        [HttpGet]
        [NoIndex]
        [ForKinds(SiteKinds.Coach)]
        public async Task<ActionResult> CoachPayCallback(string Authority, string Status)
        {
            var member = CoachStore.MemberByAuthority(CompanyCode, Authority);
            if (member == null) return Fail("خرید پیدا نشد.", "Index");
            if (!string.IsNullOrEmpty(member.PayRef)) return Ok("دوره قبلاً ثبت شده.", "CoachToday");
            if (member.PayAmount <= 0) return Fail("مبلغ این خرید معتبر نیست.", "CoachBuy");
            var verify = await Gateway().VerifyCallbackAsync(member.PayAuthority, Authority, Status, member.PayAmount);
            if (verify.Forged) return Fail("اطلاعات بازگشت از درگاه معتبر نبود.", "CoachBuy");
            if (!verify.Success) return Fail("پرداخت انجام نشد. مسیر هفته اول همچنان باز است.", "CoachBuy");
            member.PackageUntil = CoachProgram.ExtendDate(member);
            member.PayRef = verify.RefId.ToString();
            CoachStore.SaveMember(CompanyCode, member);
            return Ok("دوره ۸ هفته برای شما باز شد.", "CoachToday");
        }

        private CoachMember NeedMember()
        {
            if (CurrentCustomer == null) return null;
            CoachStore.Ensure(CompanyCode);
            return CoachStore.Member(CompanyCode, CurrentCustomer.Id);
        }

        private ActionResult GateMember(bool needGoal)
        {
            var member = NeedMember();
            if (member == null) return ToAction("CoachStart");
            if (member.Safety == "stopped") return ToAction("CoachToday");
            if (member.Safety != "clear") return ToAction("CoachSafety");
            if (needGoal && string.IsNullOrEmpty(member.Goal)) return ToAction("CoachIntake");
            return null;
        }

        private ActionResult NextCoachStep()
        {
            var member = NeedMember();
            if (member == null || member.Safety == "pending") return ToAction("CoachSafety");
            if (member.Safety == "stopped") return ToAction("CoachToday");
            if (string.IsNullOrEmpty(member.Goal)) return ToAction("CoachIntake");
            return ToAction("CoachToday");
        }
    }
}
