using System.Linq;
using System.Web.Mvc;
using NikooSystem.Helpers;
using NikooSystem.Models.Store;
using NikooSystem.Services;

namespace NikooSystem.Controllers
{
    public partial class ShopAdminController
    {
        [HttpGet]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachProgram()
        {
            ViewBag.Price = CoachStore.Price(CompanyCode);
            ViewBag.Weeks = NikooSystem.Helpers.CoachProgram.Weeks;
            return View(CoachStore.Exercises(CompanyCode));
        }

        [HttpGet]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachExercise(int id)
        {
            var exercise = CoachStore.Exercise(CompanyCode, id);
            if (exercise == null) return ToAction("CoachProgram");
            ViewBag.Week = NikooSystem.Helpers.CoachProgram.Week(exercise.Week);
            return View(exercise);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachExercise(CoachExercise model)
        {
            var exercise = model == null ? null : CoachStore.Exercise(CompanyCode, model.Id);
            if (exercise == null) return ToAction("CoachProgram");
            if (string.IsNullOrWhiteSpace(model.Title) || string.IsNullOrWhiteSpace(model.Instruction))
                return Fail("عنوان و دستور تمرین لازم است.", "CoachExercise", new { id = model.Id });
            CoachStore.SaveExercise(CompanyCode, model);
            return Ok("متن تمرین ذخیره شد. محور امتیاز و جای روز عوض نمی‌شود.", "CoachProgram");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachPrice(long price)
        {
            if (price < 0) return Fail("قیمت نمی‌تواند منفی باشد.", "CoachProgram");
            CoachStore.SavePrice(CompanyCode, price);
            return Ok(price == 0 ? "فروش آنلاین دوره بسته شد." : "قیمت دوره ۸ هفته ذخیره شد.", "CoachProgram");
        }

        [HttpGet]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult CoachMembers()
        {
            var rows = CoachStore.Members(CompanyCode).Select(m =>
            {
                var customer = TenantStore.GetCustomer(CompanyCode, m.CustomerId);
                var count = CoachStore.CheckIns(CompanyCode, m.CustomerId).Count;
                return new CoachMemberRow
                {
                    CustomerId = m.CustomerId,
                    Name = customer == null ? "عضو" : customer.FullName,
                    Mobile = customer == null ? "" : customer.Mobile,
                    Safety = m.Safety,
                    Done = count,
                    Package = NikooSystem.Helpers.CoachProgram.PackageOpen(m),
                    Until = m.PackageUntil
                };
            }).ToList();
            return View(rows);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult GrantCoach(int customerId)
        {
            var member = CoachStore.Member(CompanyCode, customerId);
            if (member == null) return ToAction("CoachMembers");
            if (member.Safety == "stopped")
                return Fail("مسیر این عضو به‌خاطر ایمنی متوقف است. یادداشت خصوصی‌اش اینجا نیست.", "CoachMembers");
            member.PackageUntil = NikooSystem.Helpers.CoachProgram.ExtendDate(member);
            CoachStore.SaveMember(CompanyCode, member);
            return Ok("دوره ۸ هفته برای این عضو باز شد. این کار گزارش رفتار همسر نیست.", "CoachMembers");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ForKinds(SiteKinds.Coach)]
        public ActionResult ResumeCoach(int customerId)
        {
            var member = CoachStore.Member(CompanyCode, customerId);
            if (member == null || member.Safety != "stopped") return ToAction("CoachMembers");
            member.Safety = "clear";
            CoachStore.SaveMember(CompanyCode, member);
            return Ok("مسیر عادی دوباره باز شد. این دکمه متن خصوصی را نشان نمی‌دهد؛ فقط اگر توقف اشتباه بوده استفاده شود.", "CoachMembers");
        }
    }
}
