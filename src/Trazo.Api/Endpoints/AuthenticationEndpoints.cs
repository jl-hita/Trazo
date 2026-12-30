using Trazo.Api.Support;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Security.Cryptography;
using Google.Apis.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Trazo.Api.Contracts;
using Trazo.Api.Security;
using Trazo.Domain.Identity;
using Trazo.Infrastructure.Persistence;
using Trazo.Infrastructure.Settings;

namespace Trazo.Api.Endpoints;

public static class AuthenticationEndpoints
{
    /// <summary>
    /// The limit of the calls an open session makes on its own (renewal, profile, sign-out). They must not share the small
    /// per-address budget of the sign-in: many people can be behind one address.
    /// </summary>
    public const string SessionRateLimitPolicy = "session";

    /// <summary>How long a client that never got the answer of a renewal can ask again with the token it still holds.</summary>
    public static readonly TimeSpan RefreshRetryGrace = TimeSpan.FromMinutes(2);

    public static IEndpointRouteBuilder MapAuthenticationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/auth").WithTags("Authentication")
            .RequireRateLimiting("auth");

        group.MapPost("/register", RegisterAsync);
        group.MapPost("/login", LoginAsync);
        group.MapPost("/google", GoogleLoginAsync);
        group.MapPost("/google/nonce", (GoogleNonceStore nonces) =>
            Results.Ok(new { nonce = nonces.Issue(), expiresIn = (int)GoogleNonceStore.Lifetime.TotalSeconds }));
        group.MapPost("/2fa/verify", VerifyTwoFactorAsync);
        group.MapPost("/refresh", RefreshAsync).RequireRateLimiting(SessionRateLimitPolicy);
        group.MapPost("/logout", LogoutAsync).RequireAuthorization().RequireRateLimiting(SessionRateLimitPolicy);
        group.MapPost("/logout-all", LogoutAllAsync).RequireAuthorization().RequireRateLimiting(SessionRateLimitPolicy);
        group.MapGet("/me", GetMe).RequireAuthorization().RequireRateLimiting(SessionRateLimitPolicy);
        group.MapPost("/google/link", LinkGoogleAsync).RequireAuthorization();
        group.MapPost("/2fa/setup", SetupTwoFactorAsync).RequireAuthorization();
        group.MapPost("/2fa/enable", EnableTwoFactorAsync).RequireAuthorization();
        group.MapPost("/2fa/disable", DisableTwoFactorAsync).RequireAuthorization();

        return endpoints;
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request,
        TrazoDbContext db,
        PasswordHasher<TrazoUser> hasher,
        IEmailSender emailSender,
        IRuntimeSettings configuration,
        ISetupService setup,
        DeletionRequestThrottle emailThrottle,
        ILoggerFactory loggerFactory,
        IErrorReporter reporter,
        Trazo.Application.Localization.RequestLanguage language,
        Trazo.Infrastructure.Growth.ISignupTrialService growth,
        Trazo.Infrastructure.Growth.IReferralService referrals,
        Trazo.Infrastructure.Marketing.ICampaignService campaigns,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (await setup.IsOpenAsync(cancellationToken)) return SetupRequired();
        string Tr(string text) => Trazo.Application.Localization.Localizer.Translate(text, language.Current)!;
        var email = NormalizeEmail(request.Email);
        if (email is null || request.DisplayName is null || request.DisplayName.Trim().Length is < 2 or > 100)
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["account"] = ["A valid email and display name are required."] });
        if (!IsValidPassword(request.Password))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["password"] = ["Use at least 12 characters including uppercase, lowercase and a number."] });
        if (await db.Users.AnyAsync(x => x.NormalizedEmail == email, cancellationToken))
        {
            // The answer never reveals whether the address already has an account: the owner is told by email instead.
            hasher.HashPassword(null!, request.Password); // same work as a real registration
            if (emailThrottle.TryAcquire("register|" + email))
            {
                try
                {
                    await emailSender.SendAsync(request.Email.Trim(), Tr("Ya tienes una cuenta en TRAZO"),
                        Tr("Alguien ha intentado crear una cuenta de TRAZO con este correo, pero ya existe una.") + "\n\n" +
                        Tr("Si has sido tú, inicia sesión o usa la opción de contraseña olvidada. Si no has sido tú, ignora este mensaje: no ha cambiado nada."),
                        cancellationToken);
                }
                catch (Exception exception) when (exception is not OperationCanceledException)
                {
                    // Never log the exception text: mail errors can quote the recipient address.
                    loggerFactory.CreateLogger("Trazo.Auth").LogWarning(
                        "The existing-account notice could not be sent ({Error}).", exception.GetType().Name);
                    // The answer must not depend on it (anti-enumeration), but a defect is not silenced: the mail server not answering is
                    // expected and marked by the sender; anything else becomes an error ticket.
                    await reporter.ReportAsync(exception, ErrorResults.TraceIdOf(http), cancellationToken);
                }
            }
            return RegistrationAccepted(Tr("Te hemos enviado un enlace para verificar tu correo."));
        }

        var now = DateTimeOffset.UtcNow;
        var user = new TrazoUser
        {
            Id = Guid.NewGuid(),
            Email = request.Email.Trim(),
            NormalizedEmail = email,
            DisplayName = request.DisplayName.Trim(),
            Role = "user",
            CreatedAt = now,
            UpdatedAt = now
        };
        user.PasswordHash = hasher.HashPassword(user, request.Password);
        db.Users.Add(user);
        try
        {
            await AccountEmailEndpoints.IssueAsync(user, "verify-email", "Verifica tu correo de TRAZO",
                "Para activar tu cuenta, abre este enlace:", TimeSpan.FromHours(24), db, emailSender, configuration, cancellationToken, language: language.Current);
            await growth.SignedUpAsync(user.Id, ReferralEndpoints.AppVersion(http), cancellationToken);
            await referrals.AttributeAsync(user.Id, user.Email, request.ReferralCode, request.ReferralSource, ReferralEndpoints.AppVersion(http), cancellationToken);
            await campaigns.AttributeAsync(user.Id, request.CampaignCode, request.ReferralSource, cancellationToken);
            return RegistrationAccepted(Tr("Te hemos enviado un enlace para verificar tu correo."));
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            return RegistrationAccepted(Tr("Te hemos enviado un enlace para verificar tu correo.")); // lost a race with another registration of the same address
        }
    }

    private static IResult RegistrationAccepted(string message) =>
        Results.Accepted(value: new { emailVerificationRequired = true, message });

    // Verified when the address has no usable account, so the response time does not reveal whether it exists.
    private static readonly Lazy<string> DummyPasswordHash =
        new(() => new PasswordHasher<TrazoUser>().HashPassword(null!, Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))));

    private static void RegisterSecondFactorFailure(TrazoUser user, DateTimeOffset now)
    {
        user.FailedLoginAttempts++;
        if (user.FailedLoginAttempts >= 5)
        {
            user.FailedLoginAttempts = 0;
            user.LockoutEnd = now.AddMinutes(15);
        }
        user.UpdatedAt = now;
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        TrazoDbContext db,
        PasswordHasher<TrazoUser> hasher,
        AuthTokenService tokens,
        LoginAttemptThrottle attempts,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        var email = NormalizeEmail(request.Email);
        if (email is null || string.IsNullOrEmpty(request.Password)) return Results.Unauthorized();
        var user = await db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == email, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (user is null || user.PasswordHash is null || user.DisabledAt is not null)
        {
            hasher.VerifyHashedPassword(null!, DummyPasswordHash.Value, request.Password);
            return Results.Unauthorized();
        }
        var address = http.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        if (user.LockoutEnd > now || attempts.IsBlocked(user.Id, address))
            return Results.Unauthorized();

        var verification = hasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
        if (verification == PasswordVerificationResult.Failed)
        {
            // This address is blocked for this account after five failures; the whole account only after many more,
            // so guessing from one place cannot keep the owner out.
            attempts.RegisterFailure(user.Id, address);
            user.FailedLoginAttempts++;
            if (user.FailedLoginAttempts >= LoginAttemptThrottle.AccountLockoutThreshold)
            {
                user.FailedLoginAttempts = 0;
                user.LockoutEnd = now.AddMinutes(15);
            }
            user.UpdatedAt = now;
            await db.SaveChangesAsync(cancellationToken);
            return Results.Unauthorized();
        }

        if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            user.PasswordHash = hasher.HashPassword(user, request.Password);
        if (user.EmailVerifiedAt is null)
            return ApiErrors.Conflict(new { code = "email_not_verified", error = "Verifica tu correo antes de iniciar sesión." });
        attempts.Reset(user.Id, address);
        user.UpdatedAt = now;

        if (user.TwoFactorEnabled)
        {
            // The failure counter is NOT cleared here: wrong second-factor codes add to it, and only a complete
            // sign-in resets it. Otherwise every new challenge would grant five more guesses.
            var challenge = await CreateChallengeAsync(user.Id, db, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(new { twoFactorRequired = true, challengeToken = challenge, expiresIn = 300 });
        }

        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = now;
        var pair = await tokens.CreateTokenPairAsync(user, db, request.DeviceName, cancellationToken);
        return Results.Ok(new TokenResponse(pair.AccessToken, pair.RefreshToken, "Bearer",
            AuthTokenService.AccessTokenMinutes * 60, ToSummary(user)));
    }

    private static async Task<IResult> GoogleLoginAsync(
        GoogleLoginRequest request,
        IRuntimeSettings configuration,
        ISetupService setup,
        TrazoDbContext db,
        AuthTokenService tokens,
        GoogleNonceStore nonces,
        IConfiguration appConfiguration,
        ILoggerFactory loggerFactory,
        Trazo.Infrastructure.Growth.ISignupTrialService growth,
        Trazo.Infrastructure.Growth.IReferralService referrals,
        Trazo.Infrastructure.Marketing.ICampaignService campaigns,
        HttpContext http,
        CancellationToken cancellationToken)
    {
        if (await setup.IsOpenAsync(cancellationToken)) return SetupRequired();
        var payload = await ValidateGoogleTokenAsync(request.IdToken, configuration, loggerFactory.CreateLogger("Trazo.Auth"));
        if (payload is null || !payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
            return Results.Unauthorized();
        if (!nonces.Accept(payload.Nonce, GoogleNonceRequired(appConfiguration))) return Results.Unauthorized();

        var subject = payload.Subject;
        var email = NormalizeEmail(payload.Email);
        if (string.IsNullOrWhiteSpace(subject) || email is null) return Results.Unauthorized();

        var user = await db.Users.SingleOrDefaultAsync(x => x.GoogleSubject == subject, cancellationToken);
        if (user?.DisabledAt is not null) return Results.Unauthorized();
        var createdNow = false;
        if (user is null)
        {
            if (await db.Users.AnyAsync(x => x.NormalizedEmail == email, cancellationToken))
                return ApiErrors.Conflict(new { error = "An account already uses this email. Sign in to that account and link Google from its security settings." });

            var now = DateTimeOffset.UtcNow;
            user = new TrazoUser
            {
                Id = Guid.NewGuid(),
                Email = payload.Email,
                NormalizedEmail = email,
                DisplayName = string.IsNullOrWhiteSpace(payload.Name) ? payload.Email : payload.Name,
                GoogleSubject = subject,
                Role = "user",
                EmailVerifiedAt = now,
                CreatedAt = now,
                UpdatedAt = now,
                LastLoginAt = now
            };
            db.Users.Add(user);
            createdNow = true;
        }
        else
        {
            user.EmailVerifiedAt ??= DateTimeOffset.UtcNow;
            user.LastLoginAt = DateTimeOffset.UtcNow;
            user.UpdatedAt = user.LastLoginAt.Value;
        }

        if (user.TwoFactorEnabled)
        {
            var challenge = await CreateChallengeAsync(user.Id, db, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(new { twoFactorRequired = true, challengeToken = challenge, expiresIn = 300 });
        }

        var pair = await tokens.CreateTokenPairAsync(user, db, request.DeviceName, cancellationToken);
        if (createdNow)
        {
            // A Google account arrives verified, so it is signed up and activated at once.
            await growth.SignedUpAsync(user.Id, ReferralEndpoints.AppVersion(http), cancellationToken);
            await referrals.AttributeAsync(user.Id, user.Email, request.ReferralCode, request.ReferralSource, ReferralEndpoints.AppVersion(http), cancellationToken);
            await campaigns.AttributeAsync(user.Id, request.CampaignCode, request.ReferralSource, cancellationToken);
            await growth.ActivatedAsync(user.Id, cancellationToken);
        }
        return Results.Ok(new TokenResponse(pair.AccessToken, pair.RefreshToken, "Bearer",
            AuthTokenService.AccessTokenMinutes * 60, ToSummary(user)));
    }

    private static async Task<IResult> LinkGoogleAsync(
        GoogleLinkRequest request,
        ClaimsPrincipal principal,
        IRuntimeSettings configuration,
        TrazoDbContext db,
        GoogleNonceStore nonces,
        IConfiguration appConfiguration,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var payload = await ValidateGoogleTokenAsync(request.IdToken, configuration, loggerFactory.CreateLogger("Trazo.Auth"));
        if (payload is null || !payload.EmailVerified || string.IsNullOrWhiteSpace(payload.Email))
            return Results.Unauthorized();
        if (!nonces.Accept(payload.Nonce, GoogleNonceRequired(appConfiguration))) return Results.Unauthorized();
        var userId = GetUserId(principal);
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (user is null) return Results.Unauthorized();
        if (!string.Equals(user.Email, payload.Email, StringComparison.OrdinalIgnoreCase))
            return ApiErrors.BadRequest(new { error = "The verified Google email must match the email on this TRAZO account." });
        if (await db.Users.AnyAsync(x => x.GoogleSubject == payload.Subject && x.Id != userId, cancellationToken))
            return ApiErrors.Conflict(new { error = "This Google account is already linked to another TRAZO account." });
        user.GoogleSubject = payload.Subject;
        user.EmailVerifiedAt ??= DateTimeOffset.UtcNow;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> VerifyTwoFactorAsync(
        TwoFactorVerifyRequest request,
        TrazoDbContext db,
        IDataProtectionProvider protection,
        AuthTokenService tokens,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.ChallengeToken) || string.IsNullOrWhiteSpace(request.Code))
            return Results.Unauthorized();

        var hash = AuthTokenService.HashToken(request.ChallengeToken);
        var challenge = await db.AuthChallenges.SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
        var now = DateTimeOffset.UtcNow;
        if (challenge is null || challenge.ConsumedAt is not null || challenge.ExpiresAt <= now || challenge.FailedAttempts >= 5)
            return Results.Unauthorized();

        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == challenge.UserId, cancellationToken);
        if (user is null || user.DisabledAt is not null || !user.TwoFactorEnabled || string.IsNullOrWhiteSpace(user.ProtectedAuthenticatorKey))
            return Results.Unauthorized();
        // Wrong codes count towards the account lockout, whichever challenge they were sent with.
        if (user.LockoutEnd > now) return Results.Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var protector = protection.CreateProtector("TRAZO.Authenticator.v1");
        var secret = protector.Unprotect(user.ProtectedAuthenticatorKey);
        var valid = TotpService.TryGetMatchingStep(secret, request.Code, now, out var matchingStep) &&
            (user.LastTotpStep is null || matchingStep > user.LastTotpStep.Value);
        if (valid) user.LastTotpStep = matchingStep;
        if (!valid)
        {
            var recoveryHash = AuthTokenService.HashToken(TotpService.NormalizeRecoveryCode(request.Code));
            var recovery = await db.AuthRecoveryCodes.SingleOrDefaultAsync(
                x => x.UserId == user.Id && x.CodeHash == recoveryHash && x.UsedAt == null, cancellationToken);
            if (recovery is not null)
            {
                var consumed = await db.AuthRecoveryCodes
                    .Where(x => x.Id == recovery.Id && x.UsedAt == null)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.UsedAt, now), cancellationToken);
                valid = consumed == 1;
            }
        }

        if (!valid)
        {
            await db.AuthChallenges.Where(x => x.Id == challenge.Id && x.ConsumedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.FailedAttempts, x => x.FailedAttempts + 1), cancellationToken);
            RegisterSecondFactorFailure(user, now);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return Results.Unauthorized();
        }

        var marked = await db.AuthChallenges.Where(x => x.Id == challenge.Id && x.ConsumedAt == null && x.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now), cancellationToken);
        if (marked != 1) return Results.Unauthorized();

        user.FailedLoginAttempts = 0;
        user.LockoutEnd = null;
        user.LastLoginAt = now;
        user.UpdatedAt = now;
        var pair = await tokens.CreateTokenPairAsync(user, db, request.DeviceName, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new TokenResponse(pair.AccessToken, pair.RefreshToken, "Bearer",
            AuthTokenService.AccessTokenMinutes * 60, ToSummary(user)));
    }

    private static async Task<IResult> SetupTwoFactorAsync(
        [Microsoft.AspNetCore.Mvc.FromBody(EmptyBodyBehavior = Microsoft.AspNetCore.Mvc.ModelBinding.EmptyBodyBehavior.Allow)] TwoFactorSetupRequest? request,
        ClaimsPrincipal principal,
        Reauthenticator reauthenticator,
        TrazoDbContext db,
        IDataProtectionProvider protection,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == GetUserId(principal), cancellationToken);
        if (user is null) return Results.Unauthorized();
        if (user.TwoFactorEnabled)
            return ApiErrors.Conflict(new { error = "Disable two-factor authentication before replacing its authenticator." });
        // A borrowed access token must not be enough to attach someone else's authenticator. 400 and not 401: the session is fine.
        if (string.IsNullOrEmpty(request?.Password) && string.IsNullOrEmpty(request?.IdToken))
            return ApiErrors.BadRequest(new { error = "Confirm your password to set up two-factor authentication." });
        if (!await reauthenticator.VerifyAsync(user, new ReauthRequest(request.Password, request.IdToken, null), cancellationToken))
            return ApiErrors.BadRequest(new { error = "That password is not correct." });
        var secret = TotpService.GenerateSecret();
        user.ProtectedAuthenticatorKey = protection.CreateProtector("TRAZO.Authenticator.v1").Protect(secret);
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return Results.Ok(new
        {
            secret,
            provisioningUri = TotpService.BuildProvisioningUri(secret, user.Email, "TRAZO"),
            message = "Add this account to an authenticator app, then confirm with a current six-digit code. Two-factor authentication is not enabled until confirmation."
        });
    }

    private static async Task<IResult> EnableTwoFactorAsync(
        TwoFactorCodeRequest request,
        ClaimsPrincipal principal,
        TrazoDbContext db,
        IDataProtectionProvider protection,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == GetUserId(principal), cancellationToken);
        if (user is null) return Results.Unauthorized();
        if (string.IsNullOrWhiteSpace(user.ProtectedAuthenticatorKey))
            return ApiErrors.BadRequest(new { error = "Start two-factor setup first." });
        var secret = protection.CreateProtector("TRAZO.Authenticator.v1").Unprotect(user.ProtectedAuthenticatorKey);
        if (!TotpService.TryGetMatchingStep(secret, request.Code, DateTimeOffset.UtcNow, out var matchingStep) ||
            (user.LastTotpStep is not null && matchingStep <= user.LastTotpStep.Value))
            return ApiErrors.BadRequest(new { error = "The authenticator code is invalid or has already been used." });

        var recoveryCodes = TotpService.GenerateRecoveryCodes();
        var now = DateTimeOffset.UtcNow;
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        await db.AuthRecoveryCodes.Where(x => x.UserId == user.Id).ExecuteDeleteAsync(cancellationToken);
        foreach (var code in recoveryCodes)
        {
            db.AuthRecoveryCodes.Add(new AuthRecoveryCode
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                CodeHash = AuthTokenService.HashToken(TotpService.NormalizeRecoveryCode(code)),
                CreatedAt = now
            });
        }
        user.TwoFactorEnabled = true;
        user.LastTotpStep = matchingStep;
        user.UpdatedAt = now;
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new
        {
            enabled = true,
            recoveryCodes,
            warning = "These recovery codes are shown only once. Store them somewhere safe."
        });
    }

    private static async Task<IResult> DisableTwoFactorAsync(
        TwoFactorCodeRequest request,
        ClaimsPrincipal principal,
        TrazoDbContext db,
        IDataProtectionProvider protection,
        CancellationToken cancellationToken)
    {
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == GetUserId(principal), cancellationToken);
        if (user is null) return Results.Unauthorized();
        if (!user.TwoFactorEnabled || string.IsNullOrWhiteSpace(user.ProtectedAuthenticatorKey))
            return ApiErrors.BadRequest(new { error = "Two-factor authentication is not enabled." });
        var now = DateTimeOffset.UtcNow;
        // A stolen access token must not be enough to guess the code and switch the protection off.
        if (user.LockoutEnd > now) return Results.Unauthorized();
        var secret = protection.CreateProtector("TRAZO.Authenticator.v1").Unprotect(user.ProtectedAuthenticatorKey);
        if (!TotpService.TryGetMatchingStep(secret, request.Code, now, out var matchingStep) ||
            (user.LastTotpStep is not null && matchingStep <= user.LastTotpStep.Value))
        {
            RegisterSecondFactorFailure(user, now);
            await db.SaveChangesAsync(cancellationToken);
            return Results.Unauthorized();
        }
        user.LastTotpStep = matchingStep;
        user.TwoFactorEnabled = false;
        user.ProtectedAuthenticatorKey = null;
        user.UpdatedAt = DateTimeOffset.UtcNow;
        await db.AuthRecoveryCodes.Where(x => x.UserId == user.Id).ExecuteDeleteAsync(cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> RefreshAsync(
        RefreshRequest request,
        TrazoDbContext db,
        AuthTokenService tokens,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken)) return Results.Unauthorized();
        var hash = AuthTokenService.HashToken(request.RefreshToken);
        var now = DateTimeOffset.UtcNow;
        var existing = await db.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == hash, cancellationToken);
        if (existing is null || existing.ExpiresAt <= now)
            return Results.Unauthorized();
        RefreshToken? unused = null;
        if (existing.RevokedAt is not null)
        {
            unused = await UnusedReplacementAsync(existing, db, now, cancellationToken);
            if (unused is null)
            {
                // A previously rotated token being presented again indicates possible theft.
                // Revoke the remaining active sessions in that user's token family.
                if (existing.ReplacedByTokenHash is not null)
                {
                    await SessionRevocation.RevokeAllAsync(db, existing.UserId, now, cancellationToken);
                }
                return Results.Unauthorized();
            }
        }
        var user = await db.Users.SingleOrDefaultAsync(x => x.Id == existing.UserId, cancellationToken);
        if (user is null || user.DisabledAt is not null) return Results.Unauthorized();

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var newRawToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        var newHash = AuthTokenService.HashToken(newRawToken);
        // The token that gets replaced: the one presented or, on a retry, the one whose delivery was lost.
        var replacedId = unused?.Id ?? existing.Id;
        var updated = await db.RefreshTokens
            .Where(x => x.Id == replacedId && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.RevokedAt, now)
                .SetProperty(x => x.ReplacedByTokenHash, newHash), cancellationToken);
        // Another renewal got there first. Not a verdict on the session: asking again settles it.
        if (updated != 1) return Results.StatusCode(StatusCodes.Status409Conflict);
        // On a retry the presented token now leads to the new one. Its revocation time stays, so the grace never grows.
        if (unused is not null)
            await db.RefreshTokens.Where(x => x.Id == existing.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ReplacedByTokenHash, newHash), cancellationToken);

        db.RefreshTokens.Add(new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = newHash,
            CreatedAt = now,
            ExpiresAt = now.AddDays(AuthTokenService.RefreshTokenDays),
            DeviceName = string.IsNullOrWhiteSpace(request.DeviceName) ? existing.DeviceName : request.DeviceName.Trim()[..Math.Min(request.DeviceName.Trim().Length, 120)]
        });
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Results.Ok(new TokenResponse(tokens.CreateAccessToken(user), newRawToken, "Bearer",
            AuthTokenService.AccessTokenMinutes * 60, ToSummary(user)));
    }

    /// <summary>
    /// The replacement of a rotated token that nobody has used yet, while the grace lasts. That is what a lost answer looks
    /// like; a token whose replacement was used, signed out or revoked gets null.
    /// </summary>
    private static async Task<RefreshToken?> UnusedReplacementAsync(
        RefreshToken rotated, TrazoDbContext db, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (rotated.ReplacedByTokenHash is null || rotated.RevokedAt is null || now - rotated.RevokedAt > RefreshRetryGrace)
            return null;
        var replacement = await db.RefreshTokens.AsNoTracking().SingleOrDefaultAsync(
            x => x.TokenHash == rotated.ReplacedByTokenHash && x.UserId == rotated.UserId, cancellationToken);
        return replacement is { RevokedAt: null } && replacement.ExpiresAt > now ? replacement : null;
    }

    private static async Task<IResult> LogoutAsync(
        RefreshRequest request,
        ClaimsPrincipal principal,
        TrazoDbContext db,
        CancellationToken cancellationToken)
    {
        var hash = AuthTokenService.HashToken(request.RefreshToken ?? "");
        await db.RefreshTokens.Where(x => x.UserId == GetUserId(principal) && x.TokenHash == hash && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, DateTimeOffset.UtcNow), cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> LogoutAllAsync(
        ClaimsPrincipal principal,
        TrazoDbContext db,
        CancellationToken cancellationToken)
    {
        await SessionRevocation.RevokeAllAsync(db, GetUserId(principal), DateTimeOffset.UtcNow, cancellationToken);
        return Results.NoContent();
    }

    private static async Task<IResult> GetMe(ClaimsPrincipal principal, TrazoDbContext db, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.Id == GetUserId(principal), cancellationToken);
        return user is null ? Results.Unauthorized() : Results.Ok(ToSummary(user));
    }

    private static async Task<string> CreateChallengeAsync(Guid userId, TrazoDbContext db, CancellationToken cancellationToken)
    {
        var raw = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        var now = DateTimeOffset.UtcNow;
        db.AuthChallenges.Add(new AuthChallenge
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = AuthTokenService.HashToken(raw),
            CreatedAt = now,
            ExpiresAt = now.AddMinutes(5)
        });
        await Task.CompletedTask;
        return raw;
    }

    private static async Task<GoogleJsonWebSignature.Payload?> ValidateGoogleTokenAsync(
        string idToken, IRuntimeSettings configuration, ILogger logger)
    {
        var clientId = (await configuration.GetGoogleAsync()).ClientId;
        if (string.IsNullOrWhiteSpace(clientId))
        {
            logger.LogWarning("Google sign-in rejected: no Google client ID is configured.");
            return null;
        }
        if (string.IsNullOrWhiteSpace(idToken)) return null;
        try
        {
            return await GoogleJsonWebSignature.ValidateAsync(idToken,
                new GoogleJsonWebSignature.ValidationSettings { Audience = [clientId] });
        }
        catch (InvalidJwtException ex)
        {
            // Never log the token itself; the reason (for example an untrusted audience) is enough
            // to tell a client ID mismatch from an expired or malformed token.
            logger.LogWarning("Google ID token rejected: {Reason}. Expected audience: {ClientId}", ex.Message, clientId);
            return null;
        }
    }

    /// <summary>
    /// Authentication:Google:RequireNonce. On unless set to <c>false</c>: every supported app version asks for a nonce, so a
    /// Google ID token without one is refused.
    /// </summary>
    private static bool GoogleNonceRequired(IConfiguration configuration) =>
        !bool.TryParse(configuration["Authentication:Google:RequireNonce"], out var required) || required;

    private static IResult SetupRequired() =>
        ApiErrors.Json(new { code = "setup_required", error = "The initial setup has not been completed." }, statusCode: StatusCodes.Status409Conflict);

    private static string? NormalizeEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email) || email.Length > 320 ||
            !new EmailAddressAttribute().IsValid(email.Trim())) return null;
        return email.Trim().ToUpperInvariant();
    }

    private static bool IsValidPassword(string? password) =>
        password is { Length: >= 12 and <= 128 } &&
        password.Any(char.IsUpper) && password.Any(char.IsLower) && password.Any(char.IsDigit);

    private static Guid GetUserId(ClaimsPrincipal principal) =>
        Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier) ??
            principal.FindFirstValue(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Sub), out var id)
            ? id : throw new UnauthorizedAccessException();

    private static UserSummary ToSummary(TrazoUser user) =>
        new(user.Id, user.Email, user.DisplayName, user.Role, user.TwoFactorEnabled, user.GoogleSubject is not null, user.Language, user.PasswordHash is not null);
}
