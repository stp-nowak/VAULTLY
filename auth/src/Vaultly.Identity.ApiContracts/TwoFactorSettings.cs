namespace Vaultly.Identity.ApiContracts;

// Two-step verification settings of the signed-in user (bearer access token), under /account/two-factor. Methods
// travel as their wire names (e.g. "authenticator") so API clients need no change when the service adds a method.

/// <summary>Body of <c>GET /account/two-factor</c>.</summary>
/// <param name="AvailableMethods">Every method the service offers.</param>
/// <param name="RecoveryCodesMethod">The enabled method the recovery codes back up; <c>null</c> when none gives codes.</param>
public sealed record TwoFactorStatusResponse(
    IReadOnlyList<string> AvailableMethods,
    IReadOnlyList<string> EnabledMethods,
    string? DefaultMethod,
    int RecoveryCodesLeft,
    string? RecoveryCodesMethod);

/// <summary>What a two-step verification step asks of the user; clients render by kind, never by method.</summary>
public enum TwoFactorPromptKind
{
    /// <summary>Enter the code an app generates.</summary>
    EnterGeneratedCode,

    /// <summary>Enter the code sent to <see cref="TwoFactorPromptResponse.Destination"/>.</summary>
    CodeSent,

    /// <summary>Add <see cref="TwoFactorPromptResponse.Key"/> to an app (QR code of <see cref="TwoFactorPromptResponse.KeyUri"/>), then enter its code.</summary>
    ScanQrCode,
}

/// <param name="Destination">Where a code went, partly hidden; only for <see cref="TwoFactorPromptKind.CodeSent"/>.</param>
/// <param name="KeyUri">The <c>otpauth://</c> URI to show as a QR code; only for <see cref="TwoFactorPromptKind.ScanQrCode"/>.</param>
/// <param name="Key">The same key for typing in; only for <see cref="TwoFactorPromptKind.ScanQrCode"/>.</param>
public sealed record TwoFactorPromptResponse(TwoFactorPromptKind Kind, string? Destination, string? KeyUri, string? Key)
{
    public override string ToString() => $"{nameof(TwoFactorPromptResponse)} {{ Kind = {Kind} }}";
}

/// <summary>Body of <c>POST /account/two-factor/methods/{method}/setup</c> and <c>…/setup/restart</c>.</summary>
/// <param name="ResendAvailableAt">When a new code may be sent; <c>null</c> when the method sends none.</param>
public sealed record TwoFactorSetupResponse(TwoFactorPromptResponse Prompt, DateTimeOffset? ResendAvailableAt);

/// <summary>Body of <c>POST /account/two-factor/methods/{method}/confirm</c>.</summary>
public sealed record TwoFactorCodeRequest(string Code)
{
    public override string ToString() => nameof(TwoFactorCodeRequest);
}

/// <summary>Answer to <c>…/confirm</c>: the method is on.</summary>
/// <param name="RecoveryCodes">New recovery codes when the method gives them and the user had none; shown once.</param>
public sealed record TwoFactorSetupConfirmedResponse(IReadOnlyList<string>? RecoveryCodes)
{
    public override string ToString() => nameof(TwoFactorSetupConfirmedResponse);
}

/// <summary>Body of <c>PUT /account/two-factor/default</c>.</summary>
public sealed record DefaultTwoFactorMethodRequest(string Method);

/// <summary>
/// Body of <c>POST /account/two-factor/confirmation</c>, <c>…/confirmation/methods/{method}</c> and
/// <c>…/resend</c>: the step that confirms a change of the settings.
/// </summary>
/// <param name="Methods">The user's methods, to offer "use a different method".</param>
/// <param name="RecoveryCodes">Whether the user has unused recovery codes.</param>
public sealed record TwoFactorConfirmationResponse(
    IReadOnlyList<string> Methods,
    string ActiveMethod,
    TwoFactorPromptResponse Prompt,
    DateTimeOffset? ResendAvailableAt,
    bool RecoveryCodes);

/// <summary>
/// Body of <c>POST /account/two-factor/methods/{method}/disable</c> and <c>…/recovery-codes</c>: the code of the
/// confirmation's active method or, with <see cref="IsRecoveryCode"/>, a recovery code.
/// </summary>
public sealed record AccountChangeRequest(string Code, bool IsRecoveryCode)
{
    public override string ToString() => $"{nameof(AccountChangeRequest)} {{ IsRecoveryCode = {IsRecoveryCode} }}";
}

/// <summary>Answer to <c>POST /account/two-factor/recovery-codes</c>: the new codes, shown once.</summary>
public sealed record RecoveryCodesResponse(IReadOnlyList<string> Codes)
{
    public override string ToString() => nameof(RecoveryCodesResponse);
}

/// <summary>Why a two-step verification settings call was refused (HTTP 400).</summary>
public enum TwoFactorSettingsError
{
    InvalidInput,
    InvalidCode,

    /// <summary>The setup or confirmation expired, was used or locked; start again.</summary>
    Expired,

    /// <summary>Too many wrong codes in this session; wait until the confirmation would have expired.</summary>
    TooManyAttempts,

    ResendTooSoon,
    MethodNotEnabled,
    MethodAlreadyEnabled,
}

public sealed record TwoFactorSettingsErrorResponse(TwoFactorSettingsError Error);
