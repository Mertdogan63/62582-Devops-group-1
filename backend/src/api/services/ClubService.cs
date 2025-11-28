using System.Collections.Concurrent;
using System.Text.Json;
using backend.api.services.helper.api;
using backend.api.services.helper.JsonHelper;
using backend.api.services.helper.Persistence;
using backend.db;
using backend.db.Models.Club;
using backend.db.Models.Player;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace backend.api.services.helper.Club
{
    public class ClubService
    {
        private readonly APIService _apiService;
        private readonly HttpClient _httpClient;
        private readonly string _url;
        private readonly IConfiguration _config;
        private readonly ApplicationDbContext? _dbContext;
        private readonly ConcurrentDictionary<string, ClubModel> _clubCache = new();
        private readonly ILogger<ClubService> _logger;

        [ActivatorUtilitiesConstructor]
        public ClubService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext, ILogger<ClubService> logger)
        {
            _httpClient = httpClient;
            _config = config;
            _dbContext = dbContext;
            _apiService = new APIService(_httpClient, _config);
            _logger = logger ?? NullLogger<ClubService>.Instance;

            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }

        public ClubService(HttpClient httpClient, IConfiguration config)
            : this(httpClient, config, null, NullLogger<ClubService>.Instance)
        {
        }

        public ClubService(HttpClient httpClient, IConfiguration config, ApplicationDbContext? dbContext)
            : this(httpClient, config, dbContext, NullLogger<ClubService>.Instance)
        {
        }

        /// <summary>
        /// Fetches club information with caching to optimize bulk operations
        /// </summary>
        public async Task<ClubModel> GetClubInfo(string clubName)
        {
            ClubModel? localClub = await TryGetClubByNameAsync(clubName);
            if (localClub != null && HasClubLogo(localClub))
            {
                _clubCache[clubName] = localClub;
                return localClub;
            }

            if (_clubCache.TryGetValue(clubName, out ClubModel? cachedClub) && HasClubLogo(cachedClub))
            {
                return cachedClub;
            }

            ClubModel clubInfo = await FetchClubInfoFromApi(clubName);
            await PersistClubAsync(clubInfo);
            _clubCache[clubName] = clubInfo;
            return clubInfo;
        }

        /// <summary>
        /// Batch fetches multiple clubs by name, using database cache first, then API for missing clubs
        /// </summary>
        public async Task<Dictionary<string, ClubModel>> BatchGetClubsByNames(IEnumerable<string> clubNames)
        {
            Dictionary<string, ClubModel> result = new Dictionary<string, ClubModel>(StringComparer.OrdinalIgnoreCase);
            List<string> clubNameList = clubNames.ToList();

            if (clubNameList.Count == 0)
            {
                return result;
            }

            // Check in-memory cache first
            List<string> uncachedClubs = new List<string>();
            foreach (string clubName in clubNameList)
            {
                if (_clubCache.TryGetValue(clubName, out ClubModel? cachedClub) && HasClubLogo(cachedClub))
                {
                    result[clubName] = cachedClub;
                }
                else
                {
                    uncachedClubs.Add(clubName);
                }
            }

            if (uncachedClubs.Count == 0)
            {
                return result;
            }

            // Batch fetch from database
            if (_dbContext != null)
            {
                try
                {
                    List<ClubModel> dbClubs = await _dbContext.Clubs
                        .AsNoTracking()
                        .Where(c => uncachedClubs.Contains(c.clubName))
                        .ToListAsync();

                    foreach (ClubModel club in dbClubs)
                    {
                        if (!string.IsNullOrWhiteSpace(club.clubLogo))
                        {
                            result[club.clubName] = club;
                            _clubCache[club.clubName] = club;
                            uncachedClubs.Remove(club.clubName);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Error batch fetching clubs from database");
                }
            }

            // Fetch any remaining clubs from API
            foreach (string clubName in uncachedClubs)
            {
                try
                {
                    ClubModel clubInfo = await FetchClubInfoFromApi(clubName);
                    await PersistClubAsync(clubInfo);
                    result[clubName] = clubInfo;
                    _clubCache[clubName] = clubInfo;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not fetch club info for {ClubName}", clubName);
                }
            }

            return result;
        }

        /// <summary>
        /// Internal method to fetch club info from API with name variations
        /// </summary>
        private async Task<ClubModel> FetchClubInfoFromApi(string clubName)
        {
            List<string> namesToTry = GetClubNameVariations(clubName);

            if (namesToTry.Count == 0)
            {
                return new ClubModel { clubName = clubName };
            }

            foreach (string nameVariant in namesToTry)
            {
                try
                {
                    string url = $"https://{_url}/teams?name={Uri.EscapeDataString(nameVariant)}&limit=5";

                    HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                    HttpResponseMessage response = await _httpClient.SendAsync(request);
                    if (!response.IsSuccessStatusCode)
                    {
                        _logger.LogDebug("FetchClubInfoFromApi attempt for {Variant} returned {StatusCode}", nameVariant, response.StatusCode);
                        continue;
                    }

                    string json = await response.Content.ReadAsStringAsync();

                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(json);
                        JsonElement root = doc.RootElement;

                        JsonElement? matchedTeam = null;

                        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement data)
                            && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0)
                        {
                            foreach (JsonElement item in data.EnumerateArray())
                            {
                                if (item.TryGetProperty("name", out JsonElement teamNameProp))
                                {
                                    string teamName = teamNameProp.GetString() ?? string.Empty;
                                    if (teamName.Equals(nameVariant, StringComparison.OrdinalIgnoreCase) ||
                                        teamName.Contains(clubName, StringComparison.OrdinalIgnoreCase) ||
                                        clubName.Contains(teamName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedTeam = item;
                                        break;
                                    }
                                }
                            }

                            matchedTeam ??= data[0];
                        }
                        else if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                        {
                            matchedTeam = root[0];
                        }
                        else if (root.ValueKind == JsonValueKind.Object)
                        {
                            matchedTeam = root;
                        }

                        if (matchedTeam.HasValue)
                        {
                            ClubModel club = new ClubModel { clubName = clubName };
                            JsonElement source = matchedTeam.Value;

                            if (source.ValueKind == JsonValueKind.Object)
                            {
                                if (source.TryGetProperty("id", out JsonElement idProp))
                                    club.clubID = idProp.ValueKind == JsonValueKind.String ? idProp.GetString() ?? club.clubID : idProp.ToString();
                                if (source.TryGetProperty("name", out JsonElement nameProp) && nameProp.ValueKind == JsonValueKind.String)
                                    club.clubName = nameProp.GetString() ?? club.clubName;
                                if (source.TryGetProperty("logo", out JsonElement logoProp) && logoProp.ValueKind == JsonValueKind.String)
                                    club.clubLogo = logoProp.GetString() ?? club.clubLogo;
                                if (source.TryGetProperty("logoUrl", out JsonElement logoUrlProp) && logoUrlProp.ValueKind == JsonValueKind.String)
                                    club.clubLogo = logoUrlProp.GetString() ?? club.clubLogo;
                            }

                            if (!string.IsNullOrEmpty(club.clubLogo) || !string.IsNullOrEmpty(club.clubID))
                            {
                                _clubCache.TryAdd(clubName, club);
                                if (string.IsNullOrWhiteSpace(club.clubID) && !string.IsNullOrWhiteSpace(club.clubName))
                                {
                                    club.clubID = PlayerDataCache.GenerateClubKey(club.clubName);
                                }
                                return club;
                            }
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogDebug(ex, "Failed to parse response for club variant {Variant}", nameVariant);
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "FetchClubInfoFromApi failed for variant {Variant}", nameVariant);
                    continue;
                }
            }

            ClubModel emptyClub = new ClubModel { clubName = clubName };
            _clubCache.TryAdd(clubName, emptyClub);
            return emptyClub;
        }

        private List<string> GetClubNameVariations(string clubName)
        {
            List<string> namesToTry = new List<string> { clubName };

            if (IsYouthOrReserveTeam(clubName))
            {
                return new List<string>();
            }

            string clubNameLower = clubName.ToLower();

            if (clubNameLower == "inter")
            {
                namesToTry.AddRange(new[] { "Inter Milan", "Internazionale" });
            }
            else if (clubNameLower == "dortmund")
            {
                namesToTry.AddRange(new[] { "Borussia Dortmund", "BVB" });
            }
            else if (clubNameLower == "bayern munich")
            {
                namesToTry.AddRange(new[] { "FC Bayern München", "Bayern München" });
            }
            else if (clubNameLower == "tottenham")
            {
                namesToTry.Add("Tottenham Hotspur");
            }
            else if (clubNameLower == "psv")
            {
                namesToTry.Add("PSV Eindhoven");
            }
            else if (clubNameLower == "wolfsburg")
            {
                namesToTry.Add("VfL Wolfsburg");
            }
            else if (clubNameLower == "club brugge")
            {
                namesToTry.Add("Club Brugge KV");
            }
            else if (clubNameLower.Contains("hajduk"))
            {
                namesToTry.AddRange(new[] { "Hajduk Split", "HNK Hajduk Split", "Hajduk" });
            }
            else if (clubNameLower.Contains("sochaux"))
            {
                namesToTry.AddRange(new[] { "FC Sochaux-Montbéliard", "Sochaux" });
            }
            else if (clubNameLower == "ksv roeselare")
            {
                namesToTry.Add("Roeselare");
            }
            else if (clubNameLower.Contains("inter miami"))
            {
                namesToTry.AddRange(new[]
                {
                    "Inter Miami",
                    "Club Internacional de Futbol Miami",
                    "Inter Miami City",
                    "Inter Miami FC"
                });
            }

            string[] suffixes = { " fc", " cf", " sc", " ac", " bc" };
            foreach (string suffix in suffixes)
            {
                if (clubNameLower.EndsWith(suffix, StringComparison.Ordinal))
                {
                    string trimmed = clubName[..(clubName.Length - suffix.Length)].TrimEnd();
                    if (!string.IsNullOrWhiteSpace(trimmed))
                    {
                        namesToTry.Add(trimmed);
                    }
                }
            }

            string condensed = new string(clubName.Where(char.IsLetterOrDigit).ToArray());
            if (!string.Equals(condensed, clubName, StringComparison.OrdinalIgnoreCase))
            {
                namesToTry.Add(condensed);
            }

            return namesToTry.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public virtual async Task<string> GetClubIDByClubName(string clubName)
        {
            string sanitizedClubName = clubName?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(sanitizedClubName))
            {
                throw new ArgumentException("Club name must not be empty.");
            }

            ClubModel? localClub = await TryGetClubByNameAsync(sanitizedClubName);
            if (localClub != null && !string.IsNullOrWhiteSpace(localClub.clubID))
            {
                return localClub.clubID;
            }

            ClubModel clubInfo = await FetchClubInfoFromApi(sanitizedClubName);
            if (string.IsNullOrWhiteSpace(clubInfo.clubID) && !string.IsNullOrWhiteSpace(clubInfo.clubName))
            {
                clubInfo.clubID = PlayerDataCache.GenerateClubKey(clubInfo.clubName);
            }

            await PersistClubAsync(clubInfo);
            if (!string.IsNullOrWhiteSpace(clubInfo.clubID))
            {
                return clubInfo.clubID;
            }

            string fallbackId = await TryResolveClubIdFromApiAsync(sanitizedClubName);
            if (!string.IsNullOrWhiteSpace(fallbackId))
            {
                return fallbackId;
            }

            return string.Empty;
        }

        private async Task<string> TryResolveClubIdFromApiAsync(string clubName)
        {
            string[] candidates = new[]
            {
                $"https://{_url}/teams/search?name={Uri.EscapeDataString(clubName)}",
                $"https://{_url}/teams?name={Uri.EscapeDataString(clubName)}",
                $"https://{_url}/teams/search?query={Uri.EscapeDataString(clubName)}",
                $"https://{_url}/clubs/search?name={Uri.EscapeDataString(clubName)}",
                $"https://{_url}/clubs?name={Uri.EscapeDataString(clubName)}"
            };

            foreach (string url in candidates)
            {
                try
                {
                    HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                    HttpResponseMessage response = await _httpClient.SendAsync(request);
                    if (!response.IsSuccessStatusCode)
                    {
                        _logger.LogDebug("Club id search attempt {Url} returned {StatusCode}", url, response.StatusCode);
                        continue;
                    }

                    string content = await response.Content.ReadAsStringAsync();

                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(content);
                        JsonElement root = doc.RootElement;
                        JsonHelperService jsonHelper = new JsonHelperService();

                        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                        {
                            if (jsonHelper.TryGetIdFromElement(root[0], out string idFromArray))
                            {
                                return idFromArray;
                            }
                        }

                        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement dataProp) && dataProp.ValueKind == JsonValueKind.Array && dataProp.GetArrayLength() > 0)
                        {
                            if (jsonHelper.TryGetIdFromElement(dataProp[0], out string idFromData))
                            {
                                return idFromData;
                            }
                        }

                        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("response", out JsonElement responseProp) && responseProp.ValueKind == JsonValueKind.Array && responseProp.GetArrayLength() > 0)
                        {
                            if (jsonHelper.TryGetIdFromElement(responseProp[0], out string idFromResponse))
                            {
                                return idFromResponse;
                            }
                        }

                        if (jsonHelper.TryGetIdFromElement(root, out string idFromRoot))
                        {
                            return idFromRoot;
                        }
                    }
                    catch (JsonException ex)
                    {
                        _logger.LogDebug(ex, "Failed to parse club id search response from {Url}", url);
                    }

                    if (!string.IsNullOrEmpty(content) && content.IndexOf("\"id\"", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return content;
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "GetClubIDByClubName attempt failed for {Url}", url);
                }
            }

            return string.Empty;
        }

        private bool HasClubLogo(ClubModel club) =>
            !string.IsNullOrWhiteSpace(club.clubLogo);

        private async Task<ClubModel?> TryGetClubByNameAsync(string clubName)
        {
            if (_dbContext == null || string.IsNullOrWhiteSpace(clubName))
            {
                return null;
            }

            string trimmed = clubName.Trim();
            return await _dbContext.Clubs
                .AsNoTracking()
                .FirstOrDefaultAsync(c => EF.Functions.ILike(c.clubName, trimmed));
        }

        private async Task<ClubModel?> TryGetClubByIdAsync(string clubId)
        {
            if (_dbContext == null || string.IsNullOrWhiteSpace(clubId))
            {
                return null;
            }

            return await _dbContext.Clubs
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.clubID == clubId);
        }

        private async Task PersistClubAsync(ClubModel club)
        {
            if (_dbContext == null || string.IsNullOrWhiteSpace(club.clubName))
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(club.clubID))
            {
                club.clubID = PlayerDataCache.GenerateClubKey(club.clubName);
            }

            ClubModel? existing = await _dbContext.Clubs.FindAsync(club.clubID);
            if (existing == null)
            {
                _dbContext.Clubs.Add(new ClubModel
                {
                    clubID = club.clubID,
                    clubName = club.clubName,
                    clubLogo = club.clubLogo
                });
            }
            else
            {
                existing.clubName = club.clubName;
                if (!string.IsNullOrWhiteSpace(club.clubLogo))
                {
                    existing.clubLogo = club.clubLogo;
                }
            }

            await _dbContext.SaveChangesAsync();
        }

        public async Task<ClubModel> GetClubInfoById(string clubId)
        {
            ClubModel? localClub = await TryGetClubByIdAsync(clubId);
            if (localClub != null && HasClubLogo(localClub))
            {
                return localClub;
            }

            string url = $"https://{_url}/teams/{clubId}";

            HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);

            HttpResponseMessage response = await _httpClient.SendAsync(request);

            if (!response.IsSuccessStatusCode)
                throw new Exception($"Error fetching club data. Status: {response.StatusCode}");

            string json = await response.Content.ReadAsStringAsync();

            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement root = doc.RootElement;

                JsonElement source = root;
                if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                    source = root[0];

                if (source.ValueKind == JsonValueKind.Object && source.TryGetProperty("response", out JsonElement resp) && resp.ValueKind == JsonValueKind.Array && resp.GetArrayLength() > 0)
                    source = resp[0];

                ClubModel club = new ClubModel { clubID = clubId };

                if (source.ValueKind == JsonValueKind.Object)
                {
                    if (source.TryGetProperty("id", out JsonElement idProp)) club.clubID = idProp.ToString();
                    if (source.TryGetProperty("name", out JsonElement nameProp) && nameProp.ValueKind == JsonValueKind.String) club.clubName = nameProp.GetString() ?? club.clubName;
                    if (source.TryGetProperty("logo", out JsonElement logoProp) && logoProp.ValueKind == JsonValueKind.String) club.clubLogo = logoProp.GetString() ?? club.clubLogo;
                    if (source.TryGetProperty("logoUrl", out JsonElement logoUrlProp) && logoUrlProp.ValueKind == JsonValueKind.String) club.clubLogo = logoUrlProp.GetString() ?? club.clubLogo;
                }

                if (string.IsNullOrWhiteSpace(club.clubID) && !string.IsNullOrWhiteSpace(club.clubName))
                {
                    club.clubID = PlayerDataCache.GenerateClubKey(club.clubName);
                }

                await PersistClubAsync(club);
                return club;
            }
            catch (JsonException ex)
            {
                _logger.LogWarning(ex, "Failed to parse club info by id for {ClubId}", clubId);
                return new ClubModel { clubID = clubId };
            }
        }

        public async Task EnsureClubDetailsAsync(PlayerModel player)
        {
            if (player == null || player.Club == null)
            {
                return;
            }

            if (!string.IsNullOrWhiteSpace(player.Club.clubLogo))
            {
                return;
            }

            string? clubName = player.Club.clubName;
            if (string.IsNullOrWhiteSpace(clubName))
            {
                return;
            }

            try
            {
                string? clubId = await GetClubIDByClubName(clubName);
                ClubModel clubInfo = !string.IsNullOrEmpty(clubId)
                    ? await GetClubInfoById(clubId)
                    : await GetClubInfo(clubName);

                if (!string.IsNullOrWhiteSpace(clubInfo.clubLogo))
                {
                    player.Club.clubLogo = clubInfo.clubLogo;
                }

                if (!string.IsNullOrWhiteSpace(clubInfo.clubID))
                {
                    player.Club.clubID = clubInfo.clubID;
                }
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Club enrichment failed for player {PlayerId}", player.Id);
            }
        }

        private bool IsYouthOrReserveTeam(string clubName)
        {
            string lowerName = clubName.ToLower();
            bool isBTeam = lowerName.EndsWith(" b") || lowerName.Contains(" b ") || lowerName.EndsWith("-b") || lowerName.Contains("-b ");

            return isBTeam ||
                lowerName.Contains("u17") ||
                lowerName.Contains("u19") ||
                lowerName.Contains("u21") ||
                lowerName.Contains("yth") ||
                lowerName.Contains("youth") ||
                lowerName.Contains("reserve");
        }
    }
}
