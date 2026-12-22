using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using QueryCat.Backend.Core;
using QueryCat.Backend.Core.Plugins.Auth;

namespace QueryCat.Backend.Auth;

/// <summary>
/// Minimal OAuth2 client: authorization code with PKCE, device authorization and refresh token grants.
/// </summary>
public sealed class OAuth2Client
{
    private const string DeviceCodeGrantType = "urn:ietf:params:oauth:grant-type:device_code";
    private const string ApplicationJsonMime = "application/json";

    private static readonly TimeSpan _slowDownIncrement = TimeSpan.FromSeconds(5);

    private static readonly HttpClient _sharedHttpClient;

    private readonly HttpClient _httpClient;

    static OAuth2Client()
    {
        var handler = HttpClient.DefaultProxy is WebProxy webProxy
            ? new HttpClientHandler
            {
                Proxy = HttpClient.DefaultProxy,
                UseProxy = true,
                UseDefaultCredentials = webProxy.Credentials == null,
            }
            : new HttpClientHandler();
        _sharedHttpClient = new(handler)
        {
            Timeout = TimeSpan.FromSeconds(30),
        };
        _sharedHttpClient.DefaultRequestHeaders.UserAgent.Add(
            new ProductInfoHeaderValue(Application.ProductName, Application.GetShortVersion()));
    }

    /// <summary>
    /// Constructor.
    /// </summary>
    /// <param name="httpClient">Custom HTTP client. Shared instance is used if null.</param>
    public OAuth2Client(HttpClient? httpClient = null)
    {
        _httpClient = httpClient ?? _sharedHttpClient;
    }

    /// <summary>
    /// Create PKCE verifier and S256 challenge.
    /// </summary>
    /// <returns>Instance of <see cref="OAuth2Pkce" />.</returns>
    public static OAuth2Pkce CreatePkce()
    {
        var verifier = Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        var challenge = Base64UrlEncode(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
        return new OAuth2Pkce(verifier, challenge);
    }

    /// <summary>
    /// Create random state value to prevent CSRF.
    /// </summary>
    /// <returns>State.</returns>
    public static string CreateState() => Base64UrlEncode(RandomNumberGenerator.GetBytes(16));

    /// <summary>
    /// Build authorization URL for authorization code flow.
    /// </summary>
    /// <param name="provider">Provider.</param>
    /// <param name="clientId">Client identifier.</param>
    /// <param name="redirectUri">Redirect URI.</param>
    /// <param name="state">State.</param>
    /// <param name="pkce">PKCE, null to not use PKCE.</param>
    /// <returns>URL to open in browser.</returns>
    public static string BuildAuthorizationUrl(
        AuthProviderInfo provider,
        string clientId,
        string redirectUri,
        string state,
        OAuth2Pkce? pkce)
    {
        var parameters = new List<KeyValuePair<string, string>>
        {
            new("response_type", "code"),
            new("client_id", clientId),
            new("redirect_uri", redirectUri),
            new("state", state),
        };
        if (pkce != null)
        {
            parameters.Add(new("code_challenge", pkce.Challenge));
            parameters.Add(new("code_challenge_method", "S256"));
        }
        if (provider.Scopes.Count > 0)
        {
            parameters.Add(new("scope", string.Join(' ', provider.Scopes)));
        }
        parameters.AddRange(provider.ExtraParams);

        var query = string.Join('&', parameters.Select(p => $"{Uri.EscapeDataString(p.Key)}={Uri.EscapeDataString(p.Value)}"));
        var url = provider.AuthorizationUrl;
        return url + (url.Contains('?') ? '&' : '?') + query;
    }

    /// <summary>
    /// Exchange authorization code to token.
    /// </summary>
    /// <param name="provider">Provider.</param>
    /// <param name="clientId">Client identifier.</param>
    /// <param name="clientSecret">Client secret, optional.</param>
    /// <param name="code">Authorization code.</param>
    /// <param name="redirectUri">Redirect URI used in authorization request.</param>
    /// <param name="pkce">PKCE used in authorization request, null if PKCE is not used.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Token response.</returns>
    public async Task<OAuth2TokenResponse> ExchangeCodeAsync(
        AuthProviderInfo provider,
        string clientId,
        string? clientSecret,
        string code,
        string redirectUri,
        OAuth2Pkce? pkce,
        CancellationToken cancellationToken = default)
    {
        List<KeyValuePair<string, string>> parameters =
        [
            new("grant_type", "authorization_code"),
            new("code", code),
            new("redirect_uri", redirectUri),
        ];
        if (pkce != null)
        {
            parameters.Add(new("code_verifier", pkce.Verifier));
        }
        var response = await PostTokenAsync(provider, clientId, clientSecret, parameters, cancellationToken);
        return EnsureSuccess(response);
    }

    /// <summary>
    /// Refresh the access token.
    /// </summary>
    /// <param name="provider">Provider.</param>
    /// <param name="clientId">Client identifier.</param>
    /// <param name="clientSecret">Client secret, optional.</param>
    /// <param name="refreshToken">Refresh token.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Token response.</returns>
    public async Task<OAuth2TokenResponse> RefreshAsync(
        AuthProviderInfo provider,
        string clientId,
        string? clientSecret,
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        var refreshTokenParamName = string.IsNullOrEmpty(provider.RefreshTokenParamName)
            ? "refresh_token"
            : provider.RefreshTokenParamName;
        var response = await PostTokenAsync(provider, clientId, clientSecret,
        [
            new("grant_type", "refresh_token"),
            new(refreshTokenParamName, refreshToken),
        ], cancellationToken, provider.RefreshTokenUrl);
        return EnsureSuccess(response);
    }

    /// <summary>
    /// Validate the access token by sending GET request to the provider validation URL.
    /// </summary>
    /// <param name="url">Validation URL.</param>
    /// <param name="token">Token to validate.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>True if the token is valid, false if the server rejected it (HTTP 401/403),
    /// null if the result cannot be determined (network error, unexpected status code).</returns>
    public async Task<bool?> ValidateTokenAsync(
        string url,
        AuthToken token,
        CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Authorization = new AuthenticationHeaderValue(
            string.IsNullOrEmpty(token.TokenType) ? AuthToken.TokenTypeBearer : token.TokenType,
            token.AccessToken);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(ApplicationJsonMime));
        try
        {
            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return true;
            }
            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                return false;
            }
            return null;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return null;
        }
    }

    /// <summary>
    /// Start device authorization flow.
    /// </summary>
    /// <param name="provider">Provider.</param>
    /// <param name="clientId">Client identifier.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Device authorization response with user code.</returns>
    public async Task<OAuth2DeviceAuthorizationResponse> StartDeviceAuthorizationAsync(
        AuthProviderInfo provider,
        string clientId,
        CancellationToken cancellationToken = default)
    {
        var parameters = new List<KeyValuePair<string, string>>
        {
            new("client_id", clientId),
        };
        if (provider.Scopes.Count > 0)
        {
            parameters.Add(new("scope", string.Join(' ', provider.Scopes)));
        }
        parameters.AddRange(provider.ExtraParams);

        var (response, statusCode) = await PostAsync(provider.DeviceAuthorizationUrl, parameters,
            SourceGenerationContext.Default.OAuth2DeviceAuthorizationResponse, cancellationToken);
        if (!string.IsNullOrEmpty(response?.Error))
        {
            throw new QueryCatException(string.Format(Resources.Errors.OAuth2Error, response.Error, response.ErrorDescription));
        }
        if (response == null || string.IsNullOrEmpty(response.DeviceCode) || string.IsNullOrEmpty(response.Uri))
        {
            throw new QueryCatException(string.Format(Resources.Errors.OAuth2InvalidResponse,
                provider.DeviceAuthorizationUrl, statusCode));
        }
        return response;
    }

    /// <summary>
    /// Poll token endpoint until user completes device authorization.
    /// </summary>
    /// <param name="provider">Provider.</param>
    /// <param name="clientId">Client identifier.</param>
    /// <param name="clientSecret">Client secret, optional.</param>
    /// <param name="device">Device authorization response.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>Token response.</returns>
    public async Task<OAuth2TokenResponse> PollDeviceTokenAsync(
        AuthProviderInfo provider,
        string clientId,
        string? clientSecret,
        OAuth2DeviceAuthorizationResponse device,
        CancellationToken cancellationToken = default)
    {
        var interval = TimeSpan.FromSeconds(Math.Max(1, device.Interval));
        var deadline = DateTimeOffset.UtcNow.AddSeconds(device.ExpiresIn);
        while (DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(interval, cancellationToken);
            var response = await PostTokenAsync(provider, clientId, clientSecret,
            [
                new("grant_type", DeviceCodeGrantType),
                new("device_code", device.DeviceCode),
            ], cancellationToken);
            switch (response.Error)
            {
                case "authorization_pending":
                    continue;
                case "slow_down":
                    interval += _slowDownIncrement;
                    continue;
                default:
                    return EnsureSuccess(response);
            }
        }
        throw new QueryCatException(Resources.Errors.OAuth2DeviceCodeExpired);
    }

    private async Task<OAuth2TokenResponse> PostTokenAsync(
        AuthProviderInfo provider,
        string clientId,
        string? clientSecret,
        List<KeyValuePair<string, string>> parameters,
        CancellationToken cancellationToken,
        string? tokenUrl = null)
    {
        parameters.Add(new("client_id", clientId));
        if (!string.IsNullOrEmpty(clientSecret))
        {
            parameters.Add(new("client_secret", clientSecret));
        }
        var url = string.IsNullOrEmpty(tokenUrl) ? provider.TokenUrl : tokenUrl;
        var (response, statusCode) = await PostAsync(url, parameters,
            SourceGenerationContext.Default.OAuth2TokenResponse, cancellationToken);
        if (response == null || response.IsEmpty)
        {
            throw new QueryCatException(string.Format(Resources.Errors.OAuth2InvalidResponse, url, statusCode));
        }
        response.Scope = !string.IsNullOrEmpty(response.Scope) ? response.Scope : string.Empty;
        response.Error = !string.IsNullOrEmpty(response.Error) ? response.Error : string.Empty;
        response.ErrorDescription = string.IsNullOrEmpty(response.ErrorDescription) ? response.ErrorDescription : string.Empty;
        return response;
    }

    private async Task<(T? Response, int StatusCode)> PostAsync<T>(
        string url,
        IReadOnlyCollection<KeyValuePair<string, string>> parameters,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> typeInfo,
        CancellationToken cancellationToken) where T : class
    {
        using var formRequest = new HttpRequestMessage(HttpMethod.Post, url);
        formRequest.Content = new FormUrlEncodedContent(parameters);
        // Some providers (GitHub) return form-encoded response unless JSON is requested explicitly.
        formRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(ApplicationJsonMime));

        HttpResponseMessage? response = null;
        try
        {
            response = await _httpClient.SendAsync(formRequest, cancellationToken);
            var statusCode = (int)response.StatusCode;

            // Form URL is not supported? Try again with "application/json".
            if (response.StatusCode == HttpStatusCode.UnsupportedMediaType)
            {
                response.Dispose();
                using var jsonRequest = new HttpRequestMessage(HttpMethod.Post, url);
                jsonRequest.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(ApplicationJsonMime));
                jsonRequest.Content = new StringContent(
                    JsonSerializer.Serialize(
                        parameters.ToDictionary(k => k.Key, v => v.Value), SourceGenerationContext.Default.DictionaryStringString),
                    Encoding.UTF8,
                    ApplicationJsonMime);
                response = await _httpClient.SendAsync(jsonRequest, cancellationToken);
                statusCode = (int)response.StatusCode;
            }

            var content = await response.Content.ReadAsStringAsync(cancellationToken);
            try
            {
                return (JsonSerializer.Deserialize(content, typeInfo), statusCode);
            }
            catch (JsonException)
            {
                return (null, statusCode);
            }
        }
        finally
        {
            response?.Dispose();
        }
    }

    private static OAuth2TokenResponse EnsureSuccess(OAuth2TokenResponse response)
    {
        if (!string.IsNullOrEmpty(response.Error))
        {
            throw new QueryCatException(string.Format(Resources.Errors.OAuth2Error, response.Error, response.ErrorDescription));
        }
        if (string.IsNullOrEmpty(response.AccessToken))
        {
            throw new QueryCatException(string.Format(Resources.Errors.OAuth2Error, "invalid_response", string.Empty));
        }
        return response;
    }

    private static string Base64UrlEncode(byte[] data)
        => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    /// <summary>
    /// Try to extract the expiration time ("exp" claim, RFC 7519) from a JWT access token.
    /// </summary>
    /// <param name="accessToken">Access token.</param>
    /// <returns>Expiration time in Unix seconds or null if the token is not a JWT or has no "exp" claim.</returns>
    private static long? TryGetJwtExpiration(string accessToken)
    {
        if (string.IsNullOrEmpty(accessToken))
        {
            return null;
        }
        var parts = accessToken.Split('.');
        if (parts.Length != 3 || string.IsNullOrEmpty(parts[1]))
        {
            return null;
        }
        try
        {
            var payload = parts[1].Replace('-', '+').Replace('_', '/');
            payload = (payload.Length % 4) switch
            {
                2 => payload + "==",
                3 => payload + "=",
                _ => payload,
            };
            using var document = JsonDocument.Parse(Convert.FromBase64String(payload));
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("exp", out var exp))
            {
                return null;
            }
            if (exp.ValueKind == JsonValueKind.Number && exp.TryGetInt64(out var number))
            {
                return number;
            }
            if (exp.ValueKind == JsonValueKind.String
                && long.TryParse(exp.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
            {
                return number;
            }
            return null;
        }
        catch (Exception ex) when (ex is FormatException or JsonException)
        {
            return null;
        }
    }

    /// <summary>
    /// Create stored token from token response. If the response does not contain expiration,
    /// try to decode the access token as JWT and use its "exp" claim.
    /// </summary>
    /// <param name="response">Token response.</param>
    /// <param name="previous">Previous token to keep refresh token if the new one is not issued.</param>
    /// <returns>Instance of <see cref="StoredAuthToken" />.</returns>
    public static StoredAuthToken CreateStoredToken(OAuth2TokenResponse response, StoredAuthToken? previous = null)
    {
        var scopes = !string.IsNullOrEmpty(response.Scope)
            ? response.Scope.Split([' ', ','],
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList()
            : previous?.Scopes;
        var expiresAt = response.ExpiresIn > 0
            ? DateTimeOffset.UtcNow.AddSeconds(response.ExpiresIn.Value).ToUnixTimeSeconds()
            : (long?)null;
        expiresAt ??= TryGetJwtExpiration(response.AccessToken);
        return new StoredAuthToken
        {
            Type = AuthType.OAuth2,
            AccessToken = response.AccessToken,
            TokenType = response.TokenType,
            RefreshToken =
                (!string.IsNullOrEmpty(response.RefreshToken) ? response.RefreshToken : previous?.RefreshToken) ??
                string.Empty,
            ExpiresAt = expiresAt,
            Scopes = scopes ?? [],
            ClientId = previous?.ClientId ?? string.Empty,
            ClientSecret = previous?.ClientSecret ?? string.Empty,
        };
    }

    /// <summary>
    /// OAuth2 token endpoint response (RFC 6749, section 5).
    /// </summary>
    public sealed class OAuth2TokenResponse : IJsonOnDeserialized
    {
        [JsonPropertyName("access_token")]
        public string AccessToken { get; set; } = string.Empty;

        [JsonPropertyName("token_type")]
        public string TokenType { get; set; } = string.Empty;

        [JsonPropertyName("expires_in")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public long? ExpiresIn { get; set; }

        [JsonPropertyName("refresh_token")]
        public string RefreshToken { get; set; } = string.Empty;

        [JsonPropertyName("scope")]
        public string Scope { get; set; } = string.Empty;

        [JsonPropertyName("error")]
        public string Error { get; set; } = string.Empty;

        [JsonPropertyName("error_description")]
        public string ErrorDescription { get; set; } = string.Empty;

        [JsonExtensionData]
        public Dictionary<string, JsonElement> AdditionalProperties { get; set; } = [];

        [JsonIgnore]
        public bool IsEmpty => string.IsNullOrEmpty(AccessToken) && string.IsNullOrEmpty(Error);

        /// <inheritdoc />
        public void OnDeserialized()
        {
            AccessToken = GetPrefixedString("access", AccessToken);
            RefreshToken = GetPrefixedString("refresh", RefreshToken);
            ExpiresIn ??= GetPrefixedExpiresIn();
        }

        private string GetPrefixedString(string prefix, string value)
        {
            if (!string.IsNullOrEmpty(value))
            {
                return value;
            }
            foreach (var property in AdditionalProperties)
            {
                if (property.Key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.String)
                {
                    return property.Value.GetString() ?? string.Empty;
                }
            }
            return value;
        }

        private long? GetPrefixedExpiresIn()
        {
            foreach (var property in AdditionalProperties)
            {
                if (!property.Key.StartsWith("expires", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                if (property.Value.ValueKind == JsonValueKind.Number && property.Value.TryGetInt64(out var number))
                {
                    return number;
                }
                if (property.Value.ValueKind == JsonValueKind.String
                    && long.TryParse(property.Value.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out number))
                {
                    return number;
                }
            }
            return null;
        }
    }

    /// <summary>
    /// OAuth2 device authorization response (RFC 8628, section 3.2).
    /// </summary>
    public sealed class OAuth2DeviceAuthorizationResponse
    {
        [JsonPropertyName("device_code")]
        public string DeviceCode { get; set; } = string.Empty;

        [JsonPropertyName("user_code")]
        public string UserCode { get; set; } = string.Empty;

        [JsonPropertyName("verification_uri")]
        public string? VerificationUri { get; set; }

        /// <summary>
        /// Non-standard name used by some providers (f.e. Google).
        /// </summary>
        [JsonPropertyName("verification_url")]
        public string? VerificationUrl { get; set; }

        [JsonPropertyName("verification_uri_complete")]
        public string? VerificationUriComplete { get; set; }

        [JsonPropertyName("expires_in")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public long ExpiresIn { get; set; } = 900;

        [JsonPropertyName("interval")]
        [JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)]
        public long Interval { get; set; } = 5;

        [JsonPropertyName("error")]
        public string? Error { get; set; }

        [JsonPropertyName("error_description")]
        public string? ErrorDescription { get; set; }

        /// <summary>
        /// The URI the user should visit.
        /// </summary>
        [JsonIgnore]
        public string Uri => VerificationUri ?? VerificationUrl ?? string.Empty;
    }

    /// <summary>
    /// PKCE code verifier and challenge (RFC 7636).
    /// </summary>
    /// <param name="Verifier">Code verifier.</param>
    /// <param name="Challenge">S256 code challenge.</param>
    public sealed record OAuth2Pkce(string Verifier, string Challenge);
}
