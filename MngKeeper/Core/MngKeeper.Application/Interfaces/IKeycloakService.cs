using MngKeeper.Application.Features.Domain.Commands.CreateDomain;

namespace MngKeeper.Application.Interfaces
{
    public interface IKeycloakService
    {
        Task<RealmInfo> CreateRealmAsync(string realmName, DomainSettingsDto settings);
        Task<ClientInfo> CreateClientAsync(string realmName, CreateClientRequest request);
        Task<UserInfo> CreateUserAsync(string realmName, CreateUserRequest request);
        Task<GroupInfo> CreateGroupAsync(string realmName, CreateGroupRequest request);
        Task<bool> AddUserToGroupAsync(string realmName, string userId, string groupName);
        Task<bool> RemoveUserFromGroupAsync(string realmName, string userId, string groupName);
        Task<bool> IsUserInGroupAsync(string realmName, string username, string groupName);
        Task<KeycloakTokenResponse> GetTokenAsync(string realmName, string username, string password);
        Task<KeycloakTokenResponse> RefreshTokenAsync(string realmName, string refreshToken);
        Task<bool> RevokeTokenAsync(string realmName, string refreshToken);
        Task<bool> ValidateTokenAsync(string token);
        Task<bool> DeleteRealmAsync(string realmName);
        Task<bool> DeleteUserAsync(string realmName, string userId);
        Task<bool> DeleteGroupAsync(string realmName, string groupName);
        Task<bool> UpdateGroupAsync(string realmName, string oldGroupName, string newGroupName, string? description = null);
        Task<bool> UpdateUserPasswordAsync(string realmName, string userId, string newPassword, bool temporary = false);
        Task<bool> UpdateUserAsync(string realmName, string userId, UpdateUserRequest request);
        Task<bool> ValidateUserPasswordAsync(string realmName, string username, string password);
        Task<Dictionary<string, string>?> GetUserAttributesAsync(string realmName, string username);

        Task<KeycloakUserAttributeBag?> GetUserAttributeBagByIdAsync(string realmName, string userId);

        /// <summary>Sets or removes attributes without dropping the user's other attributes.</summary>
        Task<bool> MergeUserAttributesAsync(
            string realmName,
            string userId,
            IReadOnlyDictionary<string, string?> updates);

        Task<KeycloakRealmUserSnapshot?> GetRealmUserByUsernameAsync(
            string realmName,
            string username,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<KeycloakRealmUserSnapshot>> ListRealmUsersAsync(string realmName, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<KeycloakRealmGroupSnapshot>> ListRealmGroupsAsync(string realmName, CancellationToken cancellationToken = default);
        Task<IReadOnlyList<string>> GetUserGroupNamesAsync(string realmName, string userId, CancellationToken cancellationToken = default);

        /// <summary>
        /// Reads LDAP group membership into Keycloak, then imports LDAP users.
        /// <paramref name="fullUserSync"/> reads every user that matches the directory filter.
        /// Otherwise only users whose own directory record changed since the last cursor are read.
        /// Realms without an LDAP provider return without error.
        /// </summary>
        Task SyncLdapFederationAsync(string realmName, bool fullUserSync, CancellationToken cancellationToken = default);

        /// <summary>Keycloak/LDAP kullanıcı profil fotoğrafı (thumbnailPhoto vb.).</summary>
        Task<KeycloakUserPhotoData?> GetRealmUserPhotoAsync(
            string realmName,
            string keycloakUserId,
            CancellationToken cancellationToken = default);
    }

    public class RealmInfo
    {
        public string Name { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class KeycloakUserAttributeBag
    {
        public Dictionary<string, string> Attributes { get; set; } = new();
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Username { get; set; }
    }

    public class UserInfo
    {
        public string Id { get; set; } = string.Empty;
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class GroupInfo
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class ClientInfo
    {
        public string Id { get; set; } = string.Empty;
        public string ClientId { get; set; } = string.Empty;
        public string ClientSecret { get; set; } = string.Empty;
        public bool Enabled { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class CreateUserRequest
    {
        public string Username { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Password { get; set; } // Optional - user can set password via reset password
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Department { get; set; }
        public int Gender { get; set; } = 0; // 0: NotSpecified, 1: Male, 2: Female
        public string? PhoneNumber { get; set; }
        public string? PhotoUrl { get; set; }
        public List<string> Groups { get; set; } = new();
        public List<string> Roles { get; set; } = new();
    }

    public class UpdateUserRequest
    {
        public string? Username { get; set; }
        public string? Email { get; set; }
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? Title { get; set; }
        public string? Department { get; set; }
        public int? Gender { get; set; } // 0: NotSpecified, 1: Male, 2: Female
        public string? PhoneNumber { get; set; }
        public string? PhotoUrl { get; set; }
    }

    public class CreateGroupRequest
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public List<string> Permissions { get; set; } = new();
    }

    public class CreateClientRequest
    {
        public string ClientId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public bool Enabled { get; set; } = true;
        public bool DirectAccessGrantsEnabled { get; set; } = true;
        public bool ServiceAccountsEnabled { get; set; } = true;
    }

    public class KeycloakTokenResponse
    {
        public string AccessToken { get; set; } = string.Empty;
        public string RefreshToken { get; set; } = string.Empty;
        public int ExpiresIn { get; set; }
        public int RefreshExpiresIn { get; set; }
        public string TokenType { get; set; } = "Bearer";
        public string? Error { get; set; }
    }
}
