namespace Vaultly.Identity.Application.Security;

public interface IOneTimeCodeGenerator
{
    /// <summary>A random code of decimal digits, such as an emailed sign-in code.</summary>
    string GenerateDigits(int length);

    /// <summary>A random recovery code, e.g. <c>7KQ2M-XW4PA</c>.</summary>
    string GenerateRecoveryCode();
}
