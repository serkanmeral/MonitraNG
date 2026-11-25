using MongoDB.Driver;
using MngKeeper.Application.Common;
using MngKeeper.Application.Interfaces;
using MngKeeper.Domain.Entities;
using MngKeeper.Application.Directory;
using MngKeeper.Domain.Enums;
using MngKeeper.Application.Common.DTOs;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;

namespace MngKeeper.Infrastructure.Persistence.Repositories
{
    public class UserRepository : IUserRepository
    {
        private readonly IMongoClient _mongoClient;
        private readonly IDomainRepository _domainRepository;
        private readonly IGroupRepository _groupRepository;
        private readonly ILogger<UserRepository> _logger;

        public UserRepository(
            IMongoClient mongoClient,
            IDomainRepository domainRepository,
            IGroupRepository groupRepository,
            ILogger<UserRepository> logger)
        {
            _mongoClient = mongoClient;
            _domainRepository = domainRepository;
            _groupRepository = groupRepository;
            _logger = logger;
        }

        private async Task<IMongoCollection<BsonDocument>> GetCollectionAsync(string domainId)
        {
            var domain = await _domainRepository.GetByIdAsync(domainId);
            if (domain == null)
            {
                throw new InvalidOperationException($"Domain not found: {domainId}");
            }
            var database = _mongoClient.GetDatabase(domain.DatabaseName);
            return database.GetCollection<BsonDocument>("@users");
        }

        private User? MapBsonDocumentToUser(BsonDocument? doc)
        {
            if (doc == null) return null;
            
            // Get ID from __dataId if exists, otherwise from _id
            var idValue = doc.Contains("__dataId") ? doc["__dataId"] : doc["_id"];
            var id = idValue.IsObjectId ? idValue.AsObjectId.ToString() : idValue.ToString();
            
            return new User
            {
                Id = id,
                DomainId = doc.GetValue("domainId", "").AsString,
                KeycloakUserId = doc.GetValue("keycloakUserId", "").AsString,
                Username = doc.GetValue("username", "").AsString,
                Email = doc.Contains("email") && !doc["email"].IsBsonNull && doc["email"].IsString
                    ? doc["email"].AsString
                    : null,
                FirstName = doc.GetValue("firstName", "").AsString,
                LastName = doc.GetValue("lastName", "").AsString,
                Title = doc.Contains("title") && !doc["title"].IsBsonNull ? doc["title"].AsString : null,
                Department = doc.Contains("department") && !doc["department"].IsBsonNull ? doc["department"].AsString : null,
                Gender = doc.Contains("gender") && !doc["gender"].IsBsonNull ? (Gender)doc["gender"].AsInt32 : Gender.NotSpecified,
                PhoneNumber = doc.Contains("phoneNumber") && !doc["phoneNumber"].IsBsonNull ? doc["phoneNumber"].AsString : null,
                TelegramUsername = doc.Contains("telegramUsername") && !doc["telegramUsername"].IsBsonNull ? doc["telegramUsername"].AsString : null,
                TelegramChatId = doc.Contains("telegramChatId") && !doc["telegramChatId"].IsBsonNull ? doc["telegramChatId"].AsString : null,
                TelegramLinkedAt = doc.Contains("telegramLinkedAt") && !doc["telegramLinkedAt"].IsBsonNull ? doc["telegramLinkedAt"].ToUniversalTime() : null,
                PhotoUrl = doc.Contains("photoUrl") && !doc["photoUrl"].IsBsonNull ? doc["photoUrl"].AsString : null,
                PhotoSource = doc.Contains("photoSource") && !doc["photoSource"].IsBsonNull
                    ? (UserPhotoSource)doc["photoSource"].AsInt32
                    : UserPhotoSource.None,
                DirectoryPhotoHash = doc.Contains("directoryPhotoHash") && !doc["directoryPhotoHash"].IsBsonNull
                    ? doc["directoryPhotoHash"].AsString
                    : null,
                IsActive = doc.GetValue("isActive", true).AsBoolean,
                IncludeInApplication = ApplicationScopeDefaults.ResolveFromDocument(doc),
                Groups = doc.GetValue("groups", new BsonArray()).AsBsonArray.Select(x => x.AsString).ToList(),
                Roles = doc.GetValue("roles", new BsonArray()).AsBsonArray.Select(x => x.AsString).ToList(),
                CreatedAt = doc.GetValue("createdAt", DateTime.UtcNow).ToUniversalTime(),
                LastLoginAt = doc.GetValue("lastLoginAt", BsonNull.Value).IsBsonNull ? null : doc.GetValue("lastLoginAt").ToUniversalTime(),
                CreatedBy = doc.GetValue("createdBy", "").AsString,
                UpdatedAt = doc.GetValue("updatedAt", BsonNull.Value).IsBsonNull ? null : doc.GetValue("updatedAt").ToUniversalTime(),
                UpdatedBy = doc.GetValue("updatedBy", BsonNull.Value).IsBsonNull ? null : doc.GetValue("updatedBy").AsString,
                ProvisioningSource = doc.Contains("provisioningSource") && !doc["provisioningSource"].IsBsonNull
                    ? (UserProvisioningSource)doc["provisioningSource"].AsInt32
                    : UserProvisioningSource.Local,
                DirectorySyncedAt = doc.Contains("directorySyncedAt") && !doc["directorySyncedAt"].IsBsonNull
                    ? doc["directorySyncedAt"].ToUniversalTime()
                    : null,
                MobileApprovedKey = OptionalString(doc, "mobileApprovedKey"),
                MobilePendingKey = OptionalString(doc, "mobilePendingKey"),
                MobileDisplayName = OptionalString(doc, "mobileDisplayName"),
                MobilePhotoRequired = doc.Contains("mobilePhotoRequired") && !doc["mobilePhotoRequired"].IsBsonNull && doc["mobilePhotoRequired"].AsBoolean
            };
        }

        public async Task<User?> GetByIdAsync(string id)
        {
            // This method requires domainId, but we don't have it here
            // This should not be used directly - use GetByIdAsync(string id, string domainId) instead
            throw new NotImplementedException("GetByIdAsync(string id) requires domainId. Use GetByIdAsync(string id, string domainId) instead.");
        }

        public async Task<User?> GetByIdAsync(string id, string domainId)
        {
            try
            {
                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.Eq("__dataId", id);
                var doc = await collection.Find(filter).FirstOrDefaultAsync();
                return MapBsonDocumentToUser(doc);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user by id: {Id}, domainId: {DomainId}", id, domainId);
                return null;
            }
        }

        public async Task<User?> GetByKeycloakUserIdAsync(string keycloakUserId, string domainId)
        {
            var kid = (keycloakUserId ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(kid))
                return null;
            try
            {
                var collection = await GetCollectionAsync(domainId);
                // Tenant veritabanı zaten domain ile seçilir; __dataId araması gibi yalnızca keycloakUserId.
                var filter = Builders<BsonDocument>.Filter.Eq("keycloakUserId", kid);
                var doc = await collection.Find(filter).FirstOrDefaultAsync();
                return MapBsonDocumentToUser(doc);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user by keycloakUserId: {KeycloakUserId}, domainId: {DomainId}", kid, domainId);
                return null;
            }
        }

        public async Task<IEnumerable<User>> GetByIdsAsync(IEnumerable<string> ids, string domainId)
        {
            try
            {
                var list = (ids ?? Enumerable.Empty<string>())
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.Ordinal)
                    .ToList();
                if (list.Count == 0)
                    return Enumerable.Empty<User>();

                var collection = await GetCollectionAsync(domainId);
                var f = Builders<BsonDocument>.Filter;
                // MO'dan gelen id'ler ya Keeper __dataId ya da Keycloak sub olabilir; ikisini tek sorguda kapsa.
                var filter = f.Or(f.In("__dataId", list), f.In("keycloakUserId", list));
                var docs = await collection.Find(filter).ToListAsync();
                return docs.Select(doc => MapBsonDocumentToUser(doc)).Where(u => u != null).Cast<User>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting users by ids, domainId: {DomainId}", domainId);
                return Enumerable.Empty<User>();
            }
        }

        public async Task<IEnumerable<User>> GetAllAsync()
        {
            // This method requires domainId - should not be used
            throw new NotImplementedException("GetAllAsync() requires domainId. Use GetByDomainIdAsync(string domainId) instead.");
        }

        public async Task<IEnumerable<User>> GetByFilterAsync(Func<User, bool> filter)
        {
            // This method requires domainId - should not be used
            throw new NotImplementedException("GetByFilterAsync() requires domainId.");
        }

        public async Task<User> AddAsync(User entity)
        {
            try
            {
                var collection = await GetCollectionAsync(entity.DomainId);
                
                // Convert User entity to BsonDocument and add __dataId field for DataGateway compatibility
                var document = new BsonDocument
                {
                    ["_id"] = MongoDB.Bson.ObjectId.Parse(entity.Id),
                    ["__dataId"] = entity.Id, // Required for DataGateway @users collection
                    ["domainId"] = entity.DomainId,
                    ["keycloakUserId"] = entity.KeycloakUserId,
                    ["username"] = entity.Username,
                    ["firstName"] = entity.FirstName,
                    ["lastName"] = entity.LastName,
                    ["title"] = string.IsNullOrEmpty(entity.Title) ? BsonNull.Value : entity.Title,
                    ["department"] = string.IsNullOrEmpty(entity.Department) ? BsonNull.Value : entity.Department,
                    ["gender"] = (int)entity.Gender,
                    ["phoneNumber"] = string.IsNullOrEmpty(entity.PhoneNumber) ? BsonNull.Value : entity.PhoneNumber,
                    ["telegramUsername"] = string.IsNullOrEmpty(entity.TelegramUsername) ? BsonNull.Value : entity.TelegramUsername,
                    ["telegramChatId"] = string.IsNullOrEmpty(entity.TelegramChatId) ? BsonNull.Value : entity.TelegramChatId,
                    ["telegramLinkedAt"] = entity.TelegramLinkedAt.HasValue ? entity.TelegramLinkedAt.Value : BsonNull.Value,
                    ["photoUrl"] = string.IsNullOrEmpty(entity.PhotoUrl) ? BsonNull.Value : entity.PhotoUrl,
                    ["photoSource"] = (int)entity.PhotoSource,
                    ["directoryPhotoHash"] = string.IsNullOrEmpty(entity.DirectoryPhotoHash) ? BsonNull.Value : entity.DirectoryPhotoHash,
                    ["isActive"] = entity.IsActive,
                    ["includeInApplication"] = entity.IncludeInApplication,
                    ["groups"] = new BsonArray(entity.Groups ?? new List<string>()),
                    ["roles"] = new BsonArray(entity.Roles ?? new List<string>()),
                    ["createdAt"] = entity.CreatedAt,
                    ["lastLoginAt"] = entity.LastLoginAt.HasValue ? entity.LastLoginAt.Value : BsonNull.Value,
                    ["createdBy"] = entity.CreatedBy,
                    ["updatedAt"] = entity.UpdatedAt.HasValue ? entity.UpdatedAt.Value : BsonNull.Value,
                    ["updatedBy"] = string.IsNullOrEmpty(entity.UpdatedBy) ? BsonNull.Value : entity.UpdatedBy,
                    ["provisioningSource"] = (int)entity.ProvisioningSource,
                    ["directorySyncedAt"] = entity.DirectorySyncedAt.HasValue ? entity.DirectorySyncedAt.Value : BsonNull.Value,
                    ["mobileApprovedKey"] = OptionalValue(entity.MobileApprovedKey),
                    ["mobilePendingKey"] = OptionalValue(entity.MobilePendingKey),
                    ["mobileDisplayName"] = OptionalValue(entity.MobileDisplayName),
                    ["mobilePhotoRequired"] = entity.MobilePhotoRequired
                };
                WriteEmailField(document, entity.Email);
                
                await collection.InsertOneAsync(document);
                _logger.LogDebug("User added successfully to domain database: {UserId}, DomainId: {DomainId}", entity.Id, entity.DomainId);
                return entity;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error adding user: {UserId}, DomainId: {DomainId}", entity.Id, entity.DomainId);
                throw;
            }
        }

        public async Task<User> UpdateAsync(User entity)
        {
            try
            {
                var collection = await GetCollectionAsync(entity.DomainId);
                var filter = Builders<BsonDocument>.Filter.Eq("__dataId", entity.Id);
                
                var document = new BsonDocument
                {
                    ["_id"] = MongoDB.Bson.ObjectId.Parse(entity.Id),
                    ["__dataId"] = entity.Id,
                    ["domainId"] = entity.DomainId,
                    ["keycloakUserId"] = entity.KeycloakUserId,
                    ["username"] = entity.Username,
                    ["firstName"] = entity.FirstName,
                    ["lastName"] = entity.LastName,
                    ["title"] = string.IsNullOrEmpty(entity.Title) ? BsonNull.Value : entity.Title,
                    ["department"] = string.IsNullOrEmpty(entity.Department) ? BsonNull.Value : entity.Department,
                    ["gender"] = (int)entity.Gender,
                    ["phoneNumber"] = string.IsNullOrEmpty(entity.PhoneNumber) ? BsonNull.Value : entity.PhoneNumber,
                    ["telegramUsername"] = string.IsNullOrEmpty(entity.TelegramUsername) ? BsonNull.Value : entity.TelegramUsername,
                    ["telegramChatId"] = string.IsNullOrEmpty(entity.TelegramChatId) ? BsonNull.Value : entity.TelegramChatId,
                    ["telegramLinkedAt"] = entity.TelegramLinkedAt.HasValue ? entity.TelegramLinkedAt.Value : BsonNull.Value,
                    ["photoUrl"] = string.IsNullOrEmpty(entity.PhotoUrl) ? BsonNull.Value : entity.PhotoUrl,
                    ["photoSource"] = (int)entity.PhotoSource,
                    ["directoryPhotoHash"] = string.IsNullOrEmpty(entity.DirectoryPhotoHash) ? BsonNull.Value : entity.DirectoryPhotoHash,
                    ["isActive"] = entity.IsActive,
                    ["includeInApplication"] = entity.IncludeInApplication,
                    ["groups"] = new BsonArray(entity.Groups ?? new List<string>()),
                    ["roles"] = new BsonArray(entity.Roles ?? new List<string>()),
                    ["createdAt"] = entity.CreatedAt,
                    ["lastLoginAt"] = entity.LastLoginAt.HasValue ? entity.LastLoginAt.Value : BsonNull.Value,
                    ["createdBy"] = entity.CreatedBy,
                    ["updatedAt"] = entity.UpdatedAt.HasValue ? entity.UpdatedAt.Value : BsonNull.Value,
                    ["updatedBy"] = string.IsNullOrEmpty(entity.UpdatedBy) ? BsonNull.Value : entity.UpdatedBy,
                    ["provisioningSource"] = (int)entity.ProvisioningSource,
                    ["directorySyncedAt"] = entity.DirectorySyncedAt.HasValue ? entity.DirectorySyncedAt.Value : BsonNull.Value,
                    ["mobileApprovedKey"] = OptionalValue(entity.MobileApprovedKey),
                    ["mobilePendingKey"] = OptionalValue(entity.MobilePendingKey),
                    ["mobileDisplayName"] = OptionalValue(entity.MobileDisplayName),
                    ["mobilePhotoRequired"] = entity.MobilePhotoRequired
                };
                WriteEmailField(document, entity.Email);
                
                var options = new ReplaceOptions { IsUpsert = true };
                await collection.ReplaceOneAsync(filter, document, options);
                _logger.LogDebug("User updated successfully: {Id}, DomainId: {DomainId}", entity.Id, entity.DomainId);
                return entity;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating user: {Id}, DomainId: {DomainId}", entity.Id, entity.DomainId);
                throw;
            }
        }

        public async Task<bool> DeleteAsync(string id)
        {
            // This method requires domainId - use DeleteAsync(string id, string domainId) instead
            throw new NotImplementedException("DeleteAsync(string id) requires domainId. Use DeleteAsync(string id, string domainId) instead.");
        }

        public async Task<bool> DeleteAsync(string id, string domainId)
        {
            try
            {
                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.Eq("__dataId", id);
                var result = await collection.DeleteOneAsync(filter);
                _logger.LogDebug("User deleted successfully: {Id}, DomainId: {DomainId}", id, domainId);
                return result.DeletedCount > 0;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting user: {Id}, DomainId: {DomainId}", id, domainId);
                return false;
            }
        }

        public async Task<bool> ExistsAsync(string id)
        {
            // This method requires domainId - use ExistsAsync(string id, string domainId) instead
            throw new NotImplementedException("ExistsAsync(string id) requires domainId. Use ExistsAsync(string id, string domainId) instead.");
        }

        public async Task<bool> ExistsAsync(string id, string domainId)
        {
            try
            {
                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.Eq("__dataId", id);
                return await collection.Find(filter).AnyAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking user existence: {Id}, DomainId: {DomainId}", id, domainId);
                return false;
            }
        }

        public async Task<User?> GetByEmailAsync(string email, string domainId)
        {
            try
            {
                var normalized = UserEmailHelper.NormalizeForStorage(email);
                if (normalized == null)
                    return null;

                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.Eq("email", normalized);
                var doc = await collection.Find(filter).FirstOrDefaultAsync();
                return MapBsonDocumentToUser(doc);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user by email: {Email}, DomainId: {DomainId}", email, domainId);
                return null;
            }
        }

        public async Task<User?> GetByUsernameAsync(string username, string domainId)
        {
            try
            {
                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.Eq("username", username);
                var doc = await collection.Find(filter).FirstOrDefaultAsync();
                return MapBsonDocumentToUser(doc);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting user by username: {Username}, DomainId: {DomainId}", username, domainId);
                return null;
            }
        }

        public async Task<IEnumerable<User>> GetByGroupIdAsync(string groupId, string domainId)
        {
            try
            {
                // Get group by ID to get the group name (User.Groups stores group names, not IDs)
                var group = await _groupRepository.GetByIdAsync(groupId, domainId);
                if (group == null)
                {
                    _logger.LogWarning("Group not found: {GroupId}, DomainId: {DomainId}", groupId, domainId);
                    return Enumerable.Empty<User>();
                }

                // Filter users by group name (User.Groups contains group names)
                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.AnyEq("groups", group.Name);
                var docs = await collection.Find(filter).ToListAsync();
                return docs.Select(doc => MapBsonDocumentToUser(doc)).Where(u => u != null).Cast<User>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting users by group id: {GroupId}, DomainId: {DomainId}", groupId, domainId);
                return Enumerable.Empty<User>();
            }
        }

        public async Task<bool> ExistsByEmailAsync(string email, string domainId)
        {
            try
            {
                var normalized = UserEmailHelper.NormalizeForStorage(email);
                if (normalized == null)
                    return false;

                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.Eq("email", normalized);
                return await collection.Find(filter).AnyAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking user existence by email: {Email}, DomainId: {DomainId}", email, domainId);
                return false;
            }
        }

        public async Task<bool> ExistsByUsernameAsync(string username, string domainId)
        {
            try
            {
                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.Eq("username", username);
                return await collection.Find(filter).AnyAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error checking user existence by username: {Username}, DomainId: {DomainId}", username, domainId);
                return false;
            }
        }

        public async Task<IEnumerable<User>> GetByDomainIdAsync(string domainId)
        {
            try
            {
                var collection = await GetCollectionAsync(domainId);
                var filter = Builders<BsonDocument>.Filter.Eq("domainId", domainId);
                var docs = await collection.Find(filter).ToListAsync();
                return docs.Select(doc => MapBsonDocumentToUser(doc)).Where(u => u != null).Cast<User>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting users by domain id: {DomainId}", domainId);
                return Enumerable.Empty<User>();
            }
        }

        public async Task<IEnumerable<User>> GetAllByDomainIdAsync(
            string domainId,
            string? searchTerm = null,
            bool? isActive = null,
            bool? includeInApplication = null,
            string? sortBy = null,
            string? sortOrder = null,
            UserProvisioningSource? provisioningSource = null,
            string? groupId = null,
            string? groupIds = null)
        {
            try
            {
                var collection = await GetCollectionAsync(domainId);
                var filter = await BuildUserListFilterAsync(
                    domainId,
                    searchTerm,
                    isActive,
                    includeInApplication,
                    provisioningSource,
                    groupId,
                    groupIds);

                // Build sort definition
                var sortBuilder = Builders<BsonDocument>.Sort;
                SortDefinition<BsonDocument>? sortDefinition = null;
                
                if (!string.IsNullOrWhiteSpace(sortBy))
                {
                    var isAscending = string.IsNullOrWhiteSpace(sortOrder) || 
                                     sortOrder.Equals("asc", StringComparison.OrdinalIgnoreCase);
                    
                    sortDefinition = isAscending 
                        ? sortBuilder.Ascending(sortBy)
                        : sortBuilder.Descending(sortBy);
                }

                // Apply sorting and get all results (no pagination)
                var findQuery = collection.Find(filter);
                
                if (sortDefinition != null)
                {
                    findQuery = findQuery.Sort(sortDefinition);
                }
                
                var docs = await findQuery.ToListAsync();

                return docs.Select(doc => MapBsonDocumentToUser(doc)).Where(u => u != null).Cast<User>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting all users by domain id: {DomainId}", domainId);
                return Enumerable.Empty<User>();
            }
        }

        public async Task<QueryResult<User>> GetByDomainIdWithPaginationAsync(
            string domainId,
            int page,
            int pageSize,
            string? searchTerm = null,
            bool? isActive = null,
            bool? includeInApplication = null,
            string? sortBy = null,
            string? sortOrder = null,
            UserProvisioningSource? provisioningSource = null,
            string? groupId = null,
            string? groupIds = null)
        {
            try
            {
                var collection = await GetCollectionAsync(domainId);
                var filter = await BuildUserListFilterAsync(
                    domainId,
                    searchTerm,
                    isActive,
                    includeInApplication,
                    provisioningSource,
                    groupId,
                    groupIds);

                // Get total count
                var totalCount = await collection.CountDocumentsAsync(filter);

                // Build sort definition
                var sortBuilder = Builders<BsonDocument>.Sort;
                SortDefinition<BsonDocument>? sortDefinition = null;
                
                if (!string.IsNullOrWhiteSpace(sortBy))
                {
                    var isAscending = string.IsNullOrWhiteSpace(sortOrder) || 
                                     sortOrder.Equals("asc", StringComparison.OrdinalIgnoreCase);
                    
                    sortDefinition = isAscending 
                        ? sortBuilder.Ascending(sortBy)
                        : sortBuilder.Descending(sortBy);
                }

                // Apply pagination and sorting
                var skip = (page - 1) * pageSize;
                var findQuery = collection.Find(filter);
                
                if (sortDefinition != null)
                {
                    findQuery = findQuery.Sort(sortDefinition);
                }
                
                var docs = await findQuery
                    .Skip(skip)
                    .Limit(pageSize)
                    .ToListAsync();

                var users = docs.Select(doc => MapBsonDocumentToUser(doc)).Where(u => u != null).Cast<User>();

                return new QueryResult<User>
                {
                    Items = users,
                    TotalCount = (int)totalCount,
                    Page = page,
                    PageSize = pageSize
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting users by domain id with pagination: {DomainId}", domainId);
                return new QueryResult<User>
                {
                    Items = Enumerable.Empty<User>(),
                    TotalCount = 0,
                    Page = page,
                    PageSize = pageSize
                };
            }
        }

        private async Task<FilterDefinition<BsonDocument>> BuildUserListFilterAsync(
            string domainId,
            string? searchTerm,
            bool? isActive,
            bool? includeInApplication,
            UserProvisioningSource? provisioningSource,
            string? groupId,
            string? groupIds)
        {
            var filterBuilder = Builders<BsonDocument>.Filter;
            var filter = filterBuilder.Eq("domainId", domainId);

            if (!string.IsNullOrWhiteSpace(searchTerm))
            {
                var searchFilter = filterBuilder.Or(
                    filterBuilder.Regex("username", new BsonRegularExpression(searchTerm, "i")),
                    filterBuilder.Regex("email", new BsonRegularExpression(searchTerm, "i")),
                    filterBuilder.Regex("firstName", new BsonRegularExpression(searchTerm, "i")),
                    filterBuilder.Regex("lastName", new BsonRegularExpression(searchTerm, "i"))
                );
                filter &= searchFilter;
            }

            if (isActive.HasValue)
            {
                filter &= filterBuilder.Eq("isActive", isActive.Value);
            }

            if (includeInApplication.HasValue)
            {
                filter &= ApplicationScopeMongoFilters.IncludeInApplicationEquals(includeInApplication.Value);
            }

            if (provisioningSource.HasValue)
            {
                filter &= ProvisioningSourceMongoFilters.Equals(filterBuilder, provisioningSource.Value);
            }

            var groupIdList = new List<string>();
            if (!string.IsNullOrWhiteSpace(groupId))
            {
                groupIdList.Add(groupId.Trim());
            }
            if (!string.IsNullOrWhiteSpace(groupIds))
            {
                groupIdList.AddRange(
                    groupIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
            }

            if (groupIdList.Count > 0)
            {
                var groupNames = new List<string>();
                foreach (var gid in groupIdList.Distinct(StringComparer.Ordinal))
                {
                    var group = await _groupRepository.GetByIdAsync(gid, domainId);
                    if (group != null)
                    {
                        groupNames.Add(group.Name);
                    }
                }

                if (groupNames.Count == 1)
                {
                    filter &= filterBuilder.AnyEq("groups", groupNames[0]);
                }
                else if (groupNames.Count > 1)
                {
                    var groupFilters = groupNames
                        .Select(name => filterBuilder.AnyEq("groups", name))
                        .ToList();
                    filter &= filterBuilder.Or(groupFilters);
                }
            }

            return filter;
        }

        private static string? OptionalString(BsonDocument doc, string name)
        {
            return doc.Contains(name) && !doc[name].IsBsonNull && doc[name].IsString
                ? doc[name].AsString
                : null;
        }

        private static BsonValue OptionalValue(string? value)
        {
            return string.IsNullOrEmpty(value) ? BsonNull.Value : value;
        }

        private static void WriteEmailField(BsonDocument document, string? email)
        {
            var normalized = UserEmailHelper.NormalizeForStorage(email);
            if (normalized == null)
                document.Remove("email");
            else
                document["email"] = normalized;
        }
    }
}
