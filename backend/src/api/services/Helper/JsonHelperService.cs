using System.Text.Json;

namespace backend.api.services.helper.JsonHelper
{
    public class JsonHelperService
    {



        // Helper to try to extract an id from a JsonElement (checks common locations)
        public bool TryGetIdFromElement(JsonElement el, out string id)
        {
            id = string.Empty;
            try
            {
                if (el.ValueKind == JsonValueKind.Object)
                {
                    if (el.TryGetProperty("id", out JsonElement idProp))
                    {
                        id = idProp.ValueKind == JsonValueKind.String ? idProp.GetString() ?? string.Empty : idProp.ToString();
                        if (!string.IsNullOrEmpty(id)) return true;
                    }

                    // nested under team or club
                    if (el.TryGetProperty("team", out JsonElement teamProp) && teamProp.ValueKind == JsonValueKind.Object && teamProp.TryGetProperty("id", out JsonElement teamId))
                    {
                        id = teamId.ValueKind == JsonValueKind.String ? teamId.GetString() ?? string.Empty : teamId.ToString();
                        if (!string.IsNullOrEmpty(id)) return true;
                    }

                    if (el.TryGetProperty("club", out JsonElement clubProp) && clubProp.ValueKind == JsonValueKind.Object && clubProp.TryGetProperty("id", out JsonElement clubId))
                    {
                        id = clubId.ValueKind == JsonValueKind.String ? clubId.GetString() ?? string.Empty : clubId.ToString();
                        if (!string.IsNullOrEmpty(id)) return true;
                    }
                }
            }
            catch { }

            return false;
        }


        
        /// <summary>
        /// Checks if a club name is valid (not "No Club" or empty)
        /// </summary>
        public bool IsValidClub(string clubName)
        {
            return !string.IsNullOrEmpty(clubName) &&
                   !clubName.Equals("No Club", StringComparison.OrdinalIgnoreCase) &&
                   !clubName.Equals("Without Club", StringComparison.OrdinalIgnoreCase);
        }
    }
}