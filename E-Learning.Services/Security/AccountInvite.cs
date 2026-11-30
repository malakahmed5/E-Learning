using ELearningHub.Core.Entities;

namespace ELearning.Services.Security
{
    // A one-time code that lets a person set a password: the first password of new staff (an invite),
    // or a new password after "forgot password". It is emailed; only its hash is stored.
    public sealed record IssuedCode(string Code, DateTime ExpiresAt);

    public static class AccountInvite
    {
        // Puts a new code on the account (replacing any older one) and returns it, to be emailed.
        // The caller saves the account.
        public static IssuedCode Start(Account account, DateTime now, TimeSpan validFor)
        {
            var code = SecureCode.Generate();
            var expiresAt = now.Add(validFor);

            account.InviteCodeHash = SecureCode.Hash(code);
            account.InviteExpiresAt = expiresAt;

            return new IssuedCode(SecureCode.Format(code), expiresAt);
        }
    }
}
