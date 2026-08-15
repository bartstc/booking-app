using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Community.Application.Users.Auth0
{
    public class Auth0UserClient : IAuth0UserClient
    {
        private readonly IHttpClientFactory httpClientFactory;
        private readonly ILogger<Auth0UserClient> logger;
        private readonly string domain;
        private readonly string clientId;
        private readonly string clientSecret;

        public Auth0UserClient(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<Auth0UserClient> logger)
        {
            this.httpClientFactory = httpClientFactory;
            this.logger = logger;

            var options = configuration.GetSection("Auth0");
            this.domain = options.GetValue("Domain") ?? throw new InvalidOperationException("Auth0:Domain is not configured.");
            this.clientId = options.GetValue("ClientId") ?? throw new InvalidOperationException("Auth0:ClientId is not configured.");
            this.clientSecret = options.GetValue("ClientSecret") ?? throw new InvalidOperationException("Auth0:ClientSecret is not configured.");
        }

        public async Task<string> CreateUserAsync(string name, string email, string password)
        {
            using var client = httpClientFactory.CreateClient("auth0");
            client.BaseAddress = new Uri($"https://{domain}/");

            var accessToken = await GetAccessTokenAsync(client);

            var createRequest = new HttpRequestMessage(HttpMethod.Post, "api/v2/users")
            {
                Content = new StringContent(
                    JsonSerializer.Serialize(new
                    {
                        name,
                        email,
                        password
                    }),
                    Encoding.UTF8,
                    "application/json")
            };
            createRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using var response = await client.SendAsync(createRequest);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                logger.LogError("Failed to register user {Email} in Auth0. Status: {Status}. Body: {Body}", email, (int)response.StatusCode, body);
                throw new HttpRequestException($"Failed to register user in Auth0. Status: {(int)response.StatusCode}");
            }

            var userId = JsonSerializer.Deserialize<JsonElement>(body).GetProperty("user_id").GetString();
            logger.LogInformation("Registered user {Email} in Auth0 with id {UserId}.", email, userId);
            return userId;
        }

        private async Task<string> GetAccessTokenAsync(HttpClient client)
        {
            using var tokenRequest = new HttpRequestMessage(HttpMethod.Post, "oauth/token")
            {
                Content = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("client_id", clientId),
                    new KeyValuePair<string, string>("client_secret", clientSecret),
                    new KeyValuePair<string, string>("grant_type", "client_credentials"),
                    new KeyValuePair<string, string>("audience", $"https://{domain}/api/v2/")
                })
            };

            using var response = await client.SendAsync(tokenRequest);
            var body = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"Failed to obtain Auth0 access token. Status: {(int)response.StatusCode}");
            }

            return JsonSerializer.Deserialize<JsonElement>(body).GetProperty("access_token").GetString();
        }
    }
}
