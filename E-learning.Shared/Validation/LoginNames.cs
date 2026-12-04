using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace ELearning.Shared.Validation
{
    // Usernames of teachers, assistants and the owner: 3 to 30 small English letters, digits, dot, dash, underscore,
    // starting with a letter or digit. Saved in lower case, so "Ahmed.Physics" and "ahmed.physics" are the same.
    public static partial class LoginNames
    {
        [GeneratedRegex("^[a-z0-9][a-z0-9._-]{2,29}$")]
        private static partial Regex UsernamePattern();

        public static bool TryNormalizeUsername(string? input, out string username)
        {
            username = (input ?? string.Empty).Trim().ToLowerInvariant();
            return UsernamePattern().IsMatch(username);
        }
    }

    public sealed class UsernameAttribute : ValidationAttribute
    {
        public UsernameAttribute() : base("The username must be 3 to 30 English letters, digits, dots, dashes or underscores.") { }

        public override bool IsValid(object? value)
        {
            return value is null || LoginNames.TryNormalizeUsername(value as string, out _);
        }
    }
}
