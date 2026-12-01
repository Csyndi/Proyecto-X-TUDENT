using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using XTudent.Models;

namespace XTudent.Controllers;

[Route("cuenta")]
public sealed class AccountController(
    UserManager<IdentityUser> users,
    SignInManager<IdentityUser> signIn) : Controller
{
    [HttpGet("entrar")]
    public IActionResult Login(string? returnUrl) => User.Identity?.IsAuthenticated == true
        ? RedirectToAction("Dashboard", "Decks")
        : View(new AccountInput { ReturnUrl = returnUrl });

    [HttpPost("entrar")]
    public async Task<IActionResult> Login(AccountInput input)
    {
        if (!ModelState.IsValid)
            return View(input);

        var email = input.Email.Trim();
        var result = await signIn.PasswordSignInAsync(email, input.Password, isPersistent: false, lockoutOnFailure: true);
        if (result.Succeeded)
            return Url.IsLocalUrl(input.ReturnUrl)
                ? LocalRedirect(input.ReturnUrl!)
                : RedirectToAction("Dashboard", "Decks");

        ModelState.AddModelError("", "No pudimos iniciar sesión. Revisa tus datos o vuelve a intentar en unos minutos.");
        return View(input);
    }

    [HttpGet("registro")]
    public IActionResult Register() => User.Identity?.IsAuthenticated == true
        ? RedirectToAction("Dashboard", "Decks")
        : View(new AccountInput());

    [HttpPost("registro")]
    public async Task<IActionResult> Register(AccountInput input)
    {
        if (!ModelState.IsValid)
            return View(input);

        var email = input.Email.Trim();
        var user = new IdentityUser { UserName = email, Email = email };
        var result = await users.CreateAsync(user, input.Password);
        if (result.Succeeded)
        {
            await signIn.SignInAsync(user, isPersistent: false);
            return RedirectToAction("Dashboard", "Decks");
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError("", error.Code switch
            {
                "PasswordTooShort" or "PasswordRequiresNonAlphanumeric" or "PasswordRequiresDigit"
                    or "PasswordRequiresLower" or "PasswordRequiresUpper" or "PasswordRequiresUniqueChars"
                    => "Usa al menos 10 caracteres e incluye mayúscula, minúscula, número y símbolo.",
                "DuplicateEmail" or "DuplicateUserName" => "Ya hay una cuenta con ese correo.",
                _ => "No se pudo crear la cuenta. Revisa los datos e inténtalo de nuevo."
            });
        }
        return View(input);
    }

    [Authorize, HttpPost("salir")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return RedirectToAction(nameof(HomeController.Index), "Home");
    }
}
