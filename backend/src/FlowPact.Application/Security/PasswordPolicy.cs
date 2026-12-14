using FlowPact.Application.Common;

namespace FlowPact.Application.Security;

public static class PasswordPolicy
{
    public const int MinimumLength = 8;
    public const int MaximumLength = 128;

    public static void Validate(string? password, string fieldName = "password")
    {
        if (string.IsNullOrEmpty(password)
            || password.Length < MinimumLength
            || password.Length > MaximumLength)
        {
            throw new ValidationFailedException(
                $"密码长度必须为 {MinimumLength} 到 {MaximumLength} 个字符。",
                new Dictionary<string, string[]>
                {
                    [fieldName] =
                    [
                        $"请输入 {MinimumLength} 到 {MaximumLength} 个字符的密码。"
                    ]
                });
        }
    }
}
