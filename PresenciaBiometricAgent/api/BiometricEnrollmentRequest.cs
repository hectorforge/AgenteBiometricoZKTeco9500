using System.Text.Json.Serialization;

namespace PresenciaBiometricAgent.api
{
    public class BiometricEnrollmentRequest
    {
        [JsonPropertyName("studentCode")]
        public required string StudentCode { get; init; }

        [JsonPropertyName("operatorCode")]
        public required string OperatorCode { get; init; }

        [JsonPropertyName("fingerCount")]
        public int FingerCount { get; init; }

        [JsonPropertyName("registeredFinger")]
        public required string RegisteredFinger { get; init; }

        [JsonPropertyName("biometricTemplateBase64")]
        public required string BiometricTemplateBase64 { get; init; }

        [JsonPropertyName("comparisonRevision")]
        public required long ComparisonRevision { get; init; }
    }
}
