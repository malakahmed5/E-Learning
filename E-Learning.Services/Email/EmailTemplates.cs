using ELearning.Core.Contracts;
using System.Net;

namespace ELearning.Services.Email
{
    // The text of every email the platform sends. Arabic first (most users), English underneath.
    // Every value put into the HTML is encoded, so a name can never inject HTML into an email.
    public static class EmailTemplates
    {
        public static EmailMessage LoginCode(string to, string name, string code, int validMinutes)
        {
            return Build(to,
                subject: $"كود الدخول: {code}",
                arabicIntro: $"أهلًا {name}، ده كود تأكيد الدخول للمنصة:",
                englishIntro: $"Hello {name}, this is your login code:",
                code: code,
                arabicNote: $"الكود صالح لمدة {validMinutes} دقائق. لو مش انت اللي بتحاول تدخل، غيّر كلمة المرور فورًا.",
                englishNote: $"The code works for {validMinutes} minutes. If this was not you, change your password now.");
        }

        public static EmailMessage PasswordReset(string to, string name, string code, int validMinutes)
        {
            return Build(to,
                subject: "إعادة تعيين كلمة المرور",
                arabicIntro: $"أهلًا {name}، طلبت تغيير كلمة المرور. اكتب رقم موبايلك والكود ده في صفحة \"نسيت كلمة المرور\":",
                englishIntro: $"Hello {name}, you asked to reset your password. Enter your mobile number and this code on the \"Forgot password\" page:",
                code: code,
                arabicNote: $"الكود صالح لمدة {validMinutes} دقيقة. لو مش انت اللي طلبت، تجاهل الرسالة وكلمة المرور القديمة هتفضل شغالة.",
                englishNote: $"The code works for {validMinutes} minutes. If you did not ask for this, ignore this email; your password stays the same.");
        }

        public static EmailMessage SubscriptionCode(string to, string code, int days, DateTime? redeemBefore)
        {
            var arabicLimit = redeemBefore is null ? "" : $" استخدمه قبل {redeemBefore:yyyy-MM-dd}.";
            var englishLimit = redeemBefore is null ? "" : $" Use it before {redeemBefore:yyyy-MM-dd}.";
            return Build(to,
                subject: $"كود اشتراك المنصة ({days} يوم)",
                arabicIntro: $"ده كود اشتراكك في المنصة لمدة {days} يوم. لو حسابك جديد افتح صفحة \"تفعيل حساب\"، ولو حسابك شغال اكتبه في صفحة الاشتراك:",
                englishIntro: $"This is your platform code for {days} days. New account: open \"Activate account\". Existing account: enter it on the subscription page:",
                code: code,
                arabicNote: "الأيام بتبدأ من وقت ما تكتب الكود." + arabicLimit,
                englishNote: "The days start when you enter the code." + englishLimit);
        }

        // Module 11 (docs/16: O10): an answer to a support problem.
        public static EmailMessage SupportAnswer(string to, string name, string subject, string answer)
        {
            string E(string value) => WebUtility.HtmlEncode(value);
            var arabic = $"أهلًا {name}، فيه رد جديد على مشكلتك \"{subject}\":";
            const string arabicNote = "عشان تكمل الكلام، ادخل المنصة وافتح صفحة الدعم. متردّش على الإيميل ده.";
            const string englishNote = "There is a new answer to your problem. Open the support page on the platform to reply; do not reply to this email.";
            var html = $"""
                <!doctype html>
                <html lang="ar" dir="rtl">
                <body style="margin:0;padding:24px;background:#f4f6fb;font-family:Tahoma,Arial,sans-serif;color:#1e293b">
                  <div style="max-width:480px;margin:0 auto;background:#ffffff;border-radius:16px;padding:28px">
                    <p style="font-size:16px;line-height:1.7;margin:0 0 16px">{E(arabic)}</p>
                    <p style="font-size:16px;line-height:1.7;white-space:pre-wrap;background:#eef2ff;border-radius:12px;padding:16px;margin:0 0 16px">{E(answer)}</p>
                    <p style="font-size:14px;color:#64748b;line-height:1.7;margin:0 0 24px">{E(arabicNote)}</p>
                    <p dir="ltr" style="text-align:left;font-size:13px;color:#64748b;margin:0">{E(englishNote)}</p>
                  </div>
                </body>
                </html>
                """;
            return new EmailMessage(to, "رد جديد من الدعم", html, $"{arabic}\n\n{answer}\n\n{arabicNote}\n\n---\n{englishNote}");
        }

        private static EmailMessage Build(string to, string subject, string arabicIntro, string englishIntro, string code,
            string arabicNote, string englishNote)
        {
            string E(string value) => WebUtility.HtmlEncode(value);

            var html = $"""
                <!doctype html>
                <html lang="ar" dir="rtl">
                <body style="margin:0;padding:24px;background:#f4f6fb;font-family:Tahoma,Arial,sans-serif;color:#1e293b">
                  <div style="max-width:480px;margin:0 auto;background:#ffffff;border-radius:16px;padding:28px">
                    <p style="font-size:16px;line-height:1.7;margin:0 0 16px">{E(arabicIntro)}</p>
                    <p dir="ltr" style="font-size:32px;font-weight:700;letter-spacing:6px;text-align:center;background:#eef2ff;border-radius:12px;padding:16px;margin:0 0 16px">{E(code)}</p>
                    <p style="font-size:14px;color:#64748b;line-height:1.7;margin:0 0 24px">{E(arabicNote)}</p>
                    <hr style="border:none;border-top:1px solid #e2e8f0;margin:0 0 16px">
                    <div dir="ltr" style="text-align:left;font-size:13px;color:#64748b;line-height:1.6">
                      <p style="margin:0 0 8px">{E(englishIntro)} <strong>{E(code)}</strong></p>
                      <p style="margin:0">{E(englishNote)}</p>
                    </div>
                  </div>
                </body>
                </html>
                """;

            var text = $"{arabicIntro}\n\n{code}\n\n{arabicNote}\n\n---\n{englishIntro} {code}\n{englishNote}";
            return new EmailMessage(to, subject, html, text);
        }
    }
}
