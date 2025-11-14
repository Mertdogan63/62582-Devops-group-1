using System.Text.Json;
using backend.api.services.helper.api;
using backend.db.Models.Club;
using System.Collections.Concurrent;
using backend.api.services.helper.JsonHelper;
using System.Linq;
using System.Net;

namespace backend.api.services.helper.Club
{
    public class ClubService
    {


        private readonly HttpRequestMessage _apiServiceHeader;
        private readonly APIService _apiService; 
        
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _url;
        private readonly IConfiguration _config;
        private readonly ConcurrentDictionary<string, ClubModel> _clubCache = new();


        public ClubService(HttpClient httpClient, IConfiguration config)
        {
            _httpClient = httpClient;
            _config = config;
            _apiService = new APIService(_httpClient, _config);
            
            // Initialize _url from configuration
            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }


        /// <summary>
        /// Fetches club information with caching to optimize bulk operations
        /// </summary>
        public async Task<ClubModel> GetClubInfo(string clubName)
        {
            // Check cache first
            if (_clubCache.TryGetValue(clubName, out ClubModel? cachedClub))
            {
                return cachedClub;
            }

            // Fetch from API
            ClubModel clubInfo = await FetchClubInfoFromApi(clubName);

            // Cache the result
            _clubCache.TryAdd(clubName, clubInfo);

            return clubInfo;
        }

        /// <summary>
        /// Internal method to fetch club info from API with name variations
        /// </summary>
        private async Task<ClubModel> FetchClubInfoFromApi(string clubName)
        {
            // Get name variations to try
            List<string> namesToTry = GetClubNameVariations(clubName);

            // If no names to try (youth/reserve team), return early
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
                        continue; // try next variant

                    string json = await response.Content.ReadAsStringAsync();

                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(json);
                        JsonElement root = doc.RootElement;

                        JsonElement? matchedTeam = null;

                        // Highlightly API returns {data: [...], pagination: {...}, plan: {...}}
                        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out var data)
                            && data.ValueKind == JsonValueKind.Array && data.GetArrayLength() > 0)
                        {
                            // Try to find best match from results
                            foreach (JsonElement item in data.EnumerateArray())
                            {
                                if (item.TryGetProperty("name", out JsonElement teamNameProp))
                                {
                                    string teamName = teamNameProp.GetString() ?? "";
                                    // Check for exact or close match
                                    if (teamName.Equals(nameVariant, StringComparison.OrdinalIgnoreCase) ||
                                        teamName.Contains(clubName, StringComparison.OrdinalIgnoreCase) ||
                                        clubName.Contains(teamName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        matchedTeam = item;
                                        break;
                                    }
                                }
                            }

                            // If no close match, just take the first result
                            if (matchedTeam == null)
                                matchedTeam = data[0];
                        }
                        // Fallback: if it's an array, take the first element
                        else if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                        {
                            matchedTeam = root[0];
                        }
                        else if (root.ValueKind == JsonValueKind.Object)
                        {
                            // Sometimes the API returns a single team object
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

                            // If we found a logo or an id, cache and return immediately
                            if (!string.IsNullOrEmpty(club.clubLogo) || !string.IsNullOrEmpty(club.clubID))
                            {
                                _clubCache.TryAdd(clubName, club);
                                return club;
                            }
                        }
                    }
                    catch (JsonException)
                    {
                        // Try next variant on parse errors
                        continue;
                    }
                }
                catch (Exception ex)
                {
                    // Log and continue trying other variants
                    Console.WriteLine($"[DEBUG] FetchClubInfoFromApi failed for variant '{nameVariant}': {ex.Message}");
                    continue;
                }
            }

            // If all attempts failed, return club with just the name and cache it
            ClubModel emptyClub = new ClubModel { clubName = clubName };
            _clubCache.TryAdd(clubName, emptyClub); // Cache the empty result too to avoid repeated lookups
            return emptyClub;
        }

        /// <summary>
        /// Returns list of name variations to try when searching for a club
        /// </summary>
        private List<string> GetClubNameVariations(string clubName)
        {
            List<string> namesToTry = new List<string> { clubName };

            // Check for youth teams and B teams early - don't fetch logos for these
            if (IsYouthOrReserveTeam(clubName))
            {
                return new List<string>(); // Return empty list to skip API calls
            }

            // Add common variations based on club name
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




        // Return the club ID (string) found by club name. Uses the Highlightly API /teams endpoint.
        public virtual async Task<string> GetClubIDByClubName(string clubName)
        {
            List<string> nameVariants = GetClubNameVariations(clubName);
            if (nameVariants.Count == 0)
            {
                return string.Empty;
            }

            foreach (string url in BuildClubLookupUrls(nameVariants))
            {
                try
                {
                    HttpRequestMessage request = _apiService.SetRequestMessageHeader(HttpMethod.Get, url);
                    HttpResponseMessage response = await _httpClient.SendAsync(request);
                    if (!response.IsSuccessStatusCode)
                    {
                        if (response.StatusCode != HttpStatusCode.BadRequest &&
                            response.StatusCode != HttpStatusCode.NotFound)
                        {
                            Console.WriteLine($"[DEBUG] search attempt {url} returned {(int)response.StatusCode} {response.StatusCode}");
                        }
                        continue;
                    }

                    string content = await response.Content.ReadAsStringAsync();

                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(content);
                        JsonElement root = doc.RootElement;
                        JsonHelperService jsonHelperService = new JsonHelperService();

                        if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() > 0)
                        {
                            JsonElement first = root[0];
                            if (jsonHelperService.TryGetIdFromElement(first, out string idFromArray))
                                return idFromArray;
                        }

                        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("data", out JsonElement dataProp) && dataProp.ValueKind == JsonValueKind.Array && dataProp.GetArrayLength() > 0)
                        {
                            JsonElement first = dataProp[0];
                            if (jsonHelperService.TryGetIdFromElement(first, out string idFromData))
                                return idFromData;
                        }

                        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("response", out JsonElement responseProp) && responseProp.ValueKind == JsonValueKind.Array && responseProp.GetArrayLength() > 0)
                        {
                            JsonElement first = responseProp[0];
                            if (jsonHelperService.TryGetIdFromElement(first, out string idFromResponse))
                                return idFromResponse;
                        }

                        if (jsonHelperService.TryGetIdFromElement(root, out string idFromRoot))
                            return idFromRoot;
                    }
                    catch (JsonException)
                    {
                        // parsing failed for this candidate - try next
                    }

                    if (!string.IsNullOrEmpty(content) && content.IndexOf("\"id\"", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return content;
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[DEBUG] GetClubIDByClubName attempt failed for {url}: {ex.Message}");
                    continue;
                }
            }

            return string.Empty;
        }

        private IEnumerable<string> BuildClubLookupUrls(IEnumerable<string> nameVariants)
        {
            HashSet<string> yielded = new(StringComparer.OrdinalIgnoreCase);

            foreach (string variant in nameVariants)
            {
                if (string.IsNullOrWhiteSpace(variant))
                {
                    continue;
                }

                string trimmed = variant.Trim();
                string encoded = Uri.EscapeDataString(trimmed);
                string teamsUrl = $"https://{_url}/teams?name={encoded}&limit=5";

                if (yielded.Add(teamsUrl))
                {
                    yield return teamsUrl;
                }

                string condensed = new string(trimmed.Where(char.IsLetterOrDigit).ToArray());
                if (!string.Equals(condensed, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    string condensedUrl = $"https://{_url}/teams?name={Uri.EscapeDataString(condensed)}&limit=5";
                    if (yielded.Add(condensedUrl))
                    {
                        yield return condensedUrl;
                    }
                }
            }
        }

        public async Task<ClubModel> GetClubInfoById(string clubId)
        {
            // Use the teams/{id} endpoint which returns id/name/logo in many APIs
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

                return club;
            }
            catch (JsonException)
            {
                return new ClubModel { clubID = clubId };
            }
        }


    
        /// <summary>
        /// Checks if the club name represents a youth or reserve team
        /// </summary>
        private bool IsYouthOrReserveTeam(string clubName)
        {
            string lowerName = clubName.ToLower();
            // Check for B teams - but only if " B" appears at the end or is followed by a space
            // to avoid false positives like "FC Barcelona"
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
