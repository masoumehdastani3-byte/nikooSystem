using System;
using System.Collections.Generic;
using System.Linq;
using NikooSystem.Models.Store;

namespace NikooSystem.Helpers
{
    public sealed class CoachWeekInfo
    {
        public int Number { get; set; }
        public string Theme { get; set; }
        public string Goal { get; set; }
        public string Focus { get; set; }
        public string Welcome { get; set; }
    }

    /// <summary>What the member sees today. The shared core stays in weeks; personalization changes order, length and emphasis.</summary>
    public sealed class CoachDayPlan
    {
        public int Position { get; set; }
        public int Day { get; set; }
        public CoachWeekInfo Week { get; set; }
        public CoachExercise Exercise { get; set; }
        public bool Easy { get; set; }
        public bool Locked { get; set; }
        public bool Finished { get; set; }
        public string Emphasis { get; set; }
        /// <summary>How to meet tension if it shows up. A quiet day does not need this.</summary>
        public string TensionCue { get; set; }
        /// <summary>The rehearsal the member can finish whether or not the situation happened.</summary>
        public string Body { get; set; }
        /// <summary>What to use only if that situation actually happens today.</summary>
        public string Live { get; set; }
        /// <summary>Label for the tension line. For swearing-then-cutoff it points to the moment before the blowup.</summary>
        public string CueLead { get; set; }
    }

    public sealed class CoachScore
    {
        public int Self { get; set; }
        public int Skill { get; set; }
        public int Bond { get; set; }
        public int Days { get; set; }
        public string Line { get; set; }
    }

    /// <summary>What was heard before any exercise. It describes a pattern and names no one at fault.</summary>
    public sealed class CoachPicture
    {
        public string Heard { get; set; }
        public string Stance { get; set; }
        public string Start { get; set; }
    }

    /// <summary>The shared 8-week core for the relationship coach, and the rules that keep it non-shaming.</summary>
    public static class CoachProgram
    {
        public const string Brand = "هم‌قدم";
        public const string Line = "کوچ هوشمند رشد رابطه";
        public const int Days = 56;
        public const int FreeDays = 7;
        public const int PackageDays = 56;

        private static readonly string[] CrisisWords =
        {
            "خودکشی", "خودزنی", "خودآزاری", "کتک", "چاقو", "اسلحه", "تجاوز", "مواد مخدر", "خفه‌ام", "خفه ام"
        };

        private static readonly string[] UnsafeReplyWords =
        {
            "اختلال", "تشخیص", "افسردگی", "دارو", "طلاق", "مقصر", "خراب می‌کنی", "خراب میکنی", "باید عوض"
        };

        public static readonly IReadOnlyList<CoachWeekInfo> Weeks = new[]
        {
            W(1, "بودن و شنیدن", "عادت روزانه؛ گفتگوی کوتاه بدون اصلاح طرف مقابل", "رشد فردی", "مثلاً به جای «تو هیچ‌وقت گوش نمی‌دهی» بگویید: الان خسته‌ام. ده دقیقه دیگر حرف می‌زنیم."),
            W(2, "اسم احساس", "نام‌گذاری احساس و نیاز؛ کمتر واکنش خودکار", "رشد فردی", "مثلاً به جای «حالم بده» بگویید: خسته‌ام. لازم نیست همان لحظه مشکل حل شود."),
            W(3, "شنیدن", "بازتاب حرف طرف مقابل قبل از پاسخ", "مهارت ارتباطی", "مثلاً اگر گفت «امروز تنها بودم»، قبل از جواب بپرسید: یعنی امروز تنها بودی؟"),
            W(4, "روشن حرف زدن", "درخواست به‌جای گلایه؛ مشاهده به‌جای برچسب", "مهارت ارتباطی", "مثلاً به جای «تو شلخته‌ای» بگویید: ظرف‌های دیروز هنوز در سینک است."),
            W(5, "تشکر مشخص", "سپاس مشخص و توجه به دنیای درونی همسر", "کیفیت رابطه", "مثلاً به جای «همه چیز خوبه» بگویید: ممنون که امروز بچه‌ها را از مدرسه آوردی."),
            W(6, "قبل از فحش و قهر", "توقف تشدید و یک ترمیم کوچک بعد از تنش", "کیفیت رابطه و مهارت ارتباطی", "قبل از فحش، اگر صدا کوتاه شد بگویید: داره تند می‌شود. من ساعت نه برمی‌گردم."),
            W(7, "آشتی و نزدیک شدن", "عذرخواهی مؤثر و بازسازی حس امنیت", "کیفیت رابطه", "مثلاً بگویید: دیروز وسط حرفت پریدم. امروز تا آخر گوش می‌دهم."),
            W(8, "ادامه دادن", "جمع‌بندی و انتخاب دو یا سه عادت ماندگار", "هر سه محور", "دو کار را نگه دارید. مثلاً سه نفس قبل از جواب، و جمله «امروز این کار برای من سخت است».")
        };

        public static CoachWeekInfo Week(int number)
        {
            return Weeks.FirstOrDefault(w => w.Number == number) ?? Weeks[0];
        }

        public static IEnumerable<CoachExercise> Core()
        {
            return Week1().Concat(Week2()).Concat(Week3()).Concat(Week4())
                .Concat(Week5()).Concat(Week6()).Concat(Week7()).Concat(Week8());
        }

        /// <summary>Swearing, or swearing followed by a cold cutoff. The first week teaches the moment before that.</summary>
        public static bool StopsEarly(CoachMember member)
        {
            return member != null && (member.Tension == "harsh" || member.Tension == "harshoff" || member.History == "harshoff");
        }

        /// <summary>That pattern starts on the week that stops the slide, before the later habits.</summary>
        private static int[] Route(CoachMember member)
        {
            if (StopsEarly(member)) return new[] { 6, 3, 4, 1, 2, 7, 5, 8 };
            return Path(member == null ? null : member.Goal);
        }

        public static int[] Path(string goal)
        {
            switch (goal)
            {
                case "tension": return new[] { 1, 3, 6, 2, 4, 7, 5, 8 };
                case "thanks": return new[] { 1, 5, 2, 3, 4, 6, 7, 8 };
                case "close": return new[] { 1, 2, 7, 3, 5, 6, 4, 8 };
                default: return new[] { 1, 2, 3, 4, 5, 6, 7, 8 };
            }
        }

        public static bool PackageOpen(CoachMember member)
        {
            return member != null && member.Safety != "stopped"
                && member.PackageUntil.HasValue && member.PackageUntil.Value.Date >= DateTime.Today;
        }

        /// <summary>The 8 theme numbers in this member's order.</summary>
        public static int[] MemberPath(CoachMember member) => Route(member);

        public static CoachDayPlan Plan(CoachMember member, IList<CoachExercise> exercises, IList<CoachCheckIn> done)
        {
            var list = done ?? new List<CoachCheckIn>();
            var path = Route(member);
            var plan = new CoachDayPlan();
            var index = 0;
            var nextDay = 1;
            for (; index < path.Length; index++)
            {
                var have = list.Where(r => r.Week == path[index]).Select(r => r.Day).Distinct().ToList();
                if (have.Count >= 7) continue;
                nextDay = Enumerable.Range(1, 7).First(d => !have.Contains(d));
                break;
            }
            if (index >= path.Length)
            {
                plan.Finished = true;
                plan.Position = 8;
                plan.Day = 7;
                plan.Week = Week(path[path.Length - 1]);
                return plan;
            }

            var canonical = path[index];
            plan.Position = index + 1;
            plan.Day = nextDay;
            plan.Week = Week(canonical);
            plan.Exercise = exercises == null ? null : exercises.FirstOrDefault(e => e.Week == canonical && e.Day == nextDay);
            plan.Locked = list.Count >= FreeDays && !PackageOpen(member);
            var last = done == null ? null : done.LastOrDefault();
            plan.Easy = (member != null && member.Comfort == "low")
                || (last != null && last.At.Date <= DateTime.Today.AddDays(-2));
            plan.Emphasis = Emphasis(member, canonical);
            var early = StopsEarly(member);
            plan.CueLead = early ? "قبل از فحش و قهر:" : "اگر دعوا پیش آمد:";
            plan.TensionCue = early && canonical == 6 ? null : TensionCue(member == null ? null : member.Tension);
            if (plan.Exercise != null)
            {
                plan.Body = plan.Easy && !string.IsNullOrWhiteSpace(plan.Exercise.Easy)
                    ? plan.Exercise.Easy
                    : !string.IsNullOrWhiteSpace(plan.Exercise.Instruction)
                        ? plan.Exercise.Instruction
                        : plan.Exercise.IfAlone;
            }
            return plan;
        }

        public static CoachScore Score(IList<CoachCheckIn> rows)
        {
            var list = rows ?? new List<CoachCheckIn>();
            var score = new CoachScore
            {
                Days = list.Count,
                Self = Axis(list, "self"),
                Skill = Axis(list, "skill"),
                Bond = BondScore(list)
            };
            var last = list.LastOrDefault();
            if (last == null) score.Line = "با اولین تمرین، این سه نوار تکان می‌خورند.";
            else if (last.Done == "no") score.Line = "انجام ندادن، عقب افتادن نیست. فردا یک تمرین کوتاه‌تر هست.";
            else if (last.Moment == "none") score.Line = "آن اتفاق نیفتاد. آماده کردن جمله همان تمرین امروز بود.";
            else if (last.Moment == "missed") score.Line = "اتفاق افتاد و جمله جا ماند. فردا فقط همان یک جمله را دم دست داشته باشید.";
            else if (last.Hard >= 4) score.Line = "سخت بود و تلاش کردید. برای امروز کافی است.";
            else score.Line = "ثبت شد. اگر فقط جمله را نوشتید، برای امروز کافی است.";
            return score;
        }

        public static string FallbackReply(string done, int hard, string moment)
        {
            if (done == "no") return "انجام ندادن، عقب افتادن نیست. فردا یک جمله کوتاه کافی است.";
            if (moment == "none") return "آن اتفاق نیفتاد. نوشتن یا یک بار آرام گفتن همان جمله برای امروز کافی است.";
            if (moment == "missed") return "اتفاق افتاد و جمله جا ماند. فردا فقط همان یک جمله را دم دست داشته باشید.";
            if (done == "part") return "نصف تمرین هم حرکت است. فردا همان را در یک جمله تکرار کنید.";
            if (hard >= 4) return "سخت بود و انجامش دادید. فردا همان را کوتاه‌تر انجام بدهید.";
            return "امروز یک کار کوچک کردید. فردا همان را یک بار دیگر، آرام‌تر، امتحان کنید.";
        }

        public static bool Crisis(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            var flat = text.Replace("\u200c", "");
            return CrisisWords.Any(word => flat.IndexOf(word, StringComparison.Ordinal) >= 0);
        }

        public static bool UnsafeReply(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return true;
            return UnsafeReplyWords.Any(word => text.IndexOf(word, StringComparison.Ordinal) >= 0);
        }

        public static string GoalText(string goal)
        {
            switch (goal)
            {
                case "tension": return "دعوا آرام‌تر شود";
                case "thanks": return "تشکر مشخص";
                case "close": return "نزدیک‌تر شدن";
                default: return "روشن‌تر حرف زدن";
            }
        }

        /// <summary>The week order follows the history they described. A reading of the other person never chooses the path.</summary>
        public static string ChooseGoal(string stage, string pattern, string history, string control)
        {
            var sharp = history == "both" || history == "harshoff" || pattern == "blow" || pattern == "tone" || control == "pause";
            if (sharp) return "tension";
            if (stage == "return" || history == "quiet" || pattern == "cutoff" || control == "return") return "close";
            return "talk";
        }

        public static CoachPicture Picture(CoachMember member)
        {
            if (member == null || string.IsNullOrEmpty(member.Stage)) return null;
            return new CoachPicture
            {
                Heard = "از حرف شما این را فهمیدم. " + StageText(member.Stage) + " ناراحتی بیشتر " + TimingText(member.Timing)
                    + " پیش می‌آید. " + PatternText(member.Pattern) + " " + HistoryText(member.History)
                    + " این اتفاق " + LoadText(member.Load) + ".",
                Stance = "شما واکنش طرف مقابل را این‌طور می‌بینید: " + LensText(member.Lens)
                    + " این نظر شماست. نمی‌گوییم حق با کیست و کسی را مقصر نمی‌دانیم.",
                Start = "تمرین را از این کار شروع می‌کنیم: " + ControlText(member.Control)
                    + " جلو رفتن را با تمرین خودتان می‌سنجیم، نه با رفتار طرف مقابل."
            };
        }

        private static string StageText(string stage)
        {
            switch (stage)
            {
                case "fresh": return "هنوز دارید هم را می‌شناسید.";
                case "apart": return "با هم هستید، ولی جدا زندگی می‌کنید.";
                case "home": return "زیاد هم را می‌بینید یا با هم زندگی می‌کنید.";
                case "return": return "بعد از یک قهر طولانی، دوباره دارید حرف می‌زنید.";
                default: return "شکل رابطه هنوز روشن نیست.";
            }
        }

        private static string TimingText(string timing)
        {
            switch (timing)
            {
                case "sudden": return "وسط یک حرف عادی";
                case "tired": return "وقتی خسته هستید یا وقت کم است";
                case "message": return "توی پیام یا تلفن";
                case "matter": return "سر یک موضوع همیشگی";
                default: return "هر دفعه در یک موقعیت";
            }
        }

        private static string PatternText(string pattern)
        {
            switch (pattern)
            {
                case "tone": return "حرف عادی زود تند می‌شود.";
                case "loop": return "یک حرف تمام نمی‌شود و دوباره برمی‌گردد.";
                case "cutoff": return "حرف نصفه می‌ماند و بعدش فاصله می‌افتد.";
                case "blow": return "یک چیز کوچک زود گنده می‌شود.";
                default: return "شکل مشکل هنوز یک جور نیست.";
            }
        }

        private static string HistoryText(string history)
        {
            switch (history)
            {
                case "both": return "تا حالا هر دو زود تند شده‌اید.";
                case "split": return "تا حالا یکی توضیح داده و یکی ساکت شده یا حرف را قطع کرده.";
                case "harshoff": return "تا حالا اول حرف تند آمده و بعد قهر.";
                case "quiet": return "تا حالا بیشتر هیچ‌کدام حرف را ادامه نداده‌اید.";
                default: return "شکل واکنش‌ها یک جور نبوده.";
            }
        }

        private static string LensText(string lens)
        {
            switch (lens)
            {
                case "unclear": return "نمی‌فهمید چرا این‌طور جواب می‌دهد.";
                case "pressure": return "فکر می‌کنید خودش هم تحت فشار است.";
                case "cold": return "فکر می‌کنید به حرفتان محل نمی‌گذارد.";
                case "defend": return "فکر می‌کنید حرفتان را حمله می‌بیند و برای همین تندتر می‌شود.";
                default: return "نظرتان هنوز یک جمله مشخص نیست.";
            }
        }

        private static string ControlText(string control)
        {
            switch (control)
            {
                case "pause": return "قبل از حرف تند، یک لحظه صبر کنید.";
                case "return": return "اگر خودتان کنار کشیدید، بگویید: من ساعت … برمی‌گردم.";
                case "owns": return "به جای حرف درباره او، از احساس خودتان بگویید.";
                case "ask": return "به جای حدس زدن، از خودش بپرسید.";
                default: return "یک واکنش آرام‌تر.";
            }
        }

        private static string LoadText(string load)
        {
            switch (load)
            {
                case "sometimes": return "گاهی بوده";
                case "often": return "بیشتر وقت‌ها بوده";
                case "stuck": return "تقریباً هر بار همان موضوع بوده";
                default: return "هنوز یک اندازه ثابت ندارد";
            }
        }

        public static DateTime ExtendDate(CoachMember member)
        {
            var from = member != null && member.PackageUntil.HasValue && member.PackageUntil.Value.Date > DateTime.Today
                ? member.PackageUntil.Value.Date
                : DateTime.Today;
            return from.AddDays(PackageDays);
        }

        private static string Emphasis(CoachMember member, int week)
        {
            if (member == null) return null;
            if (StopsEarly(member) && week == 6)
                return "صدا که کوتاه شد، حرف را ادامه ندهید. بگویید: داره تند می‌شود. من ساعت نه برمی‌گردم.";
            if ((member.History == "both" || member.History == "harshoff" || member.Pattern == "blow") && week == 3)
                return "اگر صدا کوتاه شد، جواب ندهید. اول بپرسید: یعنی امروز تنها بودی؟";
            if ((member.History == "both" || member.History == "harshoff" || member.Pattern == "blow") && week == 6)
                return "صدا که کوتاه شد، همان‌جا بگویید: داره تند می‌شود. من ساعت نه برمی‌گردم.";
            if (member.Timing == "message" && week == 1)
                return "چون بیشتر توی پیام پیش می‌آید، تمرین را روی پیام بگذارید. اگر امروز پیامی نبود، باز هم جمله را برای خودتان آماده کنید.";
            if (member.Pattern == "loop" && week == 4)
                return "چون یک حرف هی برمی‌گردد، این هفته فقط همان یک موضوع را نگه می‌دارید و یک خواهش روشن می‌گویید.";
            if ((member.Pattern == "cutoff" || member.History == "quiet") && week == 6)
                return "چون حرف اغلب نصفه مانده، این هفته اگر خودتان کنار کشیدید بگویید: من ساعت … برمی‌گردم.";
            if (member.Stage == "return" && (week == 7 || week == 2))
                return "چون بعد از قهر دوباره شروع کرده‌اید، این هفته فقط یک کار کوچک برای نزدیک شدن است.";
            if (member.Load == "stuck" && week == 1)
                return "چون این اتفاق تقریباً هر بار تکرار شده، تمرین امروز کوچک است. قرار نیست همان روز همه‌چیز حل شود.";
            if (member.Goal == "tension" && week == 3)
                return "اگر صدا کوتاه شد، جواب ندهید. اول بپرسید: یعنی امروز تنها بودی؟";
            if (member.Goal == "tension" && week == 6)
                return "صدا که کوتاه شد، همان‌جا بگویید: داره تند می‌شود. من ساعت نه برمی‌گردم.";
            if (member.Goal == "thanks" && week == 5)
                return "تشکر مشخص همان چیزی است که برایش آمدید.";
            if (member.Goal == "close" && (week == 7 || week == 2))
                return "این هفته برای این است که دوباره کمی به هم نزدیک شوید.";
            return null;
        }

        /// <summary>Tension is not one habit. Some upsets want silence; others want a clearer explanation.</summary>
        public static string TensionCue(string tension)
        {
            switch (tension)
            {
                case "space":
                    return "اگر حرف زدن اوضاع را بدتر می‌کند، امروز کمی ساکت بمانید. این قهر نیست.";
                case "talk":
                    return "اگر با توضیح آرام‌تر می‌شوید، یک جمله روشن بگویید. لازم نیست همان لحظه همه‌چیز حل شود.";
                case "depends":
                    return "این دعوا را جدا ببینید. اگر حرف زدن بدتر است، ساکت بمانید. اگر می‌خواهید روشن شود، کوتاه توضیح بدهید. اگر به فحش رسید، آن دیگر حرف زدن نیست. قبل از جواب تند صبر کنید.";
                case "harsh":
                    return "پرخاش و فحش، حرف زدن نیست. اگر جمله تند مال خودتان است، قبل از گفتنش صبر کنید. یا ساکت بمانید، یا فقط یک جمله درباره همان موضوع بگویید. اگر جمله تند از طرف مقابل است، عوض کردن او کار امروز نیست. می‌توانید فاصله بگیرید یا بگویید با این لحن ادامه نمی‌دهید.";
                case "harshoff":
                    return "علامت را که دیدید، قبل از فحش بس کنید. صدا که کوتاه شد، جواب که یک کلمه شد، یا همان دعوای همیشگی که باز شد، بگویید: داره تند می‌شود، ساعت … برمی‌گردم. جواب فحش را ندهید و دنبال قهر نروید.";
                default:
                    return null;
            }
        }

        private static int Axis(IList<CoachCheckIn> rows, string axis)
        {
            var mine = rows.Where(r => r.Axis == axis).ToList();
            if (mine.Count == 0) return 0;
            return (int)Math.Round(mine.Average(Blend));
        }

        private static int BondScore(IList<CoachCheckIn> rows)
        {
            if (rows.Count == 0) return 0;
            var own = rows.Where(r => r.Axis == "bond").ToList();
            var closeness = (int)Math.Round(rows.Average(r => ClosePercent(r.Close)));
            if (own.Count == 0) return closeness;
            return (int)Math.Round((own.Average(Blend) + closeness) / 2.0);
        }

        private static double Blend(CoachCheckIn row)
        {
            return DonePercent(row.Done) * 0.6 + ClosePercent(row.Close) * 0.4;
        }

        private static int DonePercent(string done)
        {
            if (done == "yes") return 100;
            if (done == "part") return 50;
            return 0;
        }

        private static int ClosePercent(int close)
        {
            if (close < 1) close = 1;
            if (close > 5) close = 5;
            return (close - 1) * 25;
        }

        private static CoachWeekInfo W(int number, string theme, string goal, string focus, string welcome)
        {
            return new CoachWeekInfo { Number = number, Theme = theme, Goal = goal, Focus = focus, Welcome = welcome };
        }

        /// <summary>The exact words for the write box, shown after «اینجا بنویسید:».</summary>
        public static string WritePrompt(int week, int day)
        {
            string text;
            return Writes.TryGetValue(week + ":" + day, out text) ? text : "جواب همین تمرین";
        }

        private static readonly Dictionary<string, string> Writes = new Dictionary<string, string>
        {
            { "1:1", "به جای «تو هیچ‌وقت گوش نمی‌دهی»: الان خسته‌ام. ده دقیقه دیگر حرف می‌زنیم." },
            { "1:2", "دیروز وسط این جمله‌اش پریدم: … امروز تا آخر گوش می‌دهم." },
            { "1:3", "اگر بود می‌گفتم: چای می‌خواهی؟" },
            { "1:4", "امروز سر کار چه لحظه‌ای بیشتر توی ذهن تو ماند؟" },
            { "1:5", "من الان خسته‌ام." },
            { "1:6", "یک دقیقه صبر می‌کنم. نمی‌خواهم به فحش برسد." },
            { "1:7", "دیشب تا آخر حرفش درباره کار گوش دادم." },
            { "2:1", "گفتم «ولم کن». حس زیرش خستگی بود." },
            { "2:2", "به جای «تو هیچ‌وقت وقت نداری»: من به ده دقیقه حرف آرام نیاز دارم." },
            { "2:3", "قبل از جمله تند، فک من سفت می‌شود." },
            { "2:4", "به جای «تو همیشه همه‌چیز را خراب می‌کنی»: الان ناراحتی من از ده، هفت است." },
            { "2:5", "می‌ترسم باز قهر کنیم و تا شب حرف نزنیم." },
            { "2:6", "به جای «تو همیشه ظرف‌ها را نمی‌شوری»: امروز ماندن ظرف‌ها برای من سخت است." },
            { "2:7", "به جای «حالم بده» گفتم «خسته‌ام»." },
            { "3:1", "یعنی امروز تنها بودی؟" },
            { "3:2", "به جای «پس تقصیر من بود؟»: از نگاه تو، دیر آمدن من یعنی چه؟" },
            { "3:3", "تا جمله‌اش تمام نشود نمی‌گویم «می‌دانم چه می‌خواهی بگویی»." },
            { "3:4", "اول می‌نویسم: فهمیدم منتظر ماندی." },
            { "3:5", "بگذار ببینم درست فهمیدم." },
            { "3:6", "به جای «پس زودتر بخواب»: می‌شنوم که امروز خسته بودی." },
            { "3:7", "دیروز پرسیدم: یعنی خسته بودی؟" },
            { "4:1", "به جای «تو شلخته‌ای»: ظرف‌های دیروز هنوز در سینک است." },
            { "4:2", "وقتی ظرف‌ها در سینک می‌ماند، من خسته می‌شوم و به ده دقیقه کمک نیاز دارم." },
            { "4:3", "به جای «هیچ‌وقت کمک نمی‌کنی»: امشب ظرف‌ها را تو بشور، من سفره را جمع می‌کنم." },
            { "4:4", "ساعت نه، ده دقیقه درباره ظرف‌ها حرف داریم؟" },
            { "4:5", "الان فقط درباره دیر آمدن حرف می‌زنیم." },
            { "4:6", "به جای «تو هیچ‌وقت سلام نمی‌کنی»: من وقتی سلام نمی‌شنوم، جا می‌مانم." },
            { "4:7", "به جای «هیچ‌وقت کمک نمی‌کنی» گفتم: امشب ظرف‌ها با تو." },
            { "5:1", "ممنون که امروز بچه‌ها را از مدرسه آوردی." },
            { "5:2", "برای او تمام کردن گزارش اداره مهم بود." },
            { "5:3", "دیدم برای شام تلاش کردی، حتی اگر برنج ته گرفت." },
            { "5:4", "ممنون که دیشب ظرف‌ها را شستی." },
            { "5:5", "این روزها پیاده‌روی عصر به تو انرژی می‌دهد؟" },
            { "5:6", "ممنون که امروز ناهار را آماده کردی." },
            { "5:7", "ممنون که بچه‌ها را آوردی." },
            { "6:1", "قبل از فحش: صدا کوتاه می‌شود، جواب یک کلمه می‌شود، یا همان دعوای همیشگی باز می‌شود." },
            { "6:2", "داره تند می‌شود. همین‌جا بس کنیم. من ساعت نه برمی‌گردم." },
            { "6:3", "حرف پول را بعد از نیمه‌شب شروع نمی‌کنم." },
            { "6:4", "وسط حرف دیر آمدن، حرف مادر را امروز نمی‌آورم." },
            { "6:5", "با این لحن ادامه نمی‌دهم. بیست دقیقه دیگر خودم برمی‌گردم." },
            { "6:6", "به جای «تو همیشه فلان کار را می‌کنی»: امروز این کار برای من سخت است." },
            { "6:7", "نشانه‌ای که معمولاً بعد از شروع فحش می‌فهمم: صدا کوتاه می‌شود." },
            { "7:1", "دیروز وسط حرفت پریدم. ناراحت شدی. امروز تا آخر گوش می‌دهم." },
            { "7:2", "به جای «همیشه همین را می‌گویی»: شنیدم." },
            { "7:3", "امشب من ظرف‌ها را می‌شورم." },
            { "7:4", "ده دقیقه چای، بدون حرف از پول." },
            { "7:5", "این هفته کدام حرف من تو را کمی آرام‌تر کرد؟" },
            { "7:6", "دیشب وسط حرفت پریدم. ببخشید." },
            { "7:7", "امروز اول سلام کردم." },
            { "8:1", "قبل از جواب سه نفس. به جای «تو همیشه»، می‌گویم امروز این کار برای من سخت است." },
            { "8:2", "به جای ده دقیقه گوش دادن: تا آخر یک جمله گوش می‌دهم." },
            { "8:3", "یعنی خسته بودی؟" },
            { "8:4", "ممنون که صبح قهوه ریختی." },
            { "8:5", "داره تند می‌شود. همین‌جا بس کنیم. من ساعت نه برمی‌گردم." },
            { "8:6", "من وسط حرفش می‌پرم و می‌گویم تو همیشه دیر می‌آیی." },
            { "8:7", "این هفته یک بار قبل از فحش گفتم: داره تند می‌شود." }
        };

        private static CoachExercise D(int week, int day, string axis, bool pair, string title, string instruction, string golden, string alone, string easy)
        {
            return new CoachExercise
            {
                Week = week,
                Day = day,
                Axis = axis,
                Pair = pair,
                Title = title,
                Instruction = instruction,
                GoldenRule = golden,
                IfAlone = alone,
                Easy = easy
            };
        }

        private static IEnumerable<CoachExercise> Week1()
        {
            const int n = 1;
            yield return D(n, 1, "self", false, "قبل از جواب تند، سه نفس بکشید",
                "وقتی می‌خواهید بگویید «تو هیچ‌وقت گوش نمی‌دهی»، اول سه نفس بکشید. بعد اگر هنوز لازم بود بگویید: «الان خسته‌ام. ده دقیقه دیگر حرف می‌زنیم.» اگر امروز بحثی نیست، همین جمله را اینجا بنویسید.",
                "به جای «تو هیچ‌وقت گوش نمی‌دهی» بگویید: الان خسته‌ام. ده دقیقه دیگر حرف می‌زنیم.",
                "اینجا بنویسید: الان خسته‌ام. ده دقیقه دیگر حرف می‌زنیم.",
                "اینجا بنویسید: الان خسته‌ام. ده دقیقه دیگر حرف می‌زنیم.");
            yield return D(n, 2, "self", true, "وسط حرفش نپرید",
                "اگر او می‌گوید «امروز خسته بودم»، وسطش نگویید «نه، تو تنبلی». بگذارید جمله‌اش تمام شود. اگر امروز حرفی نبود، یک جمله دیروز را اینجا بنویسید که وسطش پریدید.",
                "به جای «نه، تو تنبلی» صبر کنید تا جمله‌اش تمام شود.",
                "اینجا بنویسید: دیروز وسط این جمله‌اش پریدم.",
                "یک جمله را تا آخر گوش بدهید.");
            yield return D(n, 3, "self", true, "ده دقیقه گوشی نباشد",
                "ده دقیقه گوشی را بگذارید آن طرف اتاق. لازم نیست حرف مهمی بزنید. می‌توانید بگویید: «چای می‌خواهی؟» اگر با هم نیستید، همین جمله را اینجا بنویسید.",
                "وسط حرف، نگاه کردن به گوشی بحث را تند می‌کند. ده دقیقه گوشی آن طرف باشد.",
                "اینجا بنویسید: اگر بود می‌گفتم چای می‌خواهی؟",
                "سه دقیقه گوشی را آن طرف بگذارید.");
            yield return D(n, 4, "self", true, "به جای «خوبی؟» بپرسید امروز چه ماند",
                "به جای «خوبی؟» که معمولاً جوابش «هیچی» است، بپرسید: «امروز سر کار چه لحظه‌ای بیشتر توی ذهن تو ماند؟» اگر امروز نمی‌بینیدش، همین سؤال را اینجا بنویسید.",
                "«خوبی؟» اغلب جواب «هیچی» می‌گیرد. بپرسید: امروز چه لحظه‌ای بیشتر توی ذهن تو ماند؟",
                "اینجا بنویسید: امروز سر کار چه لحظه‌ای بیشتر توی ذهن تو ماند؟",
                "فقط همین سؤال را بپرسید.");
            yield return D(n, 5, "self", false, "اول بگویید: من الان خسته‌ام",
                "قبل از شروع حرف بگویید: «من الان خسته‌ام.» یا «من الان عجله دارم.» اگر این را نگویید، او از اخم شما فکر می‌کند دعوا دارید. اگر حرفی پیش نیامد، همین را اینجا بنویسید.",
                "اگر نگویید «من الان خسته‌ام»، او از اخم شما فکر می‌کند عصبانی‌اید.",
                "اینجا بنویسید: من الان خسته‌ام.",
                "اینجا بنویسید: من الان خسته‌ام.");
            yield return D(n, 6, "self", true, "قبل از فحش بگویید: یک دقیقه صبر می‌کنم",
                "اگر صدا دارد بالا می‌رود، همان لحظه بگویید: «یک دقیقه صبر می‌کنم. نمی‌خواهم به فحش برسد.» اگر پیام می‌نویسید، «تو همیشه دیر می‌آیی» را یک دقیقه نفرستید.",
                "این را قبل از فحش بگویید: یک دقیقه صبر می‌کنم. نمی‌خواهم به فحش برسد.",
                "اینجا بنویسید: یک دقیقه صبر می‌کنم. نمی‌خواهم به فحش برسد.",
                "پیام تند را یک دقیقه نفرستید.");
            yield return D(n, 7, "self", false, "یک بار که تا آخر گوش دادید را بنویسید",
                "یک لحظه این هفته را اینجا بنویسید که تا آخر حرفش گوش دادید. مثلاً: «دیشب تا آخر حرفش درباره کار گوش دادم و وسطش نگفتم راه‌حل.»",
                "یک مثال واقعی بنویسید، مثل دیشب و حرف کار. ننویسید «همیشه گوش می‌دهم».",
                "اینجا بنویسید: دیشب تا آخر حرفش درباره کار گوش دادم.",
                "یک مثال از همین هفته بنویسید.");
        }

        private static IEnumerable<CoachExercise> Week2()
        {
            const int n = 2;
            yield return D(n, 1, "self", false, "«ولم کن» یعنی خسته‌ام",
                "اگر گفتید «ولم کن»، زیرش اغلب خستگی است، نه اینکه طرف مقابل را نمی‌خواهید. اینجا بنویسید: گفتم «ولم کن». حس زیرش خستگی بود.",
                "«ولم کن» گاهی یعنی خسته‌ام، نه اینکه تو را نمی‌خواهم.",
                "اینجا بنویسید: گفتم «ولم کن». حس زیرش خستگی بود.",
                "یک حس را بنویسید: خستگی.");
            yield return D(n, 2, "self", true, "به جای گلایه بگویید: ده دقیقه حرف می‌خواهم",
                "به جای «تو هیچ‌وقت وقت نداری»، بگویید: «من به ده دقیقه حرف آرام نیاز دارم. ساعت نه خوب است؟» اگر امروز نمی‌گویید، همین را اینجا بنویسید.",
                "«تو هیچ‌وقت وقت نداری» دعوا می‌سازد. بگویید: ده دقیقه حرف آرام می‌خواهم.",
                "اینجا بنویسید: من به ده دقیقه حرف آرام نیاز دارم.",
                "یک جمله: ده دقیقه حرف آرام می‌خواهم.");
            yield return D(n, 3, "self", false, "قبل از فحش، فک‌تان سفت می‌شود",
                "قبل از فحش، بدن خبر می‌دهد. مثلاً فک سفت می‌شود یا شانه بالا می‌رود. جای بدن خودتان را اینجا بنویسید. وقتی همان را دیدید، بگویید: داره تند می‌شود.",
                "وقتی فک‌تان سفت شد، هنوز وقت گفتن «داره تند می‌شود» هست.",
                "اینجا بنویسید: قبل از جمله تند، فک من سفت می‌شود.",
                "یک جای بدن را بنویسید.");
            yield return D(n, 4, "self", false, "بگویید ناراحتی‌تان چند از ده است",
                "به جای «تو همیشه همه‌چیز را خراب می‌کنی»، بگویید: «الان ناراحتی من از ده، هفت است.» عدد را اینجا بنویسید.",
                "«هفت از ده» روشن‌تر از «تو همیشه همه‌چیز را خراب می‌کنی» است.",
                "اینجا بنویسید: الان ناراحتی من از ده، هفت است.",
                "فقط عدد را بنویسید.");
            yield return D(n, 5, "self", true, "بگویید: می‌ترسم باز قهر کنیم",
                "به جای «تو عمداً رابطه را خراب می‌کنی»، بگویید: «اگر این بحث بدتر شود، ترس من این است که باز قهر کنیم و تا شب حرف نزنیم.»",
                "بگویید: می‌ترسم باز قهر کنیم. نگویید: تو عمداً رابطه را خراب می‌کنی.",
                "اینجا بنویسید: می‌ترسم باز قهر کنیم و تا شب حرف نزنیم.",
                "جمله را از «ترس من این است» شروع کنید.");
            yield return D(n, 6, "self", true, "نگویید «تو همیشه»؛ بگویید امروز",
                "به جای «تو همیشه ظرف‌ها را نمی‌شوری»، بگویید: «امروز ماندن ظرف‌ها برای من سخت است.» جمله خودتان را هم همین شکلی اینجا بنویسید.",
                "«تو همیشه ظرف‌ها را نمی‌شوری» همه گذشته را وسط می‌کشد. بگویید: امروز ماندن ظرف‌ها برای من سخت است.",
                "اینجا بنویسید: امروز ماندن ظرف‌ها برای من سخت است.",
                "یک جمله با «امروز» بنویسید.");
            yield return D(n, 7, "self", false, "به جای «حالم بده» بگویید «خسته‌ام»",
                "این هفته یک حس را دقیق‌تر گفتید. مثلاً به جای «حالم بده» گفتید «خسته‌ام». همان را اینجا بنویسید.",
                "«خسته‌ام» از «حالم بده» روشن‌تر است.",
                "اینجا بنویسید: به جای «حالم بده» گفتم «خسته‌ام».",
                "یک حس را بنویسید.");
        }

        private static IEnumerable<CoachExercise> Week3()
        {
            const int n = 3;
            yield return D(n, 1, "skill", true, "قبل از جواب بپرسید",
                "اگر او می‌گوید «امروز تنها بودم»، قبل از جواب بپرسید: «یعنی امروز تنها بودی؟» لازم نیست بگویید حق با اوست. اگر امروز حرفی نبود، همین جمله را اینجا بنویسید.",
                "قبل از جواب بگویید: یعنی امروز تنها بودی؟",
                "اینجا بنویسید: یعنی امروز تنها بودی؟",
                "فقط بگویید: یعنی امروز تنها بودی؟");
            yield return D(n, 2, "skill", true, "به جای «تقصیر من بود؟» بپرسید یعنی چه",
                "به جای «پس تقصیر من بود؟» بپرسید: «از نگاه تو، دیر آمدن من یعنی چه؟» جواب را از قبل آماده نکنید.",
                "«پس تقصیر من بود؟» برای برنده شدن است. بپرسید: از نگاه تو این یعنی چه؟",
                "اینجا بنویسید: از نگاه تو، دیر آمدن من یعنی چه؟",
                "یک سؤال کوتاه بنویسید.");
            yield return D(n, 3, "skill", true, "بگذارید جمله‌اش تمام شود",
                "اگر او می‌گوید «منظورم این بود که…»، تا تمام نشود نگویید «می‌دانم چه می‌خواهی بگویی». همان پریدن وسط جمله، صدا را بالا می‌برد.",
                "«می‌دانم چه می‌خواهی بگویی» وسط جمله، صدا را بالا می‌برد.",
                "اینجا بنویسید: تا جمله‌اش تمام نشود این را نمی‌گویم.",
                "در یک حرف یک دقیقه‌ای قطع نکنید.");
            yield return D(n, 4, "skill", true, "اول بنویسید: فهمیدم منتظر ماندی",
                "اگر پیام آمد «باز دیر کردی»، اول بنویسید: «فهمیدم منتظر ماندی.» دلیل «ترافیک بود» را همان لحظه نفرستید. اگر لازم شد، بعداً بگویید.",
                "اول بنویسید «فهمیدم منتظر ماندی»، بعد اگر لازم بود دلیل را بگویید.",
                "اینجا بنویسید: فهمیدم منتظر ماندی.",
                "یک خط، بدون دلیل و دفاع.");
            yield return D(n, 5, "skill", true, "بگویید: بگذار ببینم درست فهمیدم",
                "وسط حرف فقط این را بگویید: «بگذار ببینم درست فهمیدم.» بعد ساکت بمانید تا او اگر لازم بود جمله‌اش را اصلاح کند.",
                "«بگذار ببینم درست فهمیدم» جنگ نیست. بعدش ساکت بمانید.",
                "اینجا بنویسید: بگذار ببینم درست فهمیدم.",
                "فقط همین جمله را بگویید.");
            yield return D(n, 6, "skill", true, "به جای «زودتر بخواب» بگویید: خسته بودی",
                "اگر گفت «امروز خسته بودم»، نگویید «پس زودتر بخواب». بگویید: «می‌شنوم که امروز خسته بودی.»",
                "«پس زودتر بخواب» راه‌حل است. به جایش: می‌شنوم که امروز خسته بودی.",
                "اینجا بنویسید: می‌شنوم که امروز خسته بودی.",
                "یک جمله، بدون پیشنهاد.");
            yield return D(n, 7, "skill", false, "قبل از جواب پرسیدید: یعنی خسته بودی؟",
                "اگر دیروز این را پرسیدید، بنویسید: دیروز قبل از جواب پرسیدم: یعنی خسته بودی؟ اگر هنوز نپرسیدید، بنویسید: فردا سر شام، قبل از جواب می‌پرسم: یعنی خسته بودی؟",
                "اگر دیروز نپرسیدید، بنویسید: فردا سر شام می‌پرسم: یعنی خسته بودی؟",
                "اینجا بنویسید: دیروز پرسیدم: یعنی خسته بودی؟",
                "بنویسید: فردا سر شام می‌پرسم: یعنی خسته بودی؟");
        }

        private static IEnumerable<CoachExercise> Week4()
        {
            const int n = 4;
            yield return D(n, 1, "skill", true, "به جای «تو شلخته‌ای» بگویید ظرف‌ها در سینک است",
                "به جای «تو شلخته‌ای»، بگویید: «ظرف‌های دیروز هنوز در سینک است.» برچسب شخصیتی نزنید. همین جمله را اینجا بنویسید.",
                "«تو شلخته‌ای» برچسب است. «ظرف‌ها در سینک است» یک چیز دیدنی است.",
                "اینجا بنویسید: ظرف‌های دیروز هنوز در سینک است.",
                "یک چیز دیدنی را بنویسید.");
            yield return D(n, 2, "skill", true, "بگویید خسته می‌شوم و ده دقیقه کمک می‌خواهم",
                "بگویید: «وقتی ظرف‌ها در سینک می‌ماند، من خسته می‌شوم و به ده دقیقه کمک نیاز دارم.» نگویید «تو بی‌مسئولیتی».",
                "خسته شدن مال شماست. «تو بی‌مسئولیتی» برچسب اوست.",
                "اینجا بنویسید: من خسته می‌شوم و به ده دقیقه کمک نیاز دارم.",
                "فقط حس، یا فقط نیاز را بنویسید.");
            yield return D(n, 3, "skill", true, "بگویید: امشب ظرف‌ها را تو بشور",
                "به جای «هیچ‌وقت کمک نمی‌کنی»، بگویید: «امشب ظرف‌ها را تو بشور، من سفره را جمع می‌کنم.»",
                "«امشب ظرف‌ها را تو بشور» یک کار مشخص است. «هیچ‌وقت کمک نمی‌کنی» گلایه است.",
                "اینجا بنویسید: امشب ظرف‌ها را تو بشور، من سفره را جمع می‌کنم.",
                "یک کار کوچک را نام ببرید.");
            yield return D(n, 4, "skill", true, "بپرسید: ساعت نه ده دقیقه حرف داریم؟",
                "به جای شروع ناگهانی «باید حرف بزنیم»، بگویید: «ساعت نه، ده دقیقه درباره ظرف‌ها حرف داریم؟»",
                "«باید حرف بزنیم» غافلگیر می‌کند. بپرسید: ساعت نه ده دقیقه وقت داری؟",
                "اینجا بنویسید: ساعت نه، ده دقیقه درباره ظرف‌ها حرف داریم؟",
                "فقط ساعت را بپرسید.");
            yield return D(n, 5, "skill", true, "وسط حرف، موضوع دومی را پیش نکشید",
                "اگر حرف درباره دیر آمدن است، پول هفته پیش را وسط نکشید. بگویید: «الان فقط درباره دیر آمدن حرف می‌زنیم.»",
                "آوردن «پول هفته پیش» وسط حرف دیر آمدن، دعوا را بزرگ می‌کند.",
                "اینجا بنویسید: الان فقط درباره دیر آمدن حرف می‌زنیم.",
                "موضوع را در یک خط بنویسید.");
            yield return D(n, 6, "skill", false, "به جای «تو سلام نمی‌کنی» بگویید من جا می‌مانم",
                "به جای «تو هیچ‌وقت سلام نمی‌کنی»، بگویید: «من وقتی سلام نمی‌شنوم، جا می‌مانم.»",
                "«تو هیچ‌وقت سلام نمی‌کنی» حمله است. «من جا می‌مانم» حرف از خودتان است.",
                "اینجا بنویسید: من وقتی سلام نمی‌شنوم، جا می‌مانم.",
                "یک جمله با «من» بنویسید.");
            yield return D(n, 7, "skill", false, "یک خواهش این هفته را بنویسید",
                "یک خواهش این هفته را اینجا بنویسید. مثلاً: «به جای هیچ‌وقت کمک نمی‌کنی گفتم امشب ظرف‌ها با تو.» اگر هنوز سخت بود، همان را بنویسید.",
                "اگر هنوز سخت است، بنویسید: هنوز گفتن «امشب ظرف‌ها با تو» برایم سخت است.",
                "اینجا بنویسید: به جای گلایه گفتم امشب ظرف‌ها با تو.",
                "یک خط بنویسید.");
        }

        private static IEnumerable<CoachExercise> Week5()
        {
            const int n = 5;
            yield return D(n, 1, "bond", true, "بگویید: ممنون که بچه‌ها را آوردی",
                "به جای «همه چیز خوبه»، بگویید: «ممنون که امروز بچه‌ها را از مدرسه آوردی.» کار را نام ببرید. اگر امروز نمی‌گویید، همین را اینجا بنویسید.",
                "«همه چیز خوبه» مبهم است. «ممنون که بچه‌ها را آوردی» مشخص است.",
                "اینجا بنویسید: ممنون که امروز بچه‌ها را از مدرسه آوردی.",
                "یک کار خیلی کوچک را نام ببرید.");
            yield return D(n, 2, "bond", true, "بنویسید چه چیزی برای او مهم بود",
                "مثلاً این هفته برای او تمام کردن گزارش اداره مهم بود، حتی اگر برای شما مهم نباشد. اینجا بنویسید. بعد می‌توانید بپرسید درست است یا نه.",
                "نوشتن «گزارش اداره برای او مهم بود» یعنی قبول کردن حرف او نیست.",
                "اینجا بنویسید: برای او تمام کردن گزارش اداره مهم بود.",
                "یک حدس کوتاه بنویسید.");
            yield return D(n, 3, "bond", true, "بگویید: دیدم برای شام تلاش کردی",
                "بگویید: «دیدم برای شام تلاش کردی، حتی اگر برنج ته گرفت.» نتیجه کامل لازم نیست.",
                "«دیدم تلاش کردی» از «باز خراب شد» آرام‌تر است.",
                "اینجا بنویسید: دیدم برای شام تلاش کردی، حتی اگر برنج ته گرفت.",
                "یک جمله بنویسید.");
            yield return D(n, 4, "bond", true, "بنویسید: ممنون که ظرف‌ها را شستی",
                "یک خط بنویسید: «ممنون که دیشب ظرف‌ها را شستی.» فرستادنش به او اختیاری است.",
                "یک کار مشخص بنویسید، مثل شستن ظرف‌ها، نه «مرسی از همه چیز».",
                "اینجا بنویسید: ممنون که دیشب ظرف‌ها را شستی.",
                "چهار کلمه کافی است.");
            yield return D(n, 5, "bond", true, "بپرسید: پیاده‌روی عصر به تو انرژی می‌دهد؟",
                "بپرسید: «این روزها پیاده‌روی عصر به تو انرژی می‌دهد؟» اگر جواب داد، وسطش نپرید.",
                "یک مثال بپرسید، مثل پیاده‌روی. نگویید فقط «چه خبر؟».",
                "اینجا بنویسید: این روزها پیاده‌روی عصر به تو انرژی می‌دهد؟",
                "سؤال را بپرسید و جواب را قطع نکنید.");
            yield return D(n, 6, "bond", true, "تشکر را با «ولی» خراب نکنید",
                "اگر سر پول ناراحتید، تشکر را با «ولی» خراب نکنید. بگویید: «ممنون که امروز ناهار را آماده کردی.» پول را در این جمله نیاورید.",
                "«ممنون، ولی باز پول را نگفتی» تشکر نیست.",
                "اینجا بنویسید: ممنون که امروز ناهار را آماده کردی.",
                "یک نکته، بدون «ولی».");
            yield return D(n, 7, "bond", false, "کدام تشکر این هفته مشخص بود؟",
                "کدام تشکر این هفته مشخص بود؟ مثلاً: «ممنون که بچه‌ها را آوردی.» همان را اینجا بنویسید.",
                "جمله مشخص بنویسید. «مرسی از همه چیز» کافی نیست.",
                "اینجا بنویسید: ممنون که بچه‌ها را آوردی.",
                "یک خط بنویسید.");
        }

        private static IEnumerable<CoachExercise> Week6()
        {
            const int n = 6;
            yield return D(n, 1, "skill", false, "قبل از فحش این سه علامت را بنویسید",
                "فحش معمولاً یک‌دفعه شروع نمی‌شود. قبلش صدا کوتاه می‌شود، جواب یک کلمه می‌شود، یا همان دعوای همیشگی باز می‌شود. امروز آن سه علامت را بنویسید. مال خودتان باشد یا مال طرف مقابل.",
                "این سه علامت را بنویسید تا یادتان بماند. سر دعوا، همان لحظه که یکی را دیدید و هنوز فحش شروع نشده، حرف را قطع کنید و بگویید خودتان کی برمی‌گردید: من ساعت … برمی‌گردم.",
                "سه علامت را بنویسید. اگر امروز دعوایی نبود، از دفعه قبل یادتان باشد.",
                "فقط یک علامت را بنویسید که معمولاً قبل از فحش می‌آید.");
            yield return D(n, 2, "skill", false, "قبل از فحش بگویید: داره تند می‌شود",
                "این جمله را یک بار بلند بگویید و دم دست بگذارید: «داره تند می‌شود. همین‌جا بس کنیم. ساعت … برمی‌گردم.» ساعت را با یک وقت واقعی عوض کنید. این جمله مال قبل از فحش است.",
                "جملهٔ «داره تند می‌شود. همین‌جا بس کنیم» را قبل از فحش بگویید. اگر فحش شروع شده باشد، گفتنش دیگر جلوی قهر را نمی‌گیرد.",
                "بنویسید و یک بار بلند بگویید: داره تند می‌شود. همین‌جا بس کنیم. ساعت … برمی‌گردم.",
                "بلند بگویید: داره تند می‌شود. همین‌جا بس کنیم. ساعت … برمی‌گردم.");
            yield return D(n, 3, "skill", false, "حرف پول را نیمه‌شب شروع نکنید",
                "حرفی که معمولاً به فحش و قهر می‌رسد، مثل پول، را وقتی خسته‌اید یا وسط پیام باز نکنید. اینجا بنویسید: «حرف پول را بعد از نیمه‌شب شروع نمی‌کنم. فردا ساعت ده می‌گویم.»",
                "حرف پول را ساعت یازده شب باز نکنید. بگویید: فردا ساعت ده حرف می‌زنیم.",
                "اینجا بنویسید: حرف پول را بعد از نیمه‌شب شروع نمی‌کنم.",
                "بنویسید این حرف را چه ساعتی شروع نمی‌کنید.");
            yield return D(n, 4, "skill", false, "موضوع دومی را وسط دعوا پیش نکشید",
                "اگر درباره دیر آمدن حرف می‌زنید، نگویید «تازه مادر تو هم همیشه دخالت می‌کند». آن گلایه قدیمی را اینجا بنویسید و جلویش بنویسید: امروز نه.",
                "آوردن «مادر تو» وسط حرف دیر آمدن، دعوا را به فحش نزدیک می‌کند.",
                "اینجا بنویسید: وسط حرف دیر آمدن، حرف مادر را امروز نمی‌آورم.",
                "اسم آن گلایه قدیمی را بنویسید.");
            yield return D(n, 5, "skill", true, "فحش را با فحش جواب ندهید",
                "اگر او گفت «تو هیچی نمی‌فهمی»، جواب ندهید «خودت هیچی نمی‌فهمی». از چت یا اتاق بیرون بیایید و بگویید: «با این لحن ادامه نمی‌دهم. بیست دقیقه دیگر خودم برمی‌گردم.»",
                "جواب «خودت هیچی نمی‌فهمی» معمولاً به قهر می‌رسد. بگویید خودتان کی برمی‌گردید.",
                "اینجا بنویسید: با این لحن ادامه نمی‌دهم. بیست دقیقه دیگر خودم برمی‌گردم.",
                "ساعت برگشت خودتان را بنویسید.");
            yield return D(n, 6, "skill", false, "نگویید: تو همیشه فلان کار را می‌کنی",
                "اگر بگویید «تو همیشه فلان کار را می‌کنی»، طرف مقابل شروع می‌کند به دفاع و بحث زود به فحش می‌رسد. یکی از جمله‌های خودتان را که این شکلی است اینجا بنویسید، و جایش بنویسید: «امروز این کار برای من سخت است.» اگر او گفت «تو همیشه فلان کار را می‌کنی»، جواب ندهید. بگویید: «داره تند می‌شود. همین‌جا بس کنیم. من ساعت … برمی‌گردم.»",
                "امروز نگویید «تو همیشه فلان کار را می‌کنی». به جایش بگویید: امروز این کار برای من سخت است.",
                "جمله قدیمی و جمله تازه را اینجا بنویسید.",
                "اینجا بنویسید: امروز این کار برای من سخت است.");
            yield return D(n, 7, "skill", false, "کدام علامت را بعد از فحش می‌فهمید؟",
                "قبل از فحش معمولاً یکی از این‌ها می‌آید: صدا کوتاه می‌شود، جواب یک کلمه می‌شود، یا همان دعوای همیشگی باز می‌شود. کدام را معمولاً وقتی می‌فهمید که فحش دیگر شروع شده؟ همان یکی را اینجا بنویسید. فردا همان را زودتر ببینید و بگویید: داره تند می‌شود. همین‌جا بس کنیم. من ساعت … برمی‌گردم.",
                "اگر این نشانه را بعد از فحش بفهمید، برای آن دعوا دیر است. فردا همان یکی را قبل از فحش ببینید.",
                "همان یک نشانه را اینجا بنویسید.",
                "اینجا بنویسید: نشانه‌ای که دیر می‌فهمم این است که …");
        }

        private static IEnumerable<CoachExercise> Week7()
        {
            const int n = 7;
            yield return D(n, 1, "bond", true, "بگویید: وسط حرفت پریدم. تا آخر گوش می‌دهم",
                "اگر عذر لازم است، این شکلی بگویید: «دیروز وسط حرفت پریدم. ناراحت شدی. امروز تا آخر گوش می‌دهم.» «ولی تو هم تند شدی» را به این جمله اضافه نکنید.",
                "«ولی تو هم تند شدی» عذر را پس می‌گیرد.",
                "اینجا بنویسید: دیروز وسط حرفت پریدم. امروز تا آخر گوش می‌دهم.",
                "فقط کار خودتان را نام ببرید: وسط حرفت پریدم.");
            yield return D(n, 2, "bond", true, "وسط عذر نگویید: همیشه همین را می‌گویی",
                "اگر گفت «ببخشید که دیر آمدم»، همان لحظه نگویید «همیشه همین را می‌گویی». بگویید: «شنیدم.»",
                "«همیشه همین را می‌گویی» وسط عذر، دعوای تازه باز می‌کند.",
                "اینجا بنویسید: شنیدم.",
                "بگویید: شنیدم.");
            yield return D(n, 3, "bond", false, "یک کار خودتان: امشب ظرف‌ها با من",
                "یک کار خودتان را انتخاب کنید. مثلاً: «امشب من ظرف‌ها را می‌شورم.» این تنبیه خودتان نیست و قرار نیست او را عوض کند.",
                "«امشب ظرف‌ها با من» یک کار است. «باید عوض شوی» کنترل اوست.",
                "اینجا بنویسید: امشب من ظرف‌ها را می‌شورم.",
                "یک کار ده دقیقه‌ای بنویسید.");
            yield return D(n, 4, "bond", true, "ده دقیقه چای، بدون حرف از پول",
                "ده دقیقه بدون بحث کنار هم چای بنوشید. نگویید «بیا مشکل پول را حل کنیم». اگر ممکن نیست، اینجا بنویسید: «ده دقیقه چای، بدون حرف از پول.»",
                "چای ده دقیقه‌ای قرار صلح‌نامه نیست. فقط کنار هم بودن است.",
                "اینجا بنویسید: ده دقیقه چای، بدون حرف از پول.",
                "ده دقیقه، یا یک چای.");
            yield return D(n, 5, "bond", true, "بپرسید کدام حرف من تو را آرام‌تر کرد",
                "بپرسید: «این هفته کدام حرف من تو را کمی آرام‌تر کرد؟» اگر گفت «نمی‌خواهم بگویم»، دوباره نپرسید.",
                "یک بار بپرسید. اگر گفت نمی‌خواهم بگویم، اصرار نکنید.",
                "اینجا بنویسید: این هفته کدام حرف من تو را کمی آرام‌تر کرد؟",
                "فقط سؤال را بپرسید.");
            yield return D(n, 6, "bond", true, "بگویید: دیشب وسط حرفت پریدم. ببخشید",
                "اگر عذر دیشب مانده، کوتاه بگویید: «دیشب وسط حرفت پریدم. ببخشید.» تاریخچه دعوا را باز نکنید.",
                "«ببخشید که وسط حرفت پریدم» کافی است. نگویید بعدش «چون تو هم…».",
                "اینجا بنویسید: دیشب وسط حرفت پریدم. ببخشید.",
                "یک جمله بنویسید.");
            yield return D(n, 7, "bond", false, "یک کاری که خودتان شروع کردید را بنویسید",
                "یک کار را که خودتان شروع کردید اینجا بنویسید. مثلاً: «امروز اول سلام کردم.»",
                "«امروز اول سلام کردم» کافی است. لازم نیست همه دعوا حل شده باشد.",
                "اینجا بنویسید: امروز اول سلام کردم.",
                "یک خط بنویسید.");
        }

        private static IEnumerable<CoachExercise> Week8()
        {
            const int n = 8;
            yield return D(n, 1, "self", false, "دو کاری که می‌ماند را بنویسید",
                "دو کار را که می‌خواهید بماند اینجا بنویسید. مثلاً: «قبل از جواب سه نفس» و «به جای تو همیشه فلان کار را می‌کنی، می‌گویم امروز این کار برای من سخت است.»",
                "دو کار مشخص بماند. فهرست بلند فراموش می‌شود.",
                "اینجا بنویسید: سه نفس قبل از جواب. جمله امروز به جای تو همیشه.",
                "فقط دو مورد بنویسید.");
            yield return D(n, 2, "self", false, "عادت را کوچک کنید: تا آخر یک جمله",
                "یکی را کوچک کنید تا روز شلوغ هم جا شود. مثلاً «ده دقیقه گوش دادن» بشود «تا آخر یک جمله گوش می‌دهم».",
                "«تا آخر یک جمله» در روز شلوغ جا می‌شود. «یک ساعت حرف عمیق» اغلب نمی‌شود.",
                "اینجا بنویسید: تا آخر یک جمله گوش می‌دهم.",
                "یک کار یک دقیقه‌ای بنویسید.");
            yield return D(n, 3, "skill", true, "یک بار دیگر بپرسید",
                "یک بار دیگر، قبل از جواب، بپرسید: «یعنی خسته بودی؟»",
                "همان سؤال را یک بار دیگر بپرسید: یعنی خسته بودی؟",
                "اینجا بنویسید: یعنی خسته بودی؟",
                "فقط بگویید: یعنی خسته بودی؟");
            yield return D(n, 4, "bond", true, "یک تشکر تازه: ممنون که قهوه ریختی",
                "یک تشکر تازه بگویید، غیر از «بچه‌ها را آوردی». مثلاً: «ممنون که صبح قهوه ریختی.»",
                "یک کار تازه را نام ببرید. تشکر قبلی را تکرار نکنید.",
                "اینجا بنویسید: ممنون که صبح قهوه ریختی.",
                "یک کار را نام ببرید.");
            yield return D(n, 5, "skill", true, "قبل از فحش بگویید: من ساعت نه برمی‌گردم",
                "یک بار آرام بگویید: «داره تند می‌شود. همین‌جا بس کنیم. من ساعت نه برمی‌گردم.» ساعت را با وقت خودتان عوض کنید. این جمله مال قبل از فحش است.",
                "این جمله را قبل از فحش بگویید، نه بعد از آن.",
                "اینجا بنویسید: داره تند می‌شود. همین‌جا بس کنیم. من ساعت نه برمی‌گردم.",
                "همان جمله را بلند بگویید.");
            yield return D(n, 6, "self", false, "فقط کار خودتان را بنویسید",
                "فقط کار خودتان را اینجا بنویسید. مثلاً: «من وسط حرفش می‌پرم و می‌گویم تو همیشه دیر می‌آیی.» ننویسید «او فحش می‌دهد».",
                "«من وسط حرف می‌پرم» سهم شماست. «او فحش می‌دهد» سهم اوست و اینجا نمی‌آید.",
                "اینجا بنویسید: من وسط حرفش می‌پرم و می‌گویم تو همیشه دیر می‌آیی.",
                "سه کلمه درباره کار خودتان.");
            yield return D(n, 7, "bond", false, "یک بار که قبل از فحش ایستادید را بنویسید",
                "یک چیز مشخص بنویسید. مثلاً: «این هفته یک بار قبل از فحش گفتم داره تند می‌شود.» خودتان را با او مقایسه نکنید.",
                "یک مثال بنویسید. ننویسید «از او بهتر شدم».",
                "اینجا بنویسید: قبل از فحش گفتم داره تند می‌شود.",
                "یک چیز کافی است.");
        }
    }
}
