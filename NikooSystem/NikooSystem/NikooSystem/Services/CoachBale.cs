using System;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NikooSystem.Helpers;
using NikooSystem.Models.Store;
using NikooSystem.Services.Data;

namespace NikooSystem.Services
{
    /// <summary>
    /// Sends the member's own exercise in Bale: the day's practice in the morning, a result question at night,
    /// and a report after each finished program week. The member chooses both hours.
    /// </summary>
    public static class CoachBale
    {
        public const int CodeMinutes = 15;
        private static readonly SemaphoreSlim Gate = new SemaphoreSlim(1, 1);
        private static readonly Regex LinkCode = new Regex(@"^(?:/start(?:@\w+)?\s+)?[hH](\d{8})$");

        public static void RunInBackground()
        {
            try
            {
                if (BaleNotifier.BotToken == null) return;
                if (!Gate.Wait(0)) return;
                try { RunAsync().Wait(); }
                finally { Gate.Release(); }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.TraceError("Coach Bale: " + ex);
            }
        }

        public static string NewCode()
        {
            var bytes = new byte[4];
            string code;
            do
            {
                using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
                code = "h" + (10000000 + BitConverter.ToUInt32(bytes, 0) % 90000000).ToString(CultureInfo.InvariantCulture);
            }
            while (Companies(code).Count > 0);
            return code;
        }

        public static string LinkUrl(string code)
        {
            var bot = BaleNotifier.Settings(BaleNotifier.SiteScope).BotUsername;
            return string.IsNullOrEmpty(bot) || string.IsNullOrEmpty(code) ? null : "https://ble.ir/" + bot + "?start=" + code;
        }

        public static int Morning(CoachMember member) =>
            member != null && (member.MorningHour != 0 || member.EveningHour != 0) ? Clamp(member.MorningHour) : 9;

        public static int Evening(CoachMember member) =>
            member != null && (member.MorningHour != 0 || member.EveningHour != 0) ? Clamp(member.EveningHour) : 22;

        /// <summary>Handles a coach link code or an evening answer. False leaves the message to the admin bot.</summary>
        public static async Task<bool> TryHandleAsync(string token, BaleIncoming message)
        {
            if (message == null || token == null) return false;
            var text = (message.Text ?? "").Trim();
            var link = LinkCode.Match(Latin(text));
            if (link.Success)
            {
                await LinkAsync(token, message, "h" + link.Groups[1].Value).ConfigureAwait(false);
                return true;
            }

            var found = FindChat(message.ChatId);
            if (found == null) return false;
            if (text.StartsWith("/", StringComparison.Ordinal)) return false;
            if (found.Member.Safety == "stopped")
            {
                await Say(token, message.ChatId, Hold).ConfigureAwait(false);
                return true;
            }
            if (CoachProgram.Crisis(text))
            {
                found.Member.Safety = "stopped";
                found.Member.BaleStep = null;
                CoachStore.SaveMember(found.Company, found.Member);
                await Say(token, message.ChatId, Hold).ConfigureAwait(false);
                return true;
            }
            if (string.IsNullOrEmpty(found.Member.BaleStep))
            {
                await Say(token, message.ChatId,
                    "تمرین صبح می‌آید و شب نتیجه را همین‌جا می‌پرسم. ساعت‌ها را از صفحه «بله» در برنامه عوض کنید.").ConfigureAwait(false);
                return true;
            }
            await AnswerAsync(token, found, text).ConfigureAwait(false);
            return true;
        }

        private static async Task RunAsync()
        {
            var now = DateTime.Now;
            foreach (var tenant in TenantStore.GetTenants())
            {
                var kind = StoreTypes.Get(tenant.StoreType);
                if (kind == null || kind.Kind != SiteKinds.Coach || !string.Equals(kind.Id, tenant.StoreType, StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    CoachStore.Ensure(tenant.CompanyCode);
                    var exercises = CoachStore.Exercises(tenant.CompanyCode);
                    foreach (var member in CoachStore.Members(tenant.CompanyCode))
                        await SendDueAsync(tenant.CompanyCode, member, exercises, now).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    System.Diagnostics.Trace.TraceError("Coach Bale " + tenant.CompanyCode + ": " + ex.Message);
                }
            }
        }

        private static async Task SendDueAsync(string company, CoachMember member, System.Collections.Generic.IList<CoachExercise> exercises, DateTime now)
        {
            if (member.BaleChatId <= 0 || member.Safety != "clear" || string.IsNullOrEmpty(member.Goal)) return;
            var morning = Morning(member);
            var evening = Evening(member);
            var rows = CoachStore.CheckIns(company, member.CustomerId);
            var plan = CoachProgram.Plan(member, exercises, rows);
            if (now.Hour >= morning && !SentToday(member.MorningSentOn, now) && Claim(company, member.Id, "MorningSentOn", now))
            {
                member.MorningSentOn = now;
                member.BaleStep = null;
                CoachStore.SaveMember(company, member);
                await Say(BaleNotifier.BotToken, member.BaleChatId, MorningText(plan)).ConfigureAwait(false);
            }
            if (now.Hour >= evening && !SentToday(member.EveningSentOn, now) && Claim(company, member.Id, "EveningSentOn", now))
            {
                member.EveningSentOn = now;
                var already = plan.Exercise != null && rows.Any(r => r.Week == plan.Exercise.Week && r.Day == plan.Exercise.Day);
                var ask = !plan.Finished && !plan.Locked && plan.Exercise != null && !already;
                if (ask)
                {
                    member.BaleStep = "done";
                    member.BaleDone = null;
                    member.BaleMoment = null;
                }
                CoachStore.SaveMember(company, member);
                var night = plan.Finished ? "هشت هفته تمام شد. تمرین تازه‌ای برای شب نمانده."
                    : plan.Locked ? "این روز هنوز باز نیست. اول دوره ۸ هفته را باز کنید."
                    : already ? "شب بخیر. تمرین امروز را قبلاً ثبت کرده‌اید."
                    : EveningText(plan);
                await Say(BaleNotifier.BotToken, member.BaleChatId, night).ConfigureAwait(false);
            }
            var weeks = rows.Count / 7;
            if (now.Hour >= evening && weeks > member.ReportWeekSent && rows.Count % 7 == 0)
            {
                if (!ClaimReport(company, member.Id, weeks)) return;
                member.ReportWeekSent = weeks;
                CoachStore.SaveMember(company, member);
                await Say(BaleNotifier.BotToken, member.BaleChatId, ReportText(member, rows, weeks)).ConfigureAwait(false);
            }
        }

        private static async Task AnswerAsync(string token, Found found, string text)
        {
            var member = found.Member;
            var flat = Latin(text);
            if (member.BaleStep == "done")
            {
                var done = DoneOf(flat);
                if (done == null)
                {
                    await Say(token, found.ChatId, "یکی از این سه را بنویسید: بله، بخشی، یا نه.").ConfigureAwait(false);
                    return;
                }
                member.BaleDone = done;
                member.BaleStep = "moment";
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, "آن حرف امروز پیش آمد؟ بنویسید: نیفتاد، گفتم، یا نتوانستم.").ConfigureAwait(false);
                return;
            }
            if (member.BaleStep == "moment")
            {
                var moment = MomentOf(flat);
                if (moment == null)
                {
                    await Say(token, found.ChatId, "بنویسید: نیفتاد، گفتم، یا نتوانستم.").ConfigureAwait(false);
                    return;
                }
                member.BaleMoment = moment;
                member.BaleStep = "close";
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, "بعد از این کار حالتان از ۱ تا ۵ چه بود؟ ۱ هنوز سنگین است و ۵ کمی سبک‌تر. فقط همان عدد را بفرستید.").ConfigureAwait(false);
                return;
            }
            if (member.BaleStep == "close")
            {
                var close = CloseOf(flat);
                if (close == 0)
                {
                    await Say(token, found.ChatId, "یک عدد از ۱ تا ۵ بفرستید.").ConfigureAwait(false);
                    return;
                }
                await SaveAnswerAsync(token, found, close).ConfigureAwait(false);
            }
        }

        private static async Task SaveAnswerAsync(string token, Found found, int close)
        {
            var member = found.Member;
            var rows = CoachStore.CheckIns(found.Company, member.CustomerId);
            var plan = CoachProgram.Plan(member, CoachStore.Exercises(found.Company), rows);
            member.BaleStep = null;
            if (plan.Finished || plan.Locked || plan.Exercise == null
                || rows.Any(r => r.Week == plan.Exercise.Week && r.Day == plan.Exercise.Day))
            {
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, "این تمرین قبلاً ثبت شده، یا این روز هنوز باز نیست.").ConfigureAwait(false);
                return;
            }
            var reply = CoachProgram.FallbackReply(member.BaleDone, 3, member.BaleMoment);
            CoachStore.AddCheckIn(found.Company, new CoachCheckIn
            {
                CustomerId = member.CustomerId,
                Week = plan.Exercise.Week,
                Day = plan.Exercise.Day,
                Axis = plan.Exercise.Axis,
                Done = member.BaleDone,
                Moment = member.BaleMoment,
                Hard = 3,
                Close = close,
                Note = "",
                Reply = reply,
                FromAi = false
            });
            CoachStore.SaveMember(found.Company, member);
            await Say(token, found.ChatId, reply).ConfigureAwait(false);
            rows = CoachStore.CheckIns(found.Company, member.CustomerId);
            var weeks = rows.Count / 7;
            if (weeks > member.ReportWeekSent && rows.Count % 7 == 0 && ClaimReport(found.Company, member.Id, weeks))
            {
                member.ReportWeekSent = weeks;
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, ReportText(member, rows, weeks)).ConfigureAwait(false);
            }
        }

        private static async Task LinkAsync(string token, BaleIncoming message, string code)
        {
            var companies = Companies(code);
            CoachMember member = null;
            var company = companies.FirstOrDefault();
            if (company != null)
            {
                member = NikooDb.Query(NikooTables.CoachMembers, new Row
                {
                    ["CompanyCode"] = company,
                    ["BaleLinkCode"] = code
                }).FirstOrDefault(m => m.BaleCodeUntil.HasValue && m.BaleCodeUntil.Value >= DateTime.Now);
            }
            if (member == null)
            {
                await Say(token, message.ChatId, "این کد وصل شدن معتبر نیست یا تمام شده. از صفحه «بله» در برنامه یک کد تازه بگیرید.").ConfigureAwait(false);
                return;
            }
            foreach (var otherCompany in ChatCompanies(message.ChatId))
            {
                var other = NikooDb.Query(NikooTables.CoachMembers, new Row
                {
                    ["CompanyCode"] = otherCompany,
                    ["BaleChatId"] = message.ChatId
                }).FirstOrDefault();
                if (other == null || (otherCompany == company && other.Id == member.Id)) continue;
                other.BaleChatId = 0;
                CoachStore.SaveMember(otherCompany, other);
            }
            member.BaleChatId = message.ChatId;
            member.BaleLinkCode = null;
            member.BaleCodeUntil = null;
            CoachStore.SaveMember(company, member);
            await Say(token, message.ChatId,
                "این گفتگو به تمرین شما وصل شد. صبح ساعت " + Morning(member).ToFa()
                + " تمرین می‌آید و شب ساعت " + Evening(member).ToFa()
                + " نتیجه را می‌پرسم. ساعت را از صفحه «بله» در برنامه عوض کنید.").ConfigureAwait(false);
        }

        private static string MorningText(CoachDayPlan plan)
        {
            if (plan.Finished) return "هشت هفته تمام شد. دو کار کوچک را ادامه بدهید. تمرین تازه‌ای برای صبح نمانده.";
            if (plan.Locked) return "هفته اول تمام شد. تمرین امروز وقتی می‌آید که دوره ۸ هفته باز شود.";
            if (plan.Exercise == null) return "تمرین امروز هنوز چیده نشده.";
            var body = plan.Body ?? "";
            if (body.Length > 500) body = body.Substring(0, 500);
            return "صبح بخیر.\nهفته " + plan.Position.ToFa() + " از ۸، روز " + plan.Day.ToFa()
                + "\n" + plan.Exercise.Title
                + "\n\n" + body
                + "\n\nجمله امروز: " + CoachProgram.WritePrompt(plan.Exercise.Week, plan.Exercise.Day)
                + "\nاگر دعوا نشد، همین جمله را بنویسید یا یک بار آرام بگویید. شب نتیجه را همین‌جا می‌پرسم.";
        }

        private static string EveningText(CoachDayPlan plan)
        {
            return "شب بخیر.\nتمرین امروز: " + plan.Exercise.Title
                + "\nجمله: " + CoachProgram.WritePrompt(plan.Exercise.Week, plan.Exercise.Day)
                + "\n\nانجامش دادید؟ بنویسید: بله، بخشی، یا نه.";
        }

        private static string ReportText(CoachMember member, System.Collections.Generic.IList<CoachCheckIn> rows, int weeks)
        {
            var weekRows = rows.Skip((weeks - 1) * 7).Take(7).ToList();
            var score = CoachProgram.Score(weekRows);
            return "کارنامه هفته " + weeks.ToFa()
                + "\n" + weekRows.Count.ToFa() + " تمرین این هفته ثبت شد."
                + "\nرشد فردی: " + score.Self.ToFa()
                + "\nمهارت حرف زدن: " + score.Skill.ToFa()
                + "\nکیفیت رابطه: " + score.Bond.ToFa()
                + "\nروزی که ثبت نکردید توی این عددها نیست. اگر «نه» زدید، همان روز صفر مانده.";
        }

        private const string Hold =
            "مسیر تمرین متوقف شد. اگر در خطر فوری هستید با اورژانس ۱۱۵ تماس بگیرید. اورژانس اجتماعی ۱۲۳ و خط بهزیستی ۱۴۸۰ هم هستند.";

        private static string DoneOf(string text)
        {
            if (text.Contains("بخش") || text.Contains("نصف")) return "part";
            if (text.Contains("نه") || text.Contains("خير") || text == "no") return "no";
            if (text.Contains("بله") || text.Contains("آره") || text.Contains("اره") || text.Contains("آری") || text == "yes") return "yes";
            return null;
        }

        private static string MomentOf(string text)
        {
            if (text.Contains("نتوان") || text.Contains("جاماند") || text.Contains("جا ماند")) return "missed";
            if (text.Contains("نیفت") || text.Contains("نشد") || text.Contains("نبود")) return "none";
            if (text.Contains("گفتم") || text.Contains("گفتمش")) return "used";
            return null;
        }

        private static int CloseOf(string text)
        {
            var digit = text.FirstOrDefault(c => c >= '1' && c <= '5');
            return digit == 0 ? 0 : digit - '0';
        }

        private static bool SentToday(DateTime? sent, DateTime now) => sent.HasValue && sent.Value.Date == now.Date;

        private static bool Claim(string company, int id, string column, DateTime now)
        {
            return NikooDb.Execute("UPDATE " + NikooDb.Table(NikooTables.CoachMembers.Name)
                + " SET " + NikooDb.Name(column) + " = @Now WHERE [CompanyCode] = @Company AND [Id] = @Id AND ("
                + NikooDb.Name(column) + " IS NULL OR " + NikooDb.Name(column) + " < @Day)",
                new Row { ["Now"] = now, ["Day"] = now.Date, ["Company"] = company, ["Id"] = id }) > 0;
        }

        private static bool ClaimReport(string company, int id, int weeks)
        {
            return NikooDb.Execute("UPDATE " + NikooDb.Table(NikooTables.CoachMembers.Name)
                + " SET [ReportWeekSent] = @Weeks WHERE [CompanyCode] = @Company AND [Id] = @Id AND [ReportWeekSent] < @Weeks",
                new Row { ["Weeks"] = weeks, ["Company"] = company, ["Id"] = id }) > 0;
        }

        private static System.Collections.Generic.List<string> Companies(string code) =>
            NikooDb.Column<string>("SELECT [CompanyCode] FROM " + NikooDb.Table(NikooTables.CoachMembers.Name)
                + " WHERE [BaleLinkCode] = @Code", new Row { ["Code"] = code });

        private static System.Collections.Generic.List<string> ChatCompanies(long chatId) =>
            NikooDb.Column<string>("SELECT [CompanyCode] FROM " + NikooDb.Table(NikooTables.CoachMembers.Name)
                + " WHERE [BaleChatId] = @Chat", new Row { ["Chat"] = chatId });

        private static Found FindChat(long chatId)
        {
            var company = ChatCompanies(chatId).FirstOrDefault();
            if (company == null) return null;
            var member = NikooDb.Query(NikooTables.CoachMembers, new Row
            {
                ["CompanyCode"] = company,
                ["BaleChatId"] = chatId
            }).FirstOrDefault();
            return member == null ? null : new Found { Company = company, Member = member, ChatId = chatId };
        }

        private static Task Say(string token, long chatId, string text) =>
            BaleNotifier.ReplyAsync(token, chatId, text);

        private static int Clamp(int hour) => hour < 0 ? 0 : hour > 23 ? 23 : hour;

        private static string Latin(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            var chars = text.ToCharArray();
            for (var i = 0; i < chars.Length; i++)
            {
                if (chars[i] >= '۰' && chars[i] <= '۹') chars[i] = (char)('0' + chars[i] - '۰');
                else if (chars[i] >= '٠' && chars[i] <= '٩') chars[i] = (char)('0' + chars[i] - '٠');
            }
            return new string(chars).Replace("\u200c", "").Trim();
        }

        private sealed class Found
        {
            public string Company;
            public CoachMember Member;
            public long ChatId;
        }
    }
}
