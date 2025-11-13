
namespace backend.api.services.helper.api
{
    public class APIService
    {
        private readonly HttpClient _httpClient;
        private readonly string _apiKey;
        private readonly string _url;


    
        public APIService(HttpClient httpClient, IConfiguration config)
        {
            _httpClient = httpClient;
            // Prefer environment-specific keys, fall back to alternate names, and throw if none found
            _apiKey = config["API_FOOTBALL_KEY"] ?? config["FootballApiKey"]
                ?? throw new InvalidOperationException("Football API key not found in configuration");

            _url = config["API_URL"] ?? config["hightlyFootballURL"]
                ?? throw new InvalidOperationException("Football API URL not found in configuration");
        }

        public HttpRequestMessage SetRequestMessageHeader(HttpMethod httpType,  string url)
        {
            HttpRequestMessage request = new HttpRequestMessage(httpType, url);
            request.Headers.Add("X-RapidAPI-Key", _apiKey);
            request.Headers.Add("X-RapidAPI-Host", _url);

            return request;
        }
    }
}