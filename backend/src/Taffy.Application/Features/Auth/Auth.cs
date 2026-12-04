using Taffy.Application.Abstractions.Messaging;
using Taffy.Application.Abstractions.Persistence;
using Taffy.Application.Abstractions.Security;
using Taffy.Application.Abstractions.Services;
using Taffy.Application.Common;
using Taffy.Domain.Common;
using Taffy.Domain.Entities;
using Taffy.Domain.Enums;
using Taffy.Domain.Errors;

namespace Taffy.Application.Features.Auth;

// ---------- DTOs ----------

public sealed record UserDto(Guid Id, string FullName, string Email, string? Phone, string Role);

public sealed record AuthResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt,
    UserDto User);

internal static class UserMapping
{
    public static UserDto ToDto(this User user) =>
        new(user.Id, user.FullName, user.Email, user.Phone, user.Role.ToString());
}

/// <summary>Emite tokens de sesión. Compartido por login, registro y refresh (DRY, SRP).</summary>
internal sealed class SessionIssuer(ITokenService tokens, IClock clock)
{
    public AuthResult Issue(User user, string? ip, string? familyId = null)
    {
        var access = tokens.CreateAccessToken(user);
        var refresh = tokens.CreateRefreshToken();
        user.AddRefreshToken(refresh.TokenHash, familyId ?? Guid.NewGuid().ToString("N"), refresh.ExpiresAt, clock.UtcNow, ip);
        return new AuthResult(access.Token, access.ExpiresAt, refresh.RawToken, refresh.ExpiresAt, user.ToDto());
    }
}

// ---------- Registro ----------

public sealed record RegisterCommand(string FullName, string Email, string? Phone, string Password, bool AcceptedPolicies = false) : ICommand<AuthResult>;

internal sealed class RegisterValidator : IValidator<RegisterCommand>
{
    public IEnumerable<Error> Validate(RegisterCommand r) =>
        Rules.Required(r.FullName, "fullName", 120)
            .Concat(Rules.Email(r.Email))
            .Concat(Rules.Phone(r.Phone))
            .Concat(Rules.Password(r.Password, r.Email))
            .Concat(r.AcceptedPolicies ? [] : [ConsentErrors.Required]);
}

public static class ConsentErrors
{
    public static readonly Error Required = Error.Validation("acceptedPolicies",
        "Para continuar debes aceptar los términos y la política de tratamiento de datos.");
}

internal sealed class RegisterHandler(
    IUserRepository users,
    IPasswordHasher hasher,
    ICurrentUser currentUser,
    SessionIssuer sessions,
    IConsentRepository consents,
    IClock clock,
    IUnitOfWork uow) : IRequestHandler<RegisterCommand, AuthResult>
{
    public async Task<Result<AuthResult>> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);
        if (await users.EmailExistsAsync(email, cancellationToken))
        {
            return DomainErrors.Auth.EmailInUse;
        }

        // Todo registro público es Cliente. Los admins solo se crean por seed o por otro admin.
        var user = new User(request.FullName, email, request.Phone, hasher.Hash(request.Password), UserRole.Customer);
        users.Add(user);
        consents.Add(new PolicyConsent(email, user.Id, null, "registro", clock.UtcNow, currentUser.IpAddress));

        var result = sessions.Issue(user, currentUser.IpAddress);
        await uow.SaveChangesAsync(cancellationToken);
        return result;
    }
}

// ---------- Login ----------

/// <summary>Login por portal: los clientes y los administradores tienen accesos separados.</summary>
public sealed record LoginCommand(string Email, string Password, LoginPortal Portal = LoginPortal.Customer) : ICommand<AuthResult>;

internal sealed class LoginValidator : IValidator<LoginCommand>
{
    public IEnumerable<Error> Validate(LoginCommand r)
    {
        if (string.IsNullOrWhiteSpace(r.Email) || string.IsNullOrEmpty(r.Password) || r.Password.Length > 128 || r.Email.Length > 254)
        {
            yield return DomainErrors.Auth.InvalidCredentials;
        }
    }
}

internal sealed class LoginHandler(
    IUserRepository users,
    IPasswordHasher hasher,
    ICurrentUser currentUser,
    SessionIssuer sessions,
    IClock clock,
    IUnitOfWork uow) : IRequestHandler<LoginCommand, AuthResult>
{
    // Hash ficticio para igualar tiempos cuando el usuario no existe (evita enumeración de cuentas).
    private static string? _dummyHash;

    public async Task<Result<AuthResult>> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var now = clock.UtcNow;
        var user = await users.GetByEmailAsync(User.NormalizeEmail(request.Email), cancellationToken);

        if (user is null)
        {
            _dummyHash ??= hasher.Hash(Guid.NewGuid().ToString());
            hasher.Verify(request.Password, _dummyHash);
            return DomainErrors.Auth.InvalidCredentials;
        }

        if (user.IsLockedOut(now))
        {
            return DomainErrors.Auth.LockedOut;
        }

        if (!hasher.Verify(request.Password, user.PasswordHash))
        {
            user.RegisterFailedLogin(now);
            await uow.SaveChangesAsync(cancellationToken);
            return DomainErrors.Auth.InvalidCredentials;
        }

        if (!user.IsActive)
        {
            return DomainErrors.Auth.UserInactive;
        }

        // Portal de administración: solo admins. A un cliente se le responde igual que a una
        // credencial incorrecta para no revelar que la cuenta existe.
        if (request.Portal == LoginPortal.Admin && user.Role != UserRole.Admin)
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        // Portal de clientes: un admin debe usar su propio acceso (que tiene límites más estrictos).
        if (request.Portal == LoginPortal.Customer && user.Role == UserRole.Admin)
        {
            return DomainErrors.Auth.UseAdminPortal;
        }

        user.RegisterSuccessfulLogin(now);
        var result = sessions.Issue(user, currentUser.IpAddress);
        await uow.SaveChangesAsync(cancellationToken);
        return result;
    }
}

// ---------- Refresh (rotación + detección de reutilización) ----------

public sealed record RefreshCommand(string RefreshToken) : ICommand<AuthResult>;

internal sealed class RefreshHandler(
    IUserRepository users,
    ITokenService tokens,
    ICurrentUser currentUser,
    SessionIssuer sessions,
    IClock clock,
    IUnitOfWork uow) : IRequestHandler<RefreshCommand, AuthResult>
{
    public async Task<Result<AuthResult>> Handle(RefreshCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken) || request.RefreshToken.Length > 256)
        {
            return DomainErrors.Auth.InvalidRefreshToken;
        }

        var now = clock.UtcNow;
        var hash = tokens.HashRefreshToken(request.RefreshToken);
        var user = await users.GetByRefreshTokenHashAsync(hash, cancellationToken);
        var token = user?.RefreshTokens.FirstOrDefault(t => t.TokenHash == hash);

        if (user is null || token is null)
        {
            return DomainErrors.Auth.InvalidRefreshToken;
        }

        if (token.RevokedAt is not null)
        {
            // Alguien reutilizó un token ya rotado: posible robo. Se revoca toda la familia.
            user.RevokeFamily(token.FamilyId, now, "Reutilización detectada");
            await uow.SaveChangesAsync(cancellationToken);
            return DomainErrors.Auth.InvalidRefreshToken;
        }

        if (!token.IsActive(now) || !user.IsActive)
        {
            return DomainErrors.Auth.InvalidRefreshToken;
        }

        var result = sessions.Issue(user, currentUser.IpAddress, token.FamilyId);
        token.Revoke(now, "Rotado", tokens.HashRefreshToken(result.RefreshToken));
        await uow.SaveChangesAsync(cancellationToken);
        return result;
    }
}

// ---------- Logout ----------

public sealed record LogoutCommand(string? RefreshToken) : ICommand<Unit>;

internal sealed class LogoutHandler(IUserRepository users, ITokenService tokens, IClock clock, IUnitOfWork uow)
    : IRequestHandler<LogoutCommand, Unit>
{
    public async Task<Result<Unit>> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken) || request.RefreshToken.Length > 256)
        {
            return Unit.Value;
        }

        var hash = tokens.HashRefreshToken(request.RefreshToken);
        var user = await users.GetByRefreshTokenHashAsync(hash, cancellationToken);
        var token = user?.RefreshTokens.FirstOrDefault(t => t.TokenHash == hash);
        if (user is not null && token is not null)
        {
            user.RevokeFamily(token.FamilyId, clock.UtcNow, "Logout");
            await uow.SaveChangesAsync(cancellationToken);
        }

        return Unit.Value;
    }
}

// ---------- Perfil ----------

public sealed record GetMeQuery : IQuery<UserDto>;

internal sealed class GetMeHandler(IUserRepository users, ICurrentUser currentUser) : IRequestHandler<GetMeQuery, UserDto>
{
    public async Task<Result<UserDto>> Handle(GetMeQuery request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } id || await users.GetByIdAsync(id, cancellationToken) is not { } user)
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        return user.ToDto();
    }
}

// ---------- Cambiar contraseña ----------

public sealed record ChangePasswordCommand(string CurrentPassword, string NewPassword) : ICommand<Unit>;

internal sealed class ChangePasswordValidator : IValidator<ChangePasswordCommand>
{
    public IEnumerable<Error> Validate(ChangePasswordCommand r) => Rules.Password(r.NewPassword, null);
}

internal sealed class ChangePasswordHandler(
    IUserRepository users, IPasswordHasher hasher, ICurrentUser currentUser, IClock clock, IUnitOfWork uow)
    : IRequestHandler<ChangePasswordCommand, Unit>
{
    public async Task<Result<Unit>> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        if (currentUser.UserId is not { } id || await users.GetByIdAsync(id, cancellationToken) is not { } user)
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        if (!hasher.Verify(request.CurrentPassword, user.PasswordHash))
        {
            return DomainErrors.Auth.InvalidCredentials;
        }

        user.ChangePassword(hasher.Hash(request.NewPassword));
        user.RevokeAllTokens(clock.UtcNow, "Cambio de contraseña");
        await uow.SaveChangesAsync(cancellationToken);
        return Unit.Value;
    }
}
