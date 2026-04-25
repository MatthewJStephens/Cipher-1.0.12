using System;
using System.IO;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WpfRSA.Ecc
{
    /// <summary>
    /// JSON DTO for a custom short-Weierstrass curve. The schema is
    /// intentionally minimal so it doubles as the public exchange format
    /// for test-vector files (expansion plan \u00A73.6) and as the persistence
    /// format for the in-app custom curve editor (audit item 10).
    ///
    /// All BigInteger fields are serialised as decimal strings to dodge
    /// JSON's 64-bit integer ceiling. Hex inputs from the UI are parsed via
    /// <see cref="CustomCurveValidator.ParseInteger"/> before reaching here.
    /// </summary>
    public sealed class CustomCurveDocument
    {
        [JsonPropertyName("schema")] public string Schema { get; set; } = "wpfrsa.curve/v1";
        [JsonPropertyName("name")]   public string Name { get; set; }
        [JsonPropertyName("family")] public string Family { get; set; } = "short-weierstrass";

        // Decimal string representations \u2014 see class remarks.
        [JsonPropertyName("a")]  public string A { get; set; }
        [JsonPropertyName("b")]  public string B { get; set; }
        [JsonPropertyName("p")]  public string P { get; set; }
        [JsonPropertyName("gx")] public string Gx { get; set; }
        [JsonPropertyName("gy")] public string Gy { get; set; }
        [JsonPropertyName("n")]  public string N { get; set; }
        [JsonPropertyName("h")]  public int H { get; set; } = 1;

        [JsonPropertyName("notes")] public string Notes { get; set; }
    }

    /// <summary>
    /// File-format helpers for <see cref="CustomCurveDocument"/>. Kept separate
    /// from the DTO so test code can unit-test parsing without touching disk.
    /// </summary>
    public static class CustomCurveJson
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        public static string Serialize(CustomCurveDocument doc)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            return JsonSerializer.Serialize(doc, Options);
        }

        public static CustomCurveDocument Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON payload is empty.", nameof(json));
            var doc = JsonSerializer.Deserialize<CustomCurveDocument>(json, Options);
            if (doc == null) throw new InvalidDataException("JSON did not deserialise to a CustomCurveDocument.");
            if (!string.Equals(doc.Family, "short-weierstrass", StringComparison.OrdinalIgnoreCase))
                throw new NotSupportedException(
                    $"Curve family '{doc.Family}' is not supported by the short-Weierstrass editor.");
            return doc;
        }

        /// <summary>
        /// Materialises the DTO into an <see cref="EllipticCurveParameters"/>
        /// instance and runs the full validator. Throws if validation fails;
        /// callers must surface the validation result to the user (no silent
        /// fallback per project spec).
        /// </summary>
        public static EllipticCurveParameters ToCurveParameters(
            CustomCurveDocument doc, out CustomCurveValidationResult validation)
        {
            if (doc == null) throw new ArgumentNullException(nameof(doc));
            BigInteger a  = CustomCurveValidator.ParseInteger(doc.A);
            BigInteger b  = CustomCurveValidator.ParseInteger(doc.B);
            BigInteger p  = CustomCurveValidator.ParseInteger(doc.P);
            BigInteger gx = CustomCurveValidator.ParseInteger(doc.Gx);
            BigInteger gy = CustomCurveValidator.ParseInteger(doc.Gy);
            BigInteger n  = CustomCurveValidator.ParseInteger(doc.N);

            validation = CustomCurveValidator.Validate(a, b, p, gx, gy, n, doc.H);
            if (!validation.IsValid)
                throw new InvalidDataException("Custom curve failed validation: " + string.Join("; ", validation.Errors));

            return new EllipticCurveParameters(
                name: string.IsNullOrWhiteSpace(doc.Name) ? "Custom Curve" : doc.Name,
                a: a, b: b, p: p,
                gx: gx.ToString("X"), gy: gy.ToString("X"),
                n: n, h: doc.H);
        }

        public static CustomCurveDocument FromCurveParameters(EllipticCurveParameters curve)
        {
            if (curve == null) throw new ArgumentNullException(nameof(curve));
            return new CustomCurveDocument
            {
                Name = curve.Name,
                A    = curve.A.ToString(),
                B    = curve.B.ToString(),
                P    = curve.P.ToString(),
                Gx   = CustomCurveValidator.ParseInteger(curve.Gx).ToString(),
                Gy   = CustomCurveValidator.ParseInteger(curve.Gy).ToString(),
                N    = curve.N.ToString(),
                H    = curve.H,
            };
        }
    }
}
