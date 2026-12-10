using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace PresenciaBiometricAgent.api
{
    internal sealed class BackendClient : IDisposable
    {
        private readonly HttpClient _httpClient;

        public BackendClient(string baseUrl, string? accessToken = null)
        {
            if (!Uri.TryCreate(baseUrl, UriKind.Absolute, out var address)
                || (address.Scheme != Uri.UriSchemeHttp && address.Scheme != Uri.UriSchemeHttps)
                || address.UserInfo.Length > 0 || address.Query.Length > 0 || address.Fragment.Length > 0)
            {
                throw new ArgumentException("Ingrese una URL válida del backend, por ejemplo http://localhost:8080.");
            }
            if (address.Scheme != Uri.UriSchemeHttps && !address.IsLoopback)
                throw new ArgumentException("Usa HTTPS si el backend está en otro equipo.");

            string apiUrl = address.AbsoluteUri.TrimEnd('/');
            if (!address.AbsolutePath.TrimEnd('/').EndsWith("/api/v1", StringComparison.Ordinal))
                apiUrl += "/api/v1";

            _httpClient = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
            {
                BaseAddress = new Uri(apiUrl + "/"),
                Timeout = TimeSpan.FromSeconds(15)
            };

            if (accessToken != null)
                _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        public async Task<(bool Success, string Message)> CheckHealthAsync()
        {
            using var response = await _httpClient.GetAsync("auth/me");
            var body = await ReadResponseAsync<JsonElement>(response);
            if (response.StatusCode == HttpStatusCode.OK && body?.IsSuccess == true)
                return (true, "El backend respondió.");

            if (response.StatusCode == HttpStatusCode.Unauthorized && body?.Status == 401)
                return (true, "El backend respondió.");

            return (false, ErrorMessage(response, body?.Message));
        }

        public async Task<(StudentDetails? Student, string Message)> FindStudentByCodeAsync(string studentCode)
        {
            using var response = await _httpClient.GetAsync("students/code/" + Uri.EscapeDataString(studentCode));
            var body = await ReadResponseAsync<StudentDetails>(response);
            if (!response.IsSuccessStatusCode)
                return (null, ProtectedRequestError(response, body?.Message));

            if (body?.IsSuccess == true && body.Details is { } student && student.Id != Guid.Empty)
                return (student, string.Empty);

            return (null, "La respuesta del backend no contiene el ID del estudiante.");
        }

        public async Task<(BackendSession? Session, string Message)> LoginAsync(string username, string password)
        {
            using var response = await _httpClient.PostAsJsonAsync("auth/login", new { username, password });
            var body = await ReadResponseAsync<LoginDetails>(response);
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return (null, "No se pudo iniciar sesión. Revisa tu usuario y contraseña.");
            if (response.StatusCode == HttpStatusCode.Forbidden)
                return (null, "El backend rechazó el acceso. Pide al administrador que revise tu cuenta.");
            if (!response.IsSuccessStatusCode || body?.IsSuccess != true)
                return (null, "El backend no pudo validar la sesión. Verifica la URL y vuelve a intentar.");

            var details = body.Details;
            string? operatorCode = details?.User?.Username;
            if (details == null || string.IsNullOrWhiteSpace(details.AccessToken)
                || string.IsNullOrWhiteSpace(details.RefreshToken) || string.IsNullOrWhiteSpace(operatorCode)
                || details.ExpiresIn <= 0)
            {
                return (null, "La respuesta de inicio de sesión no contiene los datos de la cuenta.");
            }

            if (details.User?.Role is not ("OPERATOR" or "ADMINISTRATOR"))
            {
                await LogoutAsync(details.RefreshToken);
                return (null, "Esta cuenta no tiene permiso para enrolar huellas.");
            }

            return (new BackendSession(details.AccessToken, details.RefreshToken, operatorCode,
                DateTimeOffset.UtcNow.AddSeconds(details.ExpiresIn)), "Sesión iniciada.");
        }

        public async Task<(bool Success, string Message)> LogoutAsync(string refreshToken)
        {
            using var response = await _httpClient.PostAsJsonAsync("auth/logout", new { refreshToken });
            var body = await ReadResponseAsync<JsonElement>(response);
            return response.IsSuccessStatusCode && body?.IsSuccess == true
                ? (true, "Sesión cerrada.")
                : (false, ErrorMessage(response, body?.Message));
        }

        public async Task<(TemplateSnapshot? Snapshot, string Message)> GetComparisonTemplatesAsync()
        {
            using var response = await _httpClient.GetAsync("biometric-enrollments/comparison-templates");
            var body = await ReadResponseAsync<TemplateSnapshot>(response);
            if (response.IsSuccessStatusCode && body?.IsSuccess == true
                && body.Details is { Revision: >= 0, Templates: not null } snapshot)
            {
                return (snapshot, string.Empty);
            }

            return (null, ProtectedRequestError(response, body?.Message));
        }

        public async Task<(bool Success, bool NeedsComparison, string Message)> EnviarTemplateAsync(
            string studentCode, string operatorCode, string registeredFinger, int fingerCount, byte[] templateBytes,
            long comparisonRevision)
        {
            var payload = new BiometricEnrollmentRequest
            {
                StudentCode = studentCode,
                OperatorCode = operatorCode,
                FingerCount = fingerCount,
                RegisteredFinger = registeredFinger,
                BiometricTemplateBase64 = Convert.ToBase64String(templateBytes),
                ComparisonRevision = comparisonRevision
            };

            using var response = await _httpClient.PostAsJsonAsync("biometric-enrollments", payload);
            var body = await ReadResponseAsync<EnrollmentDetails>(response);
            if (!response.IsSuccessStatusCode)
                return (false, response.StatusCode == HttpStatusCode.Conflict,
                    ProtectedRequestError(response, body?.Message));

            if (response.StatusCode == HttpStatusCode.Created && body?.IsSuccess == true
                && body.Details?.StudentCode == studentCode && body.Details.OperatorCode == operatorCode
                && body.Details.StudentBiometricallyEnrolled)
            {
                return (true, false, body.Message ?? "Empadronamiento biométrico confirmado.");
            }

            return (false, false, "La respuesta del backend no confirmó el empadronamiento del estudiante.");
        }

        private static async Task<ApiResponse<T>?> ReadResponseAsync<T>(HttpResponseMessage response)
        {
            try
            {
                return await response.Content.ReadFromJsonAsync<ApiResponse<T>>();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static string ErrorMessage(HttpResponseMessage response, string? message) =>
            message == null ? $"El backend respondió con HTTP {(int)response.StatusCode}."
                : $"HTTP {(int)response.StatusCode}: {message}";

        private static string ProtectedRequestError(HttpResponseMessage response, string? message) =>
            response.StatusCode == HttpStatusCode.Unauthorized
                ? "HTTP 401: Cierre sesión y vuelva a ingresar para renovar el acceso."
                : ErrorMessage(response, message);

        public void Dispose() => _httpClient.Dispose();

        public sealed record StudentDetails(Guid Id, string FirstNames, string LastNames);
        public sealed record ComparisonTemplate(Guid StudentId, byte[] Template);
        public sealed record TemplateSnapshot(long? Revision, ComparisonTemplate[] Templates);
        private sealed record ApiResponse<T>(bool IsSuccess, int Status, string? Message, T? Details);
        private sealed record LoginUser(string? Username, string? Role);
        private sealed record LoginDetails(string? AccessToken, string? RefreshToken, long ExpiresIn, LoginUser? User);
        private sealed record EnrollmentDetails(string StudentCode, string OperatorCode, bool StudentBiometricallyEnrolled);
    }

    internal sealed record BackendSession(string AccessToken, string RefreshToken, string Username, DateTimeOffset ExpiresAt);
}
