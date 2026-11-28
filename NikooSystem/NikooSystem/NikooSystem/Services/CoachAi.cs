using System;
using System.Configuration;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using NikooSystem.Helpers;
using NikooSystem.Models.Store;

namespace NikooSystem.Services
{
    /// <summary>
    /// Server-side exercise coach. The key stays in server configuration. The model suggests a short next step;
    /// it does not diagnose, prescribe, or judge who is at fault.
    /// </summary>
    public static class CoachAi
    {
        private static readonly HttpClient Http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };

        public sealed class Note
        {
            public string Text { get; set; }
            public bool FromModel { get; set; }
        }

        public static async Task<Note> ReplyAsync(CoachExercise exercise, string done, string moment, int hard, int close, string journal)
        {
            var fallback = new Note { Text = CoachProgram.FallbackReply(done, hard, moment), FromModel = false };
            var key = ConfigurationManager.AppSettings["DeepSeek.ApiKey"];
            if (string.IsNullOrWhiteSpace(key) || exercise == null) return fallback;
            if (CoachProgram.Crisis(journal)) return fallback;

            var model = ConfigurationManager.AppSettings["DeepSeek.Model"];
            if (string.IsNullOrWhiteSpace(model)) model = "deepseek-chat";
            var root = ConfigurationManager.AppSettings["DeepSeek.BaseUrl"];
            if (string.IsNullOrWhiteSpace(root)) root = "https://api.deepseek.com";

            var user = "تم تمرین: " + exercise.Title
                + "\nآماده‌سازی: " + done
                + "\nموقعیت امروز: " + MomentText(moment)
                + "\nسختی آماده‌سازی از ۱ تا ۵: " + hard
                + "\nحس خود کاربر بعد از آماده‌سازی از ۱ تا ۵: " + close
                + "\nیادداشت یک‌خطی: " + CoachStore.Clip(journal, 180);

            var payload = new JObject
            {
                ["model"] = model,
                ["temperature"] = 0.4,
                ["max_tokens"] = 160,
                ["messages"] = new JArray
                {
                    new JObject
                    {
                        ["role"] = "system",
                        ["content"] = "تو کوچ تمرین گفتگو هستی، نه درمانگر و نه تشخیص‌دهنده. فارسی، آرام، حداکثر دو جمله. "
                            + "کاربر را سرزنش نکن و همسرش را مقصر ندان. تشخیص، دارو، برچسب بالینی، یا توصیه جدایی نده. "
                            + "اگر متن نشانه خشونت، تهدید ایمنی، یا آسیب به خود دارد فقط بگو مسیر عادی این برنامه برای این موقعیت نیست. "
                            + "اگر موقعیت امروز پیش نیامده، از کاربر نخواه پاسخ تنش را تعریف کند؛ آماده‌سازی را کافی بدان. "
                            + "وگرنه یک نکته خیلی کوچک برای فردا بده که روی سهم خود کاربر باشد."
                    },
                    new JObject { ["role"] = "user", ["content"] = user }
                }
            };

            try
            {
                var request = new HttpRequestMessage(HttpMethod.Post, root.TrimEnd('/') + "/chat/completions");
                request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + key.Trim());
                request.Content = new StringContent(payload.ToString(), Encoding.UTF8, "application/json");
                var response = await Http.SendAsync(request);
                if (!response.IsSuccessStatusCode) return fallback;
                var body = await response.Content.ReadAsStringAsync();
                var text = JObject.Parse(body)["choices"]?[0]?["message"]?["content"]?.ToString();
                text = CoachStore.Clip(text, 320);
                if (string.IsNullOrWhiteSpace(text) || CoachProgram.UnsafeReply(text)) return fallback;
                return new Note { Text = text, FromModel = true };
            }
            catch (Exception)
            {
                return fallback;
            }
        }

        private static string MomentText(string moment)
        {
            if (moment == "used") return "پیش آمد و جمله به کار رفت";
            if (moment == "missed") return "پیش آمد و جمله جا ماند";
            return "پیش نیامد";
        }
    }
}
