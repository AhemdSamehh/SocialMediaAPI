using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using SocialMedia.Application.Dtos;
using SocialMedia.Application.Models;
using SocialMedia.Application.ServiceContracts;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;

namespace SocialMedia.Application.Services
{
    public class KeycloakRepository : IKeycloakRepository
    {
        private readonly HttpClient _httpClient;
        private readonly KeycloakSettings _settings;

        public KeycloakRepository(HttpClient httpClient, IOptions<KeycloakSettings> options)
        {
            _httpClient = httpClient;
            _settings = options.Value;
        }


        public async Task<AuthenticatedUserDto> LoginAsync(LoginRequestDto request)
        {
            var formData = new FormUrlEncodedContent(new[]
            {
            new KeyValuePair<string, string>("grant_type", "password"),
            new KeyValuePair<string, string>("client_id", _settings.ClientId!),
            new KeyValuePair<string, string>("client_secret", _settings.ClientSecret!),
            new KeyValuePair<string, string>("username", request.Email),
            new KeyValuePair<string, string>("password", request.Password)
        });

            var tokenUrl = $"{_settings.BaseUrl}/realms/{_settings.Realm}/protocol/openid-connect/token";

            var response = await _httpClient.PostAsync(tokenUrl, formData);
            response.EnsureSuccessStatusCode();

            var json = JObject.Parse(await response.Content.ReadAsStringAsync());

            return new AuthenticatedUserDto
            {
                AccessToken = json.Value<string>("access_token"),
                RefreshToken = json.Value<string>("refresh_token"),
                AccessTokenExpiration = DateTime.UtcNow.AddSeconds(json.Value<int>("expires_in")),
                RefreshTokenExpiration = DateTime.UtcNow.AddSeconds(json.Value<int>("refresh_expires_in")),
                Email = request.Email
            };
        }

        public Task<AuthenticatedUserDto> RefreshTokenAsync(string refreshToken)
        {
            throw new NotImplementedException();
        }

        public async Task<AuthenticatedUserDto> RegisterAsync(RegisterRequestDto request)
        {
            // 1️⃣ Get admin access token (to create user)
            var adminTokenResponse = await _httpClient.PostAsync(
                $"{_settings.BaseUrl}/realms/master/protocol/openid-connect/token",
                new FormUrlEncodedContent(new[]
                {
            new KeyValuePair<string, string>("client_id", _settings.AdminClientId),
            new KeyValuePair<string, string>("client_secret", _settings.AdminClientSecret),
            new KeyValuePair<string, string>("grant_type", "client_credentials")
                }));

            adminTokenResponse.EnsureSuccessStatusCode();
            var adminTokenJson = JObject.Parse(await adminTokenResponse.Content.ReadAsStringAsync());
            var adminAccessToken = adminTokenJson.Value<string>("access_token");

            // 2️⃣ Create user in Keycloak
            var userPayload = new
            {
                firstName = request.FirstName,
                lastName = request.LastName,
                email = request.Email,
                username = request.Email,
                enabled = true,
                emailVerified = false
            };

            var userRequest = new HttpRequestMessage(HttpMethod.Post, $"{_settings.BaseUrl}/admin/realms/{_settings.Realm}/users")
            {
                Content = new StringContent(JsonConvert.SerializeObject(userPayload), Encoding.UTF8, "application/json")
            };
            userRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminAccessToken);

            var userResponse = await _httpClient.SendAsync(userRequest);
            if (!userResponse.IsSuccessStatusCode)
                throw new Exception($"Failed to create user: {userResponse.StatusCode}");

            // 3️⃣ Get created user's ID (search by email)
            var searchResponse = await _httpClient.GetAsync($"{_settings.BaseUrl}/admin/realms/{_settings.Realm}/users?username={request.Email}");
            var users = JArray.Parse(await searchResponse.Content.ReadAsStringAsync());
            var userId = users.FirstOrDefault()?["id"]?.ToString();
            if (string.IsNullOrEmpty(userId))
                throw new Exception("User not found after creation");

            // 4️⃣ Set password
            var passwordPayload = new
            {
                type = "password",
                value = request.Password,
                temporary = false
            };

            var passwordRequest = new HttpRequestMessage(HttpMethod.Put, $"{_settings.BaseUrl}/admin/realms/{_settings.Realm}/users/{userId}/reset-password")
            {
                Content = new StringContent(JsonConvert.SerializeObject(passwordPayload), Encoding.UTF8, "application/json")
            };
            passwordRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminAccessToken);

            var passwordResponse = await _httpClient.SendAsync(passwordRequest);
            passwordResponse.EnsureSuccessStatusCode();

            // 5️⃣ Optional — log in the user directly
            var loginFormData = new FormUrlEncodedContent(new[]
            {
        new KeyValuePair<string, string>("grant_type", "password"),
        new KeyValuePair<string, string>("client_id", _settings.ClientId),
        new KeyValuePair<string, string>("client_secret", _settings.ClientSecret),
        new KeyValuePair<string, string>("username", request.Email),
        new KeyValuePair<string, string>("password", request.Password)
    });

            var tokenUrl = $"{_settings.BaseUrl}/realms/{_settings.Realm}/protocol/openid-connect/token";
            var tokenResponse = await _httpClient.PostAsync(tokenUrl, loginFormData);
            tokenResponse.EnsureSuccessStatusCode();
            var tokenJson = JObject.Parse(await tokenResponse.Content.ReadAsStringAsync());

            // 6️⃣ Return authenticated user
            return new AuthenticatedUserDto
            {
                Email = request.Email,
                Name = $"{request.FirstName} {request.LastName}",
                AccessToken = tokenJson.Value<string>("access_token"),
                RefreshToken = tokenJson.Value<string>("refresh_token"),
                AccessTokenExpiration = DateTime.UtcNow.AddSeconds(tokenJson.Value<int>("expires_in")),
                RefreshTokenExpiration = DateTime.UtcNow.AddSeconds(tokenJson.Value<int>("refresh_expires_in")),
                IsEmailVerified = false
            };
        }

        public Task<bool> ResetPasswordAsync(string email, string newPassword)
        {
            throw new NotImplementedException();
        }

        public Task<bool> VerifyEmailAsync(string token)
        {
            throw new NotImplementedException();
        }
    }
}
