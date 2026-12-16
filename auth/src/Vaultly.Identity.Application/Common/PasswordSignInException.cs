namespace Vaultly.Identity.Application.Common;

public enum PasswordSignInFailure
{
    /// <summary>Wrong email or password; never tells which, nor whether the account exists.</summary>
    InvalidCredentials,

    /// <summary>The CAPTCHA token was missing, used or not solved.</summary>
    CaptchaFailed,
}

/// <summary>An email and password sign-in or the start of a registration was refused.</summary>
public sealed class PasswordSignInException(PasswordSignInFailure failure, string message) : Exception(message)
{
    public PasswordSignInFailure Failure { get; } = failure;

    public static PasswordSignInException WrongCredentials()
        => new(PasswordSignInFailure.InvalidCredentials, "Email or password is incorrect.");

    public static PasswordSignInException CaptchaNotSolved()
        => new(PasswordSignInFailure.CaptchaFailed, "The CAPTCHA was not solved.");
}
