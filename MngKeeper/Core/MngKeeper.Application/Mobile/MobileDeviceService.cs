using MngKeeper.Application.Interfaces;
using MngKeeper.Domain.Entities;

namespace MngKeeper.Application.Mobile;

public interface IMobileDeviceService
{
    Task<MobileDeviceResult> EnrollAsync(TokenClaims claims, string publicKey);
    Task<MobileDeviceResult> StatusAsync(TokenClaims claims, string publicKey);
    Task<MobileDeviceAdminResult> ViewAsync(TokenClaims claims, string routeUserId);
    Task<MobileDeviceAdminResult> SetPhotoAsync(TokenClaims claims, string routeUserId, bool required);
    Task<MobileDeviceAdminResult> ApproveAsync(TokenClaims claims, string routeUserId);
    Task<MobileDeviceAdminResult> RejectAsync(TokenClaims claims, string routeUserId);
    Task<MobileDeviceAdminResult> RemoveAsync(TokenClaims claims, string routeUserId);
    Task<MobileDeviceAdminResult> RegenerateAsync(TokenClaims claims, string routeUserId);
}

public sealed class MobileDeviceResult
{
    public bool IsSuccess { get; init; }
    public int StatusCode { get; init; } = 200;
    public string? Error { get; init; }
    public string Status { get; init; } = "none";
    public string? PersonName { get; init; }
    public bool PhotoRequired { get; init; }
}

public sealed class MobileDeviceAdminResult
{
    public bool IsSuccess { get; init; }
    public int StatusCode { get; init; } = 200;
    public string? Error { get; init; }
    public bool HasApproved { get; init; }
    public bool HasPending { get; init; }
    public bool PhotoRequired { get; init; }
}

public class MobileDeviceService : IMobileDeviceService
{
    private readonly IUserRepository _users;

    public MobileDeviceService(IUserRepository users)
    {
        _users = users;
    }

    public async Task<MobileDeviceResult> EnrollAsync(TokenClaims claims, string publicKey)
    {
        publicKey = publicKey.Trim();
        var keyError = ValidatePublicKey(publicKey);
        if (keyError != null)
        {
            return Fail(400, keyError);
        }

        var user = await FindCallerAsync(claims);
        if (user == null)
        {
            return Fail(404, "Personel kaydı bulunamadı.");
        }

        var status = StatusFor(user.MobileApprovedKey, user.MobilePendingKey, publicKey);
        if (status == "valid" || status == "pending")
        {
            return Ok(status, status == "valid" ? user.MobileDisplayName : null, status == "valid" && user.MobilePhotoRequired);
        }

        user.MobilePendingKey = publicKey;
        user.MobileDisplayName = PersonName(user);
        if (!await SaveAsync(user))
        {
            return Fail(502, "Anahtar kaydı yazılamadı.");
        }

        return Ok("pending", null);
    }

    public async Task<MobileDeviceResult> StatusAsync(TokenClaims claims, string publicKey)
    {
        publicKey = publicKey.Trim();
        var keyError = ValidatePublicKey(publicKey);
        if (keyError != null)
        {
            return Fail(400, keyError);
        }

        var user = await FindCallerAsync(claims);
        if (user == null)
        {
            return Fail(404, "Personel kaydı bulunamadı.");
        }

        var status = StatusFor(user.MobileApprovedKey, user.MobilePendingKey, publicKey);
        return Ok(status, status == "valid" ? user.MobileDisplayName : null, status == "valid" && user.MobilePhotoRequired);
    }

    public Task<MobileDeviceAdminResult> ViewAsync(TokenClaims claims, string routeUserId) =>
        WithTarget(claims, routeUserId, allowSelf: true, user =>
            Task.FromResult(AdminView(user)));

    public Task<MobileDeviceAdminResult> SetPhotoAsync(TokenClaims claims, string routeUserId, bool required) =>
        ChangeAsync(claims, routeUserId, user =>
        {
            user.MobilePhotoRequired = required;
            return true;
        }, null);

    public Task<MobileDeviceAdminResult> ApproveAsync(TokenClaims claims, string routeUserId) =>
        ChangeAsync(claims, routeUserId, user =>
        {
            if (string.IsNullOrEmpty(user.MobilePendingKey))
            {
                return false;
            }
            user.MobileApprovedKey = user.MobilePendingKey;
            user.MobilePendingKey = null;
            return true;
        }, "Onay bekleyen telefon yok.");

    public Task<MobileDeviceAdminResult> RejectAsync(TokenClaims claims, string routeUserId) =>
        ChangeAsync(claims, routeUserId, user =>
        {
            if (string.IsNullOrEmpty(user.MobilePendingKey))
            {
                return false;
            }
            user.MobilePendingKey = null;
            return true;
        }, "Onay bekleyen telefon yok.");

    public Task<MobileDeviceAdminResult> RemoveAsync(TokenClaims claims, string routeUserId) =>
        ChangeAsync(claims, routeUserId, user =>
        {
            user.MobileApprovedKey = null;
            user.MobilePendingKey = null;
            user.MobileDisplayName = null;
            return true;
        }, null);

    public Task<MobileDeviceAdminResult> RegenerateAsync(TokenClaims claims, string routeUserId) =>
        RemoveAsync(claims, routeUserId);

    private async Task<MobileDeviceAdminResult> ChangeAsync(
        TokenClaims claims,
        string routeUserId,
        Func<User, bool> change,
        string? emptyError)
    {
        return await WithTarget(claims, routeUserId, allowSelf: false, async user =>
        {
            if (!change(user))
            {
                return AdminFail(400, emptyError ?? "İşlem yapılamadı.");
            }
            if (!await SaveAsync(user))
            {
                return AdminFail(502, "Anahtar kaydı yazılamadı.");
            }
            return AdminView(user);
        });
    }

    private async Task<MobileDeviceAdminResult> WithTarget(
        TokenClaims claims,
        string routeUserId,
        bool allowSelf,
        Func<User, Task<MobileDeviceAdminResult>> action)
    {
        if (string.IsNullOrWhiteSpace(claims.DomainId))
        {
            return AdminFail(400, "Alan bilgisi bulunamadı.");
        }
        if (!CanManage(claims))
        {
            return AdminFail(403, "Bu telefonu yönetme yetkisi yok.");
        }

        var user = await _users.GetByIdAsync(routeUserId, claims.DomainId)
            ?? await _users.GetByKeycloakUserIdAsync(routeUserId, claims.DomainId);
        if (user == null)
        {
            return AdminFail(404, "Personel kaydı bulunamadı.");
        }
        if (!allowSelf && IsSelf(claims, user))
        {
            return AdminFail(403, "Personel kendi telefonunu onaylayamaz.");
        }

        return await action(user);
    }

    private async Task<bool> SaveAsync(User user)
    {
        try
        {
            user.UpdatedAt = DateTime.UtcNow;
            await _users.UpdateAsync(user);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private async Task<User?> FindCallerAsync(TokenClaims claims)
    {
        if (string.IsNullOrWhiteSpace(claims.DomainId))
        {
            return null;
        }
        if (!string.IsNullOrWhiteSpace(claims.UserId))
        {
            var byKey = await _users.GetByKeycloakUserIdAsync(claims.UserId, claims.DomainId);
            if (byKey != null)
            {
                return byKey;
            }
        }
        if (!string.IsNullOrWhiteSpace(claims.Username))
        {
            return await _users.GetByUsernameAsync(claims.Username, claims.DomainId);
        }
        return null;
    }

    public static string StatusFor(string? approved, string? pending, string publicKey)
    {
        if (!string.IsNullOrEmpty(approved) && approved == publicKey)
        {
            return "valid";
        }
        if (!string.IsNullOrEmpty(pending) && pending == publicKey)
        {
            return "pending";
        }
        return "none";
    }

    public static bool CanManage(TokenClaims claims)
    {
        if (claims.IsAdmin || claims.IsManager)
        {
            return true;
        }
        return claims.Groups.Any(group =>
            group.Equals("Yonetim", StringComparison.OrdinalIgnoreCase)
            || group.Equals("idari isler", StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsSelf(TokenClaims claims, User user)
    {
        if (!string.IsNullOrWhiteSpace(claims.UserId)
            && (claims.UserId == user.KeycloakUserId || claims.UserId == user.Id))
        {
            return true;
        }
        return !string.IsNullOrWhiteSpace(claims.Username)
            && string.Equals(claims.Username, user.Username, StringComparison.OrdinalIgnoreCase);
    }

    private static string? ValidatePublicKey(string publicKey)
    {
        if (string.IsNullOrWhiteSpace(publicKey))
        {
            return "Açık anahtar gerekli.";
        }
        var key = publicKey.Trim();
        if (key.Length < 80 || key.Length > 400)
        {
            return "Açık anahtar geçersiz.";
        }
        foreach (var ch in key)
        {
            var ok = char.IsAsciiLetterOrDigit(ch) || ch is '+' or '/' or '=';
            if (!ok)
            {
                return "Açık anahtar geçersiz.";
            }
        }
        return null;
    }

    private static string PersonName(User user)
    {
        var name = $"{user.FirstName} {user.LastName}".Trim();
        return string.IsNullOrWhiteSpace(name) ? user.Username : name;
    }

    private static MobileDeviceResult Ok(string status, string? personName, bool photoRequired = false) => new()
    {
        IsSuccess = true,
        Status = status,
        PersonName = string.IsNullOrWhiteSpace(personName) ? null : personName,
        PhotoRequired = photoRequired
    };

    private static MobileDeviceResult Fail(int status, string error) => new()
    {
        IsSuccess = false,
        StatusCode = status,
        Error = error,
        Status = "none"
    };

    private static MobileDeviceAdminResult AdminView(User user) => new()
    {
        IsSuccess = true,
        HasApproved = !string.IsNullOrEmpty(user.MobileApprovedKey),
        HasPending = !string.IsNullOrEmpty(user.MobilePendingKey),
        PhotoRequired = user.MobilePhotoRequired
    };

    private static MobileDeviceAdminResult AdminFail(int status, string error) => new()
    {
        IsSuccess = false,
        StatusCode = status,
        Error = error
    };
}
