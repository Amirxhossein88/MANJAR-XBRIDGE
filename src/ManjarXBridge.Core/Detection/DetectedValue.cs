using System;

namespace ManjarXBridge.Core.Detection
{
    /// <summary>
    /// A hardware value together with its detection source and confidence.
    /// Unknown values are never invented: <see cref="HasValue"/> is false and the UI shows "Unknown".
    /// </summary>
    public sealed class DetectedValue<T>
    {
        public T Value { get; set; }
        public string Source { get; set; }
        public ConfidenceLevel Confidence { get; set; } = ConfidenceLevel.Unknown;
        public bool HasValue { get; set; }

        public DetectedValue()
        {
        }

        public DetectedValue(T value, string source, ConfidenceLevel confidence = ConfidenceLevel.High)
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }
            Value = value;
            Source = source;
            Confidence = confidence;
            HasValue = true;
        }

        public static DetectedValue<T> Unknown(string source)
        {
            return new DetectedValue<T>
            {
                HasValue = false,
                Source = source,
                Confidence = ConfidenceLevel.Unknown
            };
        }

        /// <summary>Value read through an indirect or partially reliable path (e.g. registry fallback).</summary>
        public static DetectedValue<T> Fallback(T value, string source, ConfidenceLevel confidence = ConfidenceLevel.Medium)
        {
            return new DetectedValue<T>(value, source, confidence);
        }

        public string Display => HasValue && Value != null ? Convert.ToString(Value) : "Unknown";

        public override string ToString() => Display;
    }
}
