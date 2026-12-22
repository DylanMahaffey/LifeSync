using System.ComponentModel.DataAnnotations;
using LoginServer.Accounts;
using LoginServer.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using QRCoder;

namespace LoginServer.Pages.Account;

public class MfaModel(LoginSignInManager signIn, AccountSecurity security, AccountEmails emails) : PageModel
{
    private readonly UserManager<ApplicationUser> _users = signIn.UserManager;

    public bool Enabled { get; private set; }
    public string Key { get; private set; } = "";
    public string QrCode { get; private set; } = "";
    public int CodesLeft { get; private set; }
    public IReadOnlyList<string> NewRecoveryCodes { get; private set; } = [];

    [BindProperty, Required, StringLength(128), DataType(DataType.Password), Display(Name = "Current password")]
    public string Password { get; set; } = "";

    [BindProperty, StringLength(10), Display(Name = "6-digit code from the app")]
    public string? Code { get; set; }

    public async Task<IActionResult> OnGetAsync() =>
        await _users.GetUserAsync(User) is { } user ? await ShowAsync(user) : Challenge();

    public async Task<IActionResult> OnPostEnableAsync()
    {
        if (await _users.GetUserAsync(User) is not { } user)
        {
            return Challenge();
        }

        if (user.TwoFactorEnabled)
        {
            return RedirectToPage();
        }

        if (!await PasswordIsValidAsync(user))
        {
            return await ShowAsync(user);
        }

        var valid = await _users.VerifyTwoFactorTokenAsync(
            user, _users.Options.Tokens.AuthenticatorTokenProvider, (Code ?? "").Replace(" ", ""));
        if (!valid)
        {
            ModelState.AddModelError("", "That code didn't match. Check your phone's clock and try the next code.");
            return await ShowAsync(user);
        }

        await _users.SetTwoFactorEnabledAsync(user, true);
        await CreateRecoveryCodesAsync(user);
        return await FinishAsync(user, "Two-step sign-in was turned on.");
    }

    public async Task<IActionResult> OnPostDisableAsync()
    {
        if (await _users.GetUserAsync(User) is not { } user)
        {
            return Challenge();
        }

        if (!await PasswordIsValidAsync(user))
        {
            return await ShowAsync(user);
        }

        await _users.SetTwoFactorEnabledAsync(user, false);
        await _users.ResetAuthenticatorKeyAsync(user); // The old key must not work if MFA is turned on again.
        return await FinishAsync(user, "Two-step sign-in was turned off.");
    }

    public async Task<IActionResult> OnPostRecoveryCodesAsync()
    {
        if (await _users.GetUserAsync(User) is not { } user)
        {
            return Challenge();
        }

        if (!user.TwoFactorEnabled || !await PasswordIsValidAsync(user))
        {
            return await ShowAsync(user);
        }

        await CreateRecoveryCodesAsync(user);
        return await FinishAsync(user, "New recovery codes were created. The old ones no longer work.");
    }

    private async Task<bool> PasswordIsValidAsync(ApplicationUser user)
    {
        if (!ModelState.IsValid)
        {
            return false;
        }

        if (await security.VerifyPasswordAsync(user, Password))
        {
            return true;
        }

        ModelState.AddModelError("", "The password is wrong, or there were too many attempts.");
        return false;
    }

    private async Task CreateRecoveryCodesAsync(ApplicationUser user) =>
        NewRecoveryCodes = [.. await _users.GenerateNewTwoFactorRecoveryCodesAsync(user, 10) ?? []];

    private async Task<IActionResult> FinishAsync(ApplicationUser user, string change)
    {
        await signIn.RefreshSignInAsync(user);
        emails.SendSecurityNotice(user, change);
        return await ShowAsync(user);
    }

    private async Task<IActionResult> ShowAsync(ApplicationUser user)
    {
        Enabled = user.TwoFactorEnabled;
        if (Enabled)
        {
            CodesLeft = await _users.CountRecoveryCodesAsync(user);
            return Page();
        }

        var key = await _users.GetAuthenticatorKeyAsync(user);
        if (key is null)
        {
            await _users.ResetAuthenticatorKeyAsync(user);
            await signIn.RefreshSignInAsync(user); // Creating the key changes the security stamp.
            key = (await _users.GetAuthenticatorKeyAsync(user))!;
        }

        Key = string.Join(' ', key.Chunk(4).Select(chunk => new string(chunk)));
        var issuer = Uri.EscapeDataString("Platform");
        var uri = $"otpauth://totp/{issuer}:{Uri.EscapeDataString(user.Email!)}?secret={key}&issuer={issuer}&digits=6";
        using var qr = QRCodeGenerator.GenerateQrCode(uri, QRCodeGenerator.ECCLevel.Q);
        using var png = new PngByteQRCode(qr);
        QrCode = $"data:image/png;base64,{Convert.ToBase64String(png.GetGraphic(6))}";
        return Page();
    }
}
