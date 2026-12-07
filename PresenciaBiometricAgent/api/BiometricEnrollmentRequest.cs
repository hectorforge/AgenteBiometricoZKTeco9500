using System.Text.Json.Serialization;

namespace PresenciaBiometricAgent.api
{
    public class BiometricEnrollmentRequest
    {
        [JsonPropertyName("studentId")]
        public long StudentId { get; set; }

        [JsonPropertyName("fingerIndex")]
        public int FingerIndex { get; set; }

        [JsonPropertyName("templateBase64")]
        public string TemplateBase64 { get; set; } = string.Empty;
    }
}
