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

        /// <summary>Sends the morning practice and the evening questions now, so the member can try the Bale path without waiting for the clock.</summary>
        public static async Task<string> SendTestAsync(string company, CoachMember member)
        {
            var token = BaleNotifier.BotToken;
            if (token == null) return "بازوی بله هنوز وصل نشده. توکن را در اطلاع‌رسانی بله بگذارید.";
            if (member == null || member.BaleChatId <= 0) return "اول لینک بله را باز کنید تا گفتگو وصل شود.";
            if (member.Safety != "clear" || string.IsNullOrEmpty(member.Goal)) return "اول پرسش ایمنی و سؤال‌های شروع را تمام کنید.";
            CoachStore.Ensure(company);
            var exercises = CoachStore.Exercises(company);
            var rows = CoachStore.CheckIns(company, member.CustomerId);
            var plan = CoachProgram.Plan(member, exercises, rows);
            var seven = WeekExercises(company, member, rows, plan);
            var ask = !plan.Finished && seven.Count > 0;
            member.BaleStep = ask ? "pick" : null;
            CoachStore.SaveMember(company, member);
            await Say(token, member.BaleChatId, "🧪 این پیام آزمایشی است. همان مسیر صبح و شب است.").ConfigureAwait(false);
            await Say(token, member.BaleChatId, MorningText(plan)).ConfigureAwait(false);
            var week = ChoiceWeek(member, rows, plan);
            var weekRows = rows.Where(r => r.Week == week).GroupBy(r => r.Day).Select(g => g.First()).OrderBy(r => r.Day).ToList();
            if (weekRows.Count >= 7)
            {
                var path = CoachProgram.MemberPath(member);
                var number = Array.IndexOf(path, week) + 1;
                if (number < 1) number = 1;
                await Say(token, member.BaleChatId, "🧪 نمونهٔ کارنامه، چون هفت روز این هفته ثبت شده.\n\n" + ReportText(weekRows, exercises, number)).ConfigureAwait(false);
            }
            if (ask)
                await Say(token, member.BaleChatId, EveningText(plan, seven), DayKeys).ConfigureAwait(false);
            return null;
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
                    "💬 تمرین صبح می‌آید و شب نتیجه را همین‌جا می‌پرسم.\n⏰ ساعت‌ها را از صفحه «بله» در برنامه عوض کنید.",
                    removeKeys: true).ConfigureAwait(false);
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
                var seven = WeekExercises(company, member, rows, plan);
                var ask = !plan.Finished && seven.Count > 0;
                if (ask) member.BaleStep = "pick";
                CoachStore.SaveMember(company, member);
                var night = plan.Finished
                    ? "🏁 هشت هفته تمام شد.\nدو کار کوچک را ادامه بدهید. تمرین تازه‌ای برای شب نمانده."
                    : EveningText(plan, seven);
                await Say(BaleNotifier.BotToken, member.BaleChatId, night, ask ? DayKeys : null, !ask).ConfigureAwait(false);
            }
            if (now.Hour >= evening)
                await SendReportIfDueAsync(BaleNotifier.BotToken, company, member, member.BaleChatId).ConfigureAwait(false);
        }

        private static async Task AnswerAsync(string token, Found found, string text)
        {
            var member = found.Member;
            var flat = Latin(text);
            var step = member.BaleStep ?? "";
            if (step == "moment" || step == "close" || step.StartsWith("note", StringComparison.Ordinal))
            {
                member.BaleStep = "pick";
                step = "pick";
                CoachStore.SaveMember(found.Company, member);
            }
            if (step == "pick" || step == "done")
            {
                var day = DayOf(flat);
                if (day == 0)
                {
                    var rows = CoachStore.CheckIns(found.Company, member.CustomerId);
                    var plan = CoachProgram.Plan(member, CoachStore.Exercises(found.Company), rows);
                    await Say(token, found.ChatId, EveningText(plan, WeekExercises(found.Company, member, rows, plan)), DayKeys).ConfigureAwait(false);
                    return;
                }
                member.BaleStep = "s" + day.ToString(CultureInfo.InvariantCulture);
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, "روز " + day.ToFa() + " را چطور انجام دادید؟\n👇 یکی از سه حالت را بزنید: بله، بخشی، یا نه.", DoneKeys).ConfigureAwait(false);
                return;
            }
            if (step.Length == 2 && step[0] == 's')
            {
                var done = DoneOf(flat);
                if (done == null)
                {
                    await Say(token, found.ChatId, "👇 یکی از سه حالت را بزنید: بله، بخشی، یا نه.", DoneKeys).ConfigureAwait(false);
                    return;
                }
                member.BaleStep = "f" + step[1] + DoneLetter(done);
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, "🌡 حال همان روز چه بود؟\n۱ هنوز سنگین است و ۵ کمی سبک‌تر.\n👇 عدد همان روز را بزنید.", CloseKeys).ConfigureAwait(false);
                return;
            }
            if (step.Length == 3 && step[0] == 'f')
            {
                var close = CloseOf(flat);
                if (close == 0)
                {
                    await Say(token, found.ChatId, "👇 یک عدد از ۱ تا ۵ بفرستید.", CloseKeys).ConfigureAwait(false);
                    return;
                }
                member.BaleStep = "n" + step.Substring(1) + close.ToString(CultureInfo.InvariantCulture);
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, "✍️ اگر جمله‌ای نوشتید، همین‌جا بفرستید.\nاگر ننوشتید، بنویسید: ننوشتم.", removeKeys: true).ConfigureAwait(false);
                return;
            }
            if (step.Length == 4 && step[0] == 'n')
            {
                var note = text == "ننوشتم" || text == "-" ? "" : text;
                await SaveAnswerAsync(token, found, step, note).ConfigureAwait(false);
            }
        }

        private static async Task SaveAnswerAsync(string token, Found found, string step, string note)
        {
            var member = found.Member;
            var day = step[1] - '0';
            var done = LetterDone(step[2]);
            var close = step[3] - '0';
            var rows = CoachStore.CheckIns(found.Company, member.CustomerId);
            var exercises = CoachStore.Exercises(found.Company);
            var plan = CoachProgram.Plan(member, exercises, rows);
            var week = ChoiceWeek(member, rows, plan);
            var exercise = exercises.FirstOrDefault(e => e.Week == week && e.Day == day);
            member.BaleStep = null;
            if (exercise == null || close < 1 || close > 5 || done == null)
            {
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, "🔒 این روز در هفتهٔ قابل ثبت پیدا نشد.", removeKeys: true).ConfigureAwait(false);
                return;
            }
            if (plan.Locked && !rows.Any(r => r.Week == week))
            {
                CoachStore.SaveMember(found.Company, member);
                await Say(token, found.ChatId, "🔒 هفتهٔ تازه هنوز باز نیست. نتیجهٔ هفته‌ای را ثبت کنید که تمرینش را داشته‌اید.", removeKeys: true).ConfigureAwait(false);
                return;
            }
            var kept = CoachStore.Clip(note, 200);
            var moment = done == "yes" ? "used" : done == "part" ? "missed" : "none";
            var reply = CoachProgram.FallbackReply(done, 3, moment);
            CoachStore.SaveCheckIn(found.Company, new CoachCheckIn
            {
                CustomerId = member.CustomerId,
                Week = exercise.Week,
                Day = exercise.Day,
                Axis = exercise.Axis,
                Done = done,
                Moment = moment,
                Hard = 3,
                Close = close,
                Note = kept,
                Reply = reply,
                FromAi = false
            });
            CoachStore.SaveMember(found.Company, member);
            var saved = "✅ روز " + day.ToFa() + " ثبت شد\n"
                + DoneLabel(done) + "\n🌡 حال این روز: " + close.ToFa() + " از ۵، " + FeelWord(close);
            if (!string.IsNullOrEmpty(kept)) saved += "\n\n✍️ نوشتهٔ شما:\n«" + kept + "»";
            saved += "\n\n" + reply;
            await Say(token, found.ChatId, saved, removeKeys: true).ConfigureAwait(false);
            await SendReportIfDueAsync(token, found.Company, member, found.ChatId).ConfigureAwait(false);
        }

        private static async Task SendReportIfDueAsync(string token, string company, CoachMember member, long chatId)
        {
            var rows = CoachStore.CheckIns(company, member.CustomerId);
            var path = CoachProgram.MemberPath(member);
            var next = member.ReportWeekSent + 1;
            if (next > path.Length) return;
            var week = path[next - 1];
            var weekRows = rows.Where(r => r.Week == week).GroupBy(r => r.Day).Select(g => g.First()).OrderBy(r => r.Day).ToList();
            if (weekRows.Count < 7) return;
            if (!ClaimReport(company, member.Id, next)) return;
            member.ReportWeekSent = next;
            CoachStore.SaveMember(company, member);
            await Say(token, chatId, ReportText(weekRows, CoachStore.Exercises(company), next), removeKeys: true).ConfigureAwait(false);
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
                await Say(token, message.ChatId, "⏳ این کد وصل شدن معتبر نیست یا تمام شده.\nاز صفحه «بله» در برنامه یک کد تازه بگیرید.").ConfigureAwait(false);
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
                "✅ این گفتگو وصل شد\n\n🌅 صبح ساعت " + Morning(member).ToFa()
                + " تمرین می‌آید\n🌙 شب ساعت " + Evening(member).ToFa()
                + " نتیجه را می‌پرسم\n\n⏰ ساعت را از صفحه «بله» در برنامه عوض کنید.").ConfigureAwait(false);
        }

        private static readonly string[][] DayKeys = {
            new[] { "روز ۱", "روز ۲", "روز ۳" },
            new[] { "روز ۴", "روز ۵", "روز ۶" },
            new[] { "روز ۷" }
        };
        private static readonly string[][] DoneKeys = { new[] { "✅ بله", "🌗 بخشی", "✋ نه" } };
        private static readonly string[][] CloseKeys = { new[] { "۱", "۲", "۳" }, new[] { "۴", "۵" } };

        private static string EveningText(CoachDayPlan plan, System.Collections.Generic.IList<CoachExercise> seven)
        {
            var lines = string.Join("\n", seven.Select(e => e.Day.ToFa() + ". " + Short(e.Title)));
            var head = plan.Locked
                ? "🌙 تمرین‌های هفتهٔ قبل\nهفتهٔ تازه هنوز باز نیست. می‌توانید نتیجه و حال همین هفت تمرین را ثبت کنید."
                : "🌙 کدام تمرین این هفته را ثبت می‌کنید؟\nفقط مال امروز نیست. از هفت روز، یکی را انتخاب کنید.";
            return head + "\n\n" + lines + "\n\n👇 روز را بزنید. بعد برای همان روز یکی از سه حالت را می‌پرسد: بله، بخشی، یا نه.";
        }

        private static string ReportText(System.Collections.Generic.IList<CoachCheckIn> weekRows, System.Collections.Generic.IList<CoachExercise> exercises, int weeks)
        {
            var days = weekRows.OrderBy(r => r.Day).ToList();
            var score = CoachProgram.Score(days);
            var avg = (int)Math.Round(days.Average(r => (double)r.Close));
            var heavy = days.OrderBy(r => r.Close).ThenBy(r => r.Day).First();
            var light = days.OrderByDescending(r => r.Close).ThenBy(r => r.Day).First();
            var lines = string.Join("\n", days.Select(r =>
            {
                var title = exercises == null ? null : exercises.Where(e => e.Week == r.Week && e.Day == r.Day).Select(e => e.Title).FirstOrDefault();
                return "روز " + r.Day.ToFa() + " · " + Short(title) + "\n" + DoneLabel(r.Done) + "  ·  🌡 " + r.Close.ToFa() + " از ۵، " + FeelWord(r.Close);
            }));
            var span = heavy.Day == light.Day || heavy.Close == light.Close
                ? "حال روزها نزدیک هم بوده، حدود " + avg.ToFa() + " از ۵."
                : "سنگین‌ترین حال، روز " + heavy.Day.ToFa() + " بود. سبک‌ترین حال، روز " + light.Day.ToFa() + " بود.";
            return "📋 کارنامهٔ هفته " + weeks.ToFa()
                + "\n\n✅ بله: " + days.Count(r => r.Done == "yes").ToFa()
                + "   🌗 بخشی: " + days.Count(r => r.Done == "part").ToFa()
                + "   ✋ نه: " + days.Count(r => r.Done == "no").ToFa()
                + "\n\n🌱 رشد فردی: " + score.Self.ToFa()
                + "\n💬 مهارت حرف زدن: " + score.Skill.ToFa()
                + "\n🤝 کیفیت رابطه: " + score.Bond.ToFa()
                + "\n\n🌡 حال روزهای همین هفته\n" + lines
                + "\n\nمیانگین حال: " + avg.ToFa() + " از ۵.\n" + span;
        }

        private static System.Collections.Generic.List<CoachExercise> WeekExercises(string company, CoachMember member, System.Collections.Generic.IList<CoachCheckIn> rows, CoachDayPlan plan)
        {
            var week = ChoiceWeek(member, rows, plan);
            return CoachStore.Exercises(company).Where(e => e.Week == week).OrderBy(e => e.Day).Take(7).ToList();
        }

        private static int ChoiceWeek(CoachMember member, System.Collections.Generic.IList<CoachCheckIn> rows, CoachDayPlan plan)
        {
            var path = CoachProgram.MemberPath(member);
            if (plan.Finished) return path[path.Length - 1];
            if (!plan.Locked) return plan.Week.Number;
            var index = Math.Max(0, plan.Position - 2);
            return path[Math.Min(index, path.Length - 1)];
        }

        private static int DayOf(string text)
        {
            var digit = text.Where(c => c >= '1' && c <= '7').Select(c => c - '0').FirstOrDefault();
            return digit;
        }

        private static string DoneLetter(string done)
        {
            if (done == "part") return "p";
            if (done == "no") return "n";
            return "y";
        }

        private static string LetterDone(char letter)
        {
            if (letter == 'p') return "part";
            if (letter == 'n') return "no";
            if (letter == 'y') return "yes";
            return null;
        }

        private static string DoneLabel(string done)
        {
            if (done == "part") return "🌗 بخشی";
            if (done == "no") return "✋ نه";
            return "✅ بله";
        }

        private static string FeelWord(int close)
        {
            if (close <= 2) return "سنگین";
            if (close >= 4) return "کمی سبک‌تر";
            return "وسط";
        }

        private static string Short(string title)
        {
            title = title ?? "";
            return title.Length <= 42 ? title : title.Substring(0, 42) + "…";
        }

        private static string MorningText(CoachDayPlan plan)
        {
            if (plan.Finished) return "🏁 هشت هفته تمام شد.\nدو کار کوچک را ادامه بدهید. تمرین تازه‌ای برای صبح نمانده.";
            if (plan.Locked) return "🔒 هفتهٔ اول تمام شد.\nتمرین امروز وقتی می‌آید که دوره ۸ هفته باز شود.";
            if (plan.Exercise == null) return "⏳ تمرین امروز هنوز چیده نشده.";
            var body = plan.Body ?? "";
            if (body.Length > 500) body = body.Substring(0, 500);
            return "🌅 صبح بخیر\n\n📅 هفته " + plan.Position.ToFa() + " از ۸  ·  روز " + plan.Day.ToFa()
                + "\n\n🎯 " + plan.Exercise.Title
                + "\n\n" + body
                + "\n\n✍️ جملهٔ امروز\n«" + CoachProgram.WritePrompt(plan.Exercise.Week, plan.Exercise.Day) + "»"
                + "\n\nاگر دعوا نشد، همین جمله را بنویسید یا یک بار آرام بگویید.\n🌙 شب نتیجه را همین‌جا می‌پرسم.";
        }

        private const string Hold =
            "🛑 مسیر تمرین متوقف شد.\nاگر در خطر فوری هستید با اورژانس ۱۱۵ تماس بگیرید.\nاورژانس اجتماعی ۱۲۳\nخط بهزیستی ۱۴۸۰";

        private static string DoneOf(string text)
        {
            if (text.Contains("بخش") || text.Contains("نصف")) return "part";
            if (text.Contains("نه") || text.Contains("خير") || text == "no") return "no";
            if (text.Contains("بله") || text.Contains("آره") || text.Contains("اره") || text.Contains("آری") || text == "yes") return "yes";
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

        private static async Task Say(string token, long chatId, string text, string[][] keys = null, bool removeKeys = false)
        {
            if (keys == null && !removeKeys)
            {
                await BaleNotifier.ReplyAsync(token, chatId, text).ConfigureAwait(false);
                return;
            }
            object markup = removeKeys
                ? (object)new { remove_keyboard = true }
                : new { keyboard = keys, resize_keyboard = true, one_time_keyboard = true };
            try
            {
                await BaleApi.CallAsync(token, "sendMessage", new { chat_id = chatId, text, reply_markup = markup }).ConfigureAwait(false);
            }
            catch (BaleException)
            {
                await BaleNotifier.ReplyAsync(token, chatId, text).ConfigureAwait(false);
            }
        }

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
