using System.Text.Json;
using Microsoft.Extensions.Logging;
using MngKeeper.Application.Interfaces;

namespace MngKeeper.Infrastructure.Services
{
    public class JwtTokenParserService : IJwtTokenParserService
    {
        private readonly ILogger<JwtTokenParserService> _logger;

        public JwtTokenParserService(ILogger<JwtTokenParserService> logger)
        {
            _logger = logger;
        }

        public TokenClaims? ParseToken(string token)
        {
            try
            {
                _logger.LogInformation("Parsing JWT token");
                
                var tokenParts = token.Split('.');
                if (tokenParts.Length != 3)
                {
                    _logger.LogWarning("Invalid JWT token format");
                    return null;
                }

                var payload = DecodeJwtPart(tokenParts[1]);
                var payloadJson = JsonSerializer.Deserialize<JsonElement>(payload);
                
                var claims = new TokenClaims();
                
                // Extract standard claims
                if (payloadJson.TryGetProperty("sub", out var subjectElement))
                    claims.UserId = subjectElement.GetString();

                if (payloadJson.TryGetProperty("preferred_username", out var usernameElement))
                    claims.Username = usernameElement.GetString();
                
                if (payloadJson.TryGetProperty("email", out var emailElement))
                    claims.Email = emailElement.GetString();
                
                // Extract custom domain claims
                if (payloadJson.TryGetProperty("domain_id", out var domainIdElement))
                    claims.DomainId = domainIdElement.GetString();
                
                if (payloadJson.TryGetProperty("domain_name", out var domainNameElement))
                    claims.DomainName = domainNameElement.GetString();
                
                if (payloadJson.TryGetProperty("domain_realm", out var domainRealmElement))
                    claims.DomainRealm = domainRealmElement.GetString();

                if (payloadJson.TryGetProperty("mng_person_id", out var mngPersonIdElement))
                    claims.MngPersonId = mngPersonIdElement.GetString();
                
                // Check for isAdmin in both camelCase and snake_case
                if (payloadJson.TryGetProperty("isAdmin", out var isAdminElementCamel))
                    claims.IsAdmin = isAdminElementCamel.GetBoolean();
                else if (payloadJson.TryGetProperty("is_admin", out var isAdminElementSnake))
                    claims.IsAdmin = isAdminElementSnake.GetBoolean();
                
                // Check for isManager in both camelCase and snake_case
                if (payloadJson.TryGetProperty("isManager", out var isManagerElementCamel))
                    claims.IsManager = isManagerElementCamel.GetBoolean();
                else if (payloadJson.TryGetProperty("is_manager", out var isManagerElementSnake))
                    claims.IsManager = isManagerElementSnake.GetBoolean();
                
                // Extract user_groups claim (array of strings)
                if (payloadJson.TryGetProperty("user_groups", out var userGroupsElement))
                {
                    if (userGroupsElement.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var groupElement in userGroupsElement.EnumerateArray())
                        {
                            if (groupElement.ValueKind == JsonValueKind.String)
                            {
                                var groupName = groupElement.GetString();
                                if (!string.IsNullOrEmpty(groupName))
                                {
                                    claims.Groups.Add(groupName);
                                }
                            }
                        }
                    }
                }
                
                _logger.LogInformation("Token parsed successfully for user: {Username}, domain: {DomainName}, isAdmin: {IsAdmin}, isManager: {IsManager}, groups: {Groups}", 
                    claims.Username, claims.DomainName, claims.IsAdmin, claims.IsManager, string.Join(", ", claims.Groups));
                
                return claims;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error parsing JWT token");
                return null;
            }
        }

        private string DecodeJwtPart(string part)
        {
            var padding = 4 - (part.Length % 4);
            if (padding != 4)
            {
                part += new string('=', padding);
            }
            var bytes = Convert.FromBase64String(part.Replace('-', '+').Replace('_', '/'));
            return System.Text.Encoding.UTF8.GetString(bytes);
        }
    }
}
