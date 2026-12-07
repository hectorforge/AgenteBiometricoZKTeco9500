using System.Net.Http.Json;
using System.Text.Json;

namespace PresenciaBiometricAgent.api
{
    public class BackendClient : IDisposable
    {
        private readonly HttpClient _httpClient;

        public BackendClient(string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException("La URL base del backend no puede estar vacía.", nameof(baseUrl));

            _httpClient = new HttpClient
            {
                BaseAddress = new Uri(baseUrl.TrimEnd('/') + "/"),
                Timeout = TimeSpan.FromSeconds(15)
            };
        }

        public async Task<(bool Success, string Message)> CheckHealthAsync()
        {
            // Intentar endpoint de salud común; si no existe, probar la raíz.
            string[] probes = ["actuator/health", "health", "api/health", ""];
            Exception? last = null;

            foreach (string probe in probes)
            {
                try
                {
                    using var response = await _httpClient.GetAsync(probe);
                    if (response.IsSuccessStatusCode)
                    {
                        string body = await response.Content.ReadAsStringAsync();
                        return (true, $"Backend disponible ({(int)response.StatusCode}) en /{probe}. {TrimBody(body)}");
                    }

                    // 404 en probe no es concluyente; seguir probando.
                    if (response.StatusCode != System.Net.HttpStatusCode.NotFound)
                    {
                        string body = await response.Content.ReadAsStringAsync();
                        last = new HttpRequestException($"HTTP {(int)response.StatusCode}: {TrimBody(body)}");
                    }
                }
                catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or UriFormatException)
                {
                    last = ex;
                }
            }

            return (false, $"No se pudo contactar el backend: {last?.Message ?? "sin respuesta"}");
        }

        public async Task<(bool Success, string Message)> EnviarTemplateAsync(long studentId, int fingerIndex, byte[] templateBytes)
        {
            if (templateBytes is null || templateBytes.Length == 0)
                return (false, "El template biométrico está vacío.");

            var payload = new BiometricEnrollmentRequest
            {
                StudentId = studentId,
                FingerIndex = fingerIndex,
                TemplateBase64 = Convert.ToBase64String(templateBytes)
            };

            try
            {
                using var response = await _httpClient.PostAsJsonAsync("api/biometric-enrollments", payload);
                string body = await response.Content.ReadAsStringAsync();

                if (response.IsSuccessStatusCode)
                {
                    return (true, $"Registrado correctamente ({(int)response.StatusCode}): {TrimBody(body)}");
                }

                return (false, $"Error ({(int)response.StatusCode}): {TrimBody(body)}");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
            {
                return (false, $"Error de comunicación con backend: {ex.Message}");
            }
        }

        private static string TrimBody(string? body)
        {
            if (string.IsNullOrWhiteSpace(body)) return "(sin cuerpo)";
            body = body.Trim();
            return body.Length > 300 ? body[..300] + "..." : body;
        }

        public void Dispose()
        {
            _httpClient.Dispose();
        }
    }
}
