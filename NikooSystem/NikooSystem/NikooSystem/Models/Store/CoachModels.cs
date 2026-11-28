using System;

namespace NikooSystem.Models.Store
{
    /// <summary>One day of the shared 8-week core. The axis stays fixed so progress stays measurable; the host may edit the wording.</summary>
    public class CoachExercise : IStoreEntity
    {
        public int Id { get; set; }
        public int Week { get; set; }
        public int Day { get; set; }
        /// <summary>self, skill, or bond.</summary>
        public string Axis { get; set; }
        public bool Pair { get; set; }
        public string Title { get; set; }
        public string Instruction { get; set; }
        public string GoldenRule { get; set; }
        public string IfAlone { get; set; }
        public string Easy { get; set; }
    }

    /// <summary>The member's own path. Notes and check-ins are not a report on their partner.</summary>
    public class CoachMember : IStoreEntity
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        /// <summary>pending, clear, or stopped.</summary>
        public string Safety { get; set; } = "pending";
        /// <summary>talk, tension, thanks, or close.</summary>
        public string Goal { get; set; }
        /// <summary>talk, space, depends, harsh, or harshoff. Harshoff is insult first, then a cold cutoff.</summary>
        public string Tension { get; set; }
        /// <summary>low, mid, or high.</summary>
        public string Comfort { get; set; }
        /// <summary>solo or pair. Sharing with a partner stays optional.</summary>
        public string Practice { get; set; }
        /// <summary>fresh, apart, home, or return. Where the relationship is, not a grade.</summary>
        public string Stage { get; set; }
        /// <summary>sudden, tired, message, matter, or varies. When the problem usually shows up.</summary>
        public string Timing { get; set; }
        /// <summary>tone, loop, cutoff, or blow. The shape of the problem, not who started it.</summary>
        public string Pattern { get; set; }
        /// <summary>both, split, harshoff, or quiet. How reactions have gone so far.</summary>
        public string History { get; set; }
        /// <summary>unclear, pressure, cold, or defend. The member's reading of the other person, not a finding.</summary>
        public string Lens { get; set; }
        /// <summary>pause, return, owns, or ask. The slower reaction they chose to practice.</summary>
        public string Control { get; set; }
        /// <summary>sometimes, often, or stuck. How familiar the pattern is, not a severity score.</summary>
        public string Load { get; set; }
        public DateTime? PackageUntil { get; set; }
        public string PayAuthority { get; set; }
        public long PayAmount { get; set; }
        public string PayRef { get; set; }
        /// <summary>The member's own Bale chat. Zero means the exercises are not sent there yet.</summary>
        public long BaleChatId { get; set; }
        public string BaleLinkCode { get; set; }
        public DateTime? BaleCodeUntil { get; set; }
        /// <summary>Hour of the morning exercise, 0–23. Zero together with the evening hour means the member has not chosen yet.</summary>
        public int MorningHour { get; set; }
        public int EveningHour { get; set; }
        public DateTime? MorningSentOn { get; set; }
        public DateTime? EveningSentOn { get; set; }
        /// <summary>How many finished program weeks already received a report.</summary>
        public int ReportWeekSent { get; set; }
        /// <summary>done, moment, or close while an evening answer is still open.</summary>
        public string BaleStep { get; set; }
        public string BaleDone { get; set; }
        public string BaleMoment { get; set; }
    }

    /// <summary>The operator's price for the 8-week package. Zero means online sale is not open yet.</summary>
    public class CoachSettings : IStoreEntity
    {
        public int Id { get; set; }
        public long Price { get; set; }
    }

    public class CoachCheckIn : IStoreEntity
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public int Week { get; set; }
        public int Day { get; set; }
        public string Axis { get; set; }
        /// <summary>yes, part, or no. This is the rehearsal, which can be finished on a quiet day.</summary>
        public string Done { get; set; }
        /// <summary>none, used, or missed. none means the situation did not happen today.</summary>
        public string Moment { get; set; }
        public int Hard { get; set; }
        public int Close { get; set; }
        public string Note { get; set; }
        public string Reply { get; set; }
        public bool FromAi { get; set; }
        public DateTime At { get; set; } = DateTime.Now;
    }

    /// <summary>Panel row. Private notes are intentionally absent.</summary>
    public class CoachMemberRow
    {
        public int CustomerId { get; set; }
        public string Name { get; set; }
        public string Mobile { get; set; }
        public string Safety { get; set; }
        public int Done { get; set; }
        public bool Package { get; set; }
        public DateTime? Until { get; set; }
    }
}
