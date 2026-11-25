using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MngKeeper.Application.Interfaces;
using MngKeeper.Application.Helpers;
using MngKeeper.Application.Services;
using MngKeeper.Application.Directory;
using MngKeeper.Domain.Entities;
using MngKeeper.Domain.Enums;
using MngKeeper.Api.Attributes;
using MediatR;
using MngKeeper.Application.Features.Auth.Commands.GetToken;
using MngKeeper.Application.Features.Auth.Commands.RefreshToken;
using MngKeeper.Application.Mobile;

namespace MngKeeper.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly IKeycloakService _keycloakService;
    private readonly IUserRepository _userRepository;
    private readonly IDomainRepository _domainRepository;
    private readonly IPasswordResetTokenRepository _passwordResetTokenRepository;
    private readonly ITokenCredentialResolver _tokenCredentialResolver;
    private readonly IActiveDirectoryPasswordWriter _directoryPasswordWriter;
    private readonly IMediator _mediator;
    private readonly IMobileDeviceService _mobileDevices;
    private readonly ILogger<AuthController> _logger;

    public AuthController(
        IKeycloakService keycloakService,
        IUserRepository userRepository,
        IDomainRepository domainRepository,
        IPasswordResetTokenRepository passwordResetTokenRepository,
        ITokenCredentialResolver tokenCredentialResolver,
        IActiveDirectoryPasswordWriter directoryPasswordWriter,
        IMediator mediator,
        IMobileDeviceService mobileDevices,
        ILogger<AuthController> logger)
    {
        _keycloakService = keycloakService;
        _userRepository = userRepository;
        _domainRepository = domainRepository;
        _passwordResetTokenRepository = passwordResetTokenRepository;
        _tokenCredentialResolver = tokenCredentialResolver;
        _directoryPasswordWriter = directoryPasswordWriter;
        _mediator = mediator;
        _mobileDevices = mobileDevices;
        _logger = logger;
    }

    public sealed class MobileDeviceRequest
    {
        public string PublicKey { get; set; } = string.Empty;
    }

    [HttpPost("device")]
    [AuthenticatedAuthorization]
    public async Task<IActionResult> EnrollDevice([FromBody] MobileDeviceRequest request)
    {
        var claims = HttpContext.Items["TokenClaims"] as TokenClaims;
        if (claims == null)
        {
            return Unauthorized();
        }
        var result = await _mobileDevices.EnrollAsync(claims, request.PublicKey ?? string.Empty);
        return DeviceResult(result);
    }

    [HttpGet("device")]
    [AuthenticatedAuthorization]
    public async Task<IActionResult> DeviceStatus([FromQuery] string publicKey)
    {
        var claims = HttpContext.Items["TokenClaims"] as TokenClaims;
        if (claims == null)
        {
            return Unauthorized();
        }
        var result = await _mobileDevices.StatusAsync(claims, publicKey ?? string.Empty);
        return DeviceResult(result);
    }

    [HttpGet("modules")]
    [AuthenticatedAuthorization]
    public IActionResult Modules()
    {
        var claims = HttpContext.Items["TokenClaims"] as TokenClaims;
        if (claims == null)
        {
            return Unauthorized();
        }
        return Ok(new { modules = MobileModuleList.For(claims) });
    }

    private IActionResult DeviceResult(MobileDeviceResult result)
    {
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new { error = result.Error });
        }
        return Ok(new { status = result.Status, personName = result.PersonName, photoRequired = result.PhotoRequired });
    }

    /// <summary>
    /// Get authentication token for a user
    /// </summary>
    /// <param name="request">Login credentials</param>
    /// <returns>JWT token response</returns>
    [HttpPost("token")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetToken([FromBody] TokenRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Username) || 
                string.IsNullOrWhiteSpace(request.Password))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_request",
                    ErrorDescription = "Username and password are required"
                });
            }

            var resolved = await _tokenCredentialResolver.ResolveAsync(
                request.Username,
                request.Domain);

            if (!resolved.IsSuccess)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = resolved.ErrorCode ?? "invalid_request",
                    ErrorDescription = resolved.ErrorDescription ?? "Could not resolve domain and username"
                });
            }

            var domainName = resolved.DomainName;
            var username = resolved.Username;

            _logger.LogInformation("Token request for user: {Username} in domain: {Domain}",
                username, domainName);

            // Use GetTokenCommandHandler to get token with enhanced claims
            var getTokenCommand = new GetTokenCommand
            {
                Username = username,
                Password = request.Password,
                DomainName = domainName
            };

            var getTokenResponse = await _mediator.Send(getTokenCommand);

            if (!getTokenResponse.IsSuccess)
            {
                _logger.LogWarning("Token request failed for user: {Username} in domain: {Domain}. Error: {Error}", 
                    username, domainName, getTokenResponse.ErrorMessage);
                
                return Unauthorized(new ErrorResponse
                {
                    Error = "invalid_credentials",
                    ErrorDescription = getTokenResponse.ErrorMessage ?? "Invalid username or password"
                });
            }

            _logger.LogInformation("Token issued successfully for user: {Username} in domain: {Domain}", 
                username, domainName);

            return Ok(new TokenResponse
            {
                AccessToken = getTokenResponse.AccessToken,
                RefreshToken = getTokenResponse.RefreshToken,
                TokenType = getTokenResponse.TokenType,
                ExpiresIn = getTokenResponse.ExpiresIn,
                RefreshExpiresIn = getTokenResponse.RefreshExpiresIn
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing token request for user: {Username}", 
                request.Username);
            
            return StatusCode(500, new ErrorResponse
            {
                Error = "server_error",
                ErrorDescription = "An error occurred while processing your request"
            });
        }
    }

    /// <summary>
    /// Refresh an expired access token
    /// </summary>
    /// <param name="request">Refresh token request</param>
    /// <returns>New JWT token response</returns>
    [HttpPost("refresh")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(TokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> RefreshToken([FromBody] RefreshTokenRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken) || 
                string.IsNullOrWhiteSpace(request.Domain))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_request",
                    ErrorDescription = "Refresh token and domain are required"
                });
            }

            _logger.LogInformation("Refresh token request for domain: {Domain}", request.Domain);

            // Use RefreshTokenCommandHandler to get token with enhanced claims (including domain_name)
            var refreshTokenCommand = new RefreshTokenCommand
            {
                RefreshToken = request.RefreshToken,
                DomainName = request.Domain
            };

            var refreshTokenResponse = await _mediator.Send(refreshTokenCommand);

            if (!refreshTokenResponse.IsSuccess)
            {
                _logger.LogWarning("Token refresh failed for domain: {Domain}. Error: {Error}", 
                    request.Domain, refreshTokenResponse.ErrorMessage);
                
                return Unauthorized(new ErrorResponse
                {
                    Error = "invalid_token",
                    ErrorDescription = refreshTokenResponse.ErrorMessage ?? "Invalid or expired refresh token"
                });
            }

            _logger.LogInformation("Token refreshed successfully for domain: {Domain}", request.Domain);

            return Ok(new TokenResponse
            {
                AccessToken = refreshTokenResponse.AccessToken,
                RefreshToken = refreshTokenResponse.RefreshToken,
                TokenType = refreshTokenResponse.TokenType,
                ExpiresIn = refreshTokenResponse.ExpiresIn,
                RefreshExpiresIn = refreshTokenResponse.RefreshExpiresIn
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error refreshing token for domain: {Domain}", request.Domain);
            
            return StatusCode(500, new ErrorResponse
            {
                Error = "server_error",
                ErrorDescription = "An error occurred while processing your request"
            });
        }
    }

    /// <summary>
    /// Revoke a refresh token (logout)
    /// </summary>
    /// <param name="request">Revoke token request</param>
    /// <returns>Success status</returns>
    [HttpPost("revoke")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> RevokeToken([FromBody] RefreshTokenRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.RefreshToken) || 
                string.IsNullOrWhiteSpace(request.Domain))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_request",
                    ErrorDescription = "Refresh token and domain are required"
                });
            }

            _logger.LogInformation("Revoke token request for domain: {Domain}", request.Domain);

            var success = await _keycloakService.RevokeTokenAsync(
                request.Domain, 
                request.RefreshToken);

            if (!success)
            {
                _logger.LogWarning("Failed to revoke token for domain: {Domain}", request.Domain);
            }

            return Ok(new { message = "Token revoked successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error revoking token for domain: {Domain}", request.Domain);
            
            return StatusCode(500, new ErrorResponse
            {
                Error = "server_error",
                ErrorDescription = "An error occurred while processing your request"
            });
        }
    }

    /// <summary>
    /// Change password for authenticated user
    /// </summary>
    /// <param name="request">Change password request</param>
    /// <returns>Success status</returns>
    [HttpPost("change-password")]
    [AuthenticatedAuthorization]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.CurrentPassword) || 
                string.IsNullOrWhiteSpace(request.NewPassword))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_request",
                    ErrorDescription = "Current password and new password are required"
                });
            }

            // Get user info from token claims
            var claims = HttpContext.Items["TokenClaims"] as TokenClaims;
            if (claims == null || string.IsNullOrEmpty(claims.DomainName) || string.IsNullOrEmpty(claims.Username))
            {
                return Unauthorized(new ErrorResponse
                {
                    Error = "invalid_token",
                    ErrorDescription = "User information not found in token"
                });
            }

            _logger.LogInformation("Change password request for user: {Username} in domain: {Domain}", 
                claims.Username, claims.DomainName);

            // Validate new password strength
            var passwordValidation = PasswordValidator.ValidatePassword(request.NewPassword);
            if (!passwordValidation.IsValid)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_password",
                    ErrorDescription = passwordValidation.ErrorMessage ?? "Password does not meet requirements"
                });
            }

            // Validate current password
            var isCurrentPasswordValid = await _keycloakService.ValidateUserPasswordAsync(
                claims.DomainName, 
                claims.Username, 
                request.CurrentPassword);

            if (!isCurrentPasswordValid)
            {
                return Unauthorized(new ErrorResponse
                {
                    Error = "invalid_password",
                    ErrorDescription = "Current password is incorrect"
                });
            }

            // Get user from database to get Keycloak user ID
            var domain = await _domainRepository.GetByNameAsync(claims.DomainName);
            if (domain == null)
            {
                return Unauthorized(new ErrorResponse
                {
                    Error = "invalid_domain",
                    ErrorDescription = "Domain not found"
                });
            }

            var user = await _userRepository.GetByUsernameAsync(claims.Username, domain.Id);
            if (user == null)
            {
                return Unauthorized(new ErrorResponse
                {
                    Error = "user_not_found",
                    ErrorDescription = "User not found"
                });
            }

            var directoryWrite = await WriteDirectoryPasswordAsync(
                domain,
                user,
                request.NewPassword,
                request.CurrentPassword,
                reset: false);
            if (directoryWrite != null)
                return directoryWrite;

            var directoryUser = user.ProvisioningSource == UserProvisioningSource.Directory;
            var passwordUpdated = await _keycloakService.UpdateUserPasswordAsync(
                domain.RealmName,
                user.KeycloakUserId,
                request.NewPassword,
                temporary: false);

            if (!passwordUpdated && !directoryUser)
            {
                _logger.LogError("Failed to update password in Keycloak for user: {Username} in domain: {Domain}", 
                    claims.Username, claims.DomainName);
                
                return StatusCode(500, new ErrorResponse
                {
                    Error = "password_update_failed",
                    ErrorDescription = "Failed to update password. Please try again later."
                });
            }

            if (!passwordUpdated)
            {
                _logger.LogWarning(
                    "Active Directory password changed but Keycloak rejected the copy for user {Username}. Login uses the directory password.",
                    claims.Username);
            }

            _logger.LogInformation("Password changed successfully for user: {Username} in domain: {Domain}", 
                claims.Username, claims.DomainName);

            return Ok(new { message = "Password changed successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error changing password");
            
            return StatusCode(500, new ErrorResponse
            {
                Error = "server_error",
                ErrorDescription = "An error occurred while processing your request"
            });
        }
    }

    /// <summary>
    /// Reset password using reset token
    /// </summary>
    /// <param name="request">Reset password request</param>
    /// <returns>Success status</returns>
    [HttpPost("reset-password")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Token) || 
                string.IsNullOrWhiteSpace(request.NewPassword))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_request",
                    ErrorDescription = "Token and new password are required"
                });
            }

            _logger.LogInformation("Reset password request with token");

            // Validate new password strength
            var passwordValidation = PasswordValidator.ValidatePassword(request.NewPassword);
            if (!passwordValidation.IsValid)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_password",
                    ErrorDescription = passwordValidation.ErrorMessage ?? "Password does not meet requirements"
                });
            }

            // Validate token
            var isValid = await _passwordResetTokenRepository.IsTokenValidAsync(request.Token);
            if (!isValid)
            {
                return Unauthorized(new ErrorResponse
                {
                    Error = "invalid_token",
                    ErrorDescription = "Invalid or expired reset token"
                });
            }

            // Get token entity
            var tokenEntity = await _passwordResetTokenRepository.GetByTokenAsync(request.Token);
            if (tokenEntity == null)
            {
                return Unauthorized(new ErrorResponse
                {
                    Error = "invalid_token",
                    ErrorDescription = "Reset token not found"
                });
            }

            // Get domain
            var domain = await _domainRepository.GetByIdAsync(tokenEntity.DomainId);
            if (domain == null)
            {
                return Unauthorized(new ErrorResponse
                {
                    Error = "invalid_domain",
                    ErrorDescription = "Domain not found"
                });
            }

            // Get user
            var user = await _userRepository.GetByIdAsync(tokenEntity.UserId, tokenEntity.DomainId);
            if (user == null)
            {
                return Unauthorized(new ErrorResponse
                {
                    Error = "user_not_found",
                    ErrorDescription = "User not found"
                });
            }

            var directoryWrite = await WriteDirectoryPasswordAsync(
                domain,
                user,
                request.NewPassword,
                currentPassword: null,
                reset: true);
            if (directoryWrite != null)
                return directoryWrite;

            var directoryUser = user.ProvisioningSource == UserProvisioningSource.Directory;
            var passwordUpdated = await _keycloakService.UpdateUserPasswordAsync(
                domain.RealmName,
                user.KeycloakUserId,
                request.NewPassword,
                temporary: false);

            if (!passwordUpdated && !directoryUser)
            {
                _logger.LogError("Failed to update password in Keycloak for user: {UserId} in domain: {Domain}", 
                    user.Id, domain.Name);
                
                return StatusCode(500, new ErrorResponse
                {
                    Error = "password_update_failed",
                    ErrorDescription = "Failed to update password. Please try again later."
                });
            }

            if (!passwordUpdated)
            {
                _logger.LogWarning(
                    "Active Directory password reset but Keycloak rejected the copy for user {UserId}. Login uses the directory password.",
                    user.Id);
            }

            await _passwordResetTokenRepository.MarkTokenAsUsedAsync(request.Token);

            _logger.LogInformation("Password reset successfully for user: {UserId} in domain: {Domain}", 
                user.Id, domain.Name);

            return Ok(new { message = "Password reset successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting password");
            
            return StatusCode(500, new ErrorResponse
            {
                Error = "server_error",
                ErrorDescription = "An error occurred while processing your request"
            });
        }
    }

    /// <summary>
    /// Create password reset token for testing (Admin only)
    /// </summary>
    /// <param name="request">Create reset token request</param>
    /// <returns>Reset token</returns>
    [HttpPost("create-reset-token")]
    [AdminAuthorization]
    [ProducesResponseType(typeof(CreateResetTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> CreateResetToken([FromBody] CreateResetTokenRequest request)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Domain))
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_request",
                    ErrorDescription = "Username and domain are required"
                });
            }

            _logger.LogInformation("Creating reset token for user: {Username} in domain: {Domain}", 
                request.Username, request.Domain);

            // Get domain
            var domain = await _domainRepository.GetByNameAsync(request.Domain);
            if (domain == null)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "invalid_domain",
                    ErrorDescription = "Domain not found"
                });
            }

            // Get user
            var user = await _userRepository.GetByUsernameAsync(request.Username, domain.Id);
            if (user == null)
            {
                return BadRequest(new ErrorResponse
                {
                    Error = "user_not_found",
                    ErrorDescription = "User not found"
                });
            }

            // Generate secure random token
            var tokenBytes = new byte[32];
            using (var rng = System.Security.Cryptography.RandomNumberGenerator.Create())
            {
                rng.GetBytes(tokenBytes);
            }
            // Convert to Base64Url (URL-safe base64)
            var base64Token = Convert.ToBase64String(tokenBytes);
            var token = base64Token.TrimEnd('=').Replace('+', '-').Replace('/', '_');

            // Create token entity
            var resetToken = new MngKeeper.Domain.Entities.PasswordResetToken
            {
                Token = token,
                UserId = user.Id,
                DomainId = domain.Id,
                ExpiresAt = DateTime.UtcNow.AddHours(request.ExpirationHours ?? 1), // Default 1 hour
                IsUsed = false,
                CreatedAt = DateTime.UtcNow,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString()
            };

            // Save token
            await _passwordResetTokenRepository.AddAsync(resetToken);

            _logger.LogInformation("Reset token created successfully for user: {Username} in domain: {Domain}", 
                request.Username, request.Domain);

            return Ok(new CreateResetTokenResponse
            {
                Token = token,
                ExpiresAt = resetToken.ExpiresAt,
                UserId = user.Id,
                Username = user.Username
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating reset token");
            
            return StatusCode(500, new ErrorResponse
            {
                Error = "server_error",
                ErrorDescription = "An error occurred while processing your request"
            });
        }
    }

    /// <summary>
    /// Directory users write Active Directory before Keycloak.
    /// A failure here leaves Keycloak and the reset token unchanged.
    /// Local users skip this step.
    /// </summary>
    private async Task<IActionResult?> WriteDirectoryPasswordAsync(
        MngKeeper.Domain.Entities.Domain domain,
        MngKeeper.Domain.Entities.User user,
        string newPassword,
        string? currentPassword,
        bool reset)
    {
        if (user.ProvisioningSource != UserProvisioningSource.Directory)
            return null;

        var enabled = reset
            ? DirectoryPasswordPolicy.IsAdminResetEnabled(domain.Settings)
            : DirectoryPasswordPolicy.IsAdWriteEnabled(domain.Settings);
        if (!enabled)
        {
            return BadRequest(new ErrorResponse
            {
                Error = "password_change_disabled",
                ErrorDescription = reset
                    ? "Directory password reset stays with the directory administrator."
                    : "Directory users cannot change a password until the domain writes passwords to Active Directory."
            });
        }

        try
        {
            if (reset)
                await _directoryPasswordWriter.ResetPasswordAsync(domain, user.Username, newPassword);
            else
                await _directoryPasswordWriter.ChangeOwnPasswordAsync(
                    domain,
                    user.Username,
                    currentPassword ?? string.Empty,
                    newPassword);

            return null;
        }
        catch (DirectoryPasswordException ex)
        {
            return BadRequest(new ErrorResponse
            {
                Error = ex.Code,
                ErrorDescription = ex.Message
            });
        }
    }
}

// DTOs
public class TokenRequest
{
    public string Username { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
    public string? Domain { get; set; } // Optional: can be parsed from username if format is "domain@username"
}

public class RefreshTokenRequest
{
    public string RefreshToken { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
}

public class TokenResponse
{
    public string AccessToken { get; set; } = string.Empty;
    public string RefreshToken { get; set; } = string.Empty;
    public string TokenType { get; set; } = "Bearer";
    public int ExpiresIn { get; set; }
    public int RefreshExpiresIn { get; set; }
}

public class ErrorResponse
{
    public string Error { get; set; } = string.Empty;
    public string ErrorDescription { get; set; } = string.Empty;
}

public class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class ResetPasswordRequest
{
    public string Token { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
}

public class CreateResetTokenRequest
{
    public string Username { get; set; } = string.Empty;
    public string Domain { get; set; } = string.Empty;
    public int? ExpirationHours { get; set; } = 1; // Default 1 hour
}

public class CreateResetTokenResponse
{
    public string Token { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string Username { get; set; } = string.Empty;
}
