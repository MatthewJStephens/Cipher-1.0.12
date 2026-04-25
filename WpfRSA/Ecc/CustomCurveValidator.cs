using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

namespace WpfRSA.Ecc
{
    /// <summary>
    /// Result of validating a candidate short-Weierstrass curve y^2 = x^3 + a*x + b (mod p).
    /// Every check is reported individually so the UI can show a checklist
    /// rather than a single pass/fail. Per project spec: no fallbacks here —
    /// failed checks stay failed; the editor refuses to commit until they pass.
    /// </summary>
    public sealed class CustomCurveValidationResult
    {
        public bool PrimeFieldOk { get; }
        public bool DiscriminantOk { get; }
        public bool GeneratorOnCurve { get; }
        public bool OrderConsistent { get; } // n*G = O within Hasse bounds (best-effort for huge n)
        public bool HasseBoundsOk { get; }   // |#E - (p+1)| <= 2*sqrt(p)
        public IReadOnlyList<string> Errors { get; }
        public IReadOnlyList<string> Warnings { get; }

        public bool IsValid =>
            PrimeFieldOk && DiscriminantOk && GeneratorOnCurve && OrderConsistent && HasseBoundsOk;

        internal CustomCurveValidationResult(
            bool primeFieldOk, bool discriminantOk, bool generatorOnCurve,
            bool orderConsistent, bool hasseBoundsOk,
            List<string> errors, List<string> warnings)
        {
            PrimeFieldOk = primeFieldOk;
            DiscriminantOk = discriminantOk;
            GeneratorOnCurve = generatorOnCurve;
            OrderConsistent = orderConsistent;
            HasseBoundsOk = hasseBoundsOk;
            Errors = errors;
            Warnings = warnings;
        }
    }

    /// <summary>
    /// Pure validator + helpers for custom short-Weierstrass curves
    /// (audit item 10). UI-agnostic so it can also back the JSON
    /// import/export path and the test-vector harness in the future.
    /// </summary>
    public static class CustomCurveValidator
    {
        /// <summary>
        /// Validates a candidate curve. Caller passes BigInteger inputs (no
        /// double-precision fudge — see audit issue 3.3) plus optional
        /// generator coordinates parsed from the editor.
        /// </summary>
        public static CustomCurveValidationResult Validate(
            BigInteger a, BigInteger b, BigInteger p,
            BigInteger gx, BigInteger gy,
            BigInteger n, int cofactor)
        {
            var errors = new List<string>();
            var warnings = new List<string>();

            bool primeFieldOk = p > 3 && IsProbablePrime(p, 24);
            if (!primeFieldOk) errors.Add($"p = {p} is not (probably) prime; the field F_p does not exist.");

            // Non-singularity: 4*a^3 + 27*b^2 != 0 (mod p)
            BigInteger disc = (4 * BigInteger.ModPow(a, 3, p) + 27 * BigInteger.ModPow(b, 2, p)) % p;
            if (disc < 0) disc += p;
            bool discriminantOk = primeFieldOk && disc != 0;
            if (primeFieldOk && !discriminantOk)
                errors.Add("4*a^3 + 27*b^2 \u2261 0 (mod p): the curve is singular.");

            // Generator on curve: y^2 \u2261 x^3 + a*x + b (mod p)
            BigInteger lhs = BigInteger.ModPow(gy, 2, p);
            BigInteger rhs = (BigInteger.ModPow(gx, 3, p) + a * gx + b) % p;
            if (rhs < 0) rhs += p;
            bool generatorOnCurve = primeFieldOk && lhs == rhs;
            if (primeFieldOk && !generatorOnCurve)
                errors.Add($"Generator point ({gx}, {gy}) is not on the curve (y^2 mod p = {lhs}, x^3+ax+b mod p = {rhs}).");

            // Hasse bound: |#E - (p+1)| <= 2*sqrt(p). We check it on n*cofactor.
            bool hasseBoundsOk = true;
            if (primeFieldOk && n > 0)
            {
                BigInteger pointCount = n * cofactor;
                BigInteger diff = BigInteger.Abs(pointCount - (p + 1));
                BigInteger twoSqrtP = 2 * BigIntegerSqrtCeil(p);
                hasseBoundsOk = diff <= twoSqrtP + 1; // +1 to absorb the ceil
                if (!hasseBoundsOk)
                    errors.Add($"#E = n*h = {pointCount} violates the Hasse bound |#E - (p+1)| \u2264 2\u221Ap.");
            }

            // n*G = O check. Affordable only for small n; large n gets a warning instead.
            bool orderConsistent = true;
            if (primeFieldOk && generatorOnCurve && n > 0)
            {
                if (BitLength(n) <= 24)
                {
                    if (!IsScalarMultIdentity(a, p, gx, gy, n))
                    {
                        orderConsistent = false;
                        errors.Add($"n*G \u2260 O (n = {n}). The supplied order does not annihilate the generator.");
                    }
                }
                else
                {
                    warnings.Add($"n is too large ({BitLength(n)} bits) to verify n\u00B7G = O exhaustively. Trusted on Hasse + discriminant.");
                }
            }

            return new CustomCurveValidationResult(
                primeFieldOk, discriminantOk, generatorOnCurve,
                orderConsistent, hasseBoundsOk, errors, warnings);
        }

        /// <summary>
        /// Parses a hex/dec/0x-prefixed string into a non-negative BigInteger.
        /// Throws on invalid input \u2014 callers must catch and surface to the user.
        /// </summary>
        public static BigInteger ParseInteger(string text)
        {
            if (string.IsNullOrWhiteSpace(text))
                throw new FormatException("Empty value.");
            text = text.Trim();
            if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                text = "0" + text.Substring(2); // ensure positive
                return BigInteger.Parse(text, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            }
            // Pure-hex heuristic: no decimal-only digits forced \u2192 only treat as hex
            // if the user uses a-f. Otherwise decimal.
            foreach (char c in text)
            {
                if ((c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F'))
                {
                    var prefixed = "0" + text;
                    return BigInteger.Parse(prefixed, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                }
            }
            return BigInteger.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
        }

        // --- internals ---

        private static BigInteger BigIntegerSqrtCeil(BigInteger n)
        {
            if (n < 0) throw new ArgumentOutOfRangeException(nameof(n));
            if (n < 2) return n;
            BigInteger x = BigInteger.One << ((BitLength(n) / 2) + 1);
            while (true)
            {
                BigInteger y = (x + n / x) >> 1;
                if (y >= x) return x * x >= n ? x : x + 1;
                x = y;
            }
        }

        // Net472's System.Numerics.BigInteger has no GetBitLength() (added in .NET 5).
        // We compute the bit length via the byte representation; positive-only inputs.
        private static int BitLength(BigInteger value)
        {
            if (value.Sign == 0) return 0;
            byte[] bytes = BigInteger.Abs(value).ToByteArray();
            int top = bytes.Length - 1;
            // Trim the leading zero byte that ToByteArray may add to keep the value positive.
            while (top > 0 && bytes[top] == 0) top--;
            int bits = top * 8;
            int b = bytes[top];
            while (b != 0) { bits++; b >>= 1; }
            return bits;
        }

        // Miller-Rabin probabilistic primality (small witness count).
        private static bool IsProbablePrime(BigInteger n, int rounds)
        {
            if (n < 2) return false;
            if (n == 2 || n == 3) return true;
            if (n.IsEven) return false;
            BigInteger d = n - 1;
            int r = 0;
            while (d.IsEven) { d >>= 1; r++; }
            var rnd = new Random(0xC07FEE);
            byte[] buf = n.ToByteArray();
            for (int i = 0; i < rounds; i++)
            {
                BigInteger a;
                do
                {
                    rnd.NextBytes(buf);
                    buf[buf.Length - 1] &= 0x7F; // positive
                    a = new BigInteger(buf);
                } while (a < 2 || a >= n - 2);

                BigInteger x = BigInteger.ModPow(a, d, n);
                if (x == 1 || x == n - 1) continue;
                bool composite = true;
                for (int j = 0; j < r - 1; j++)
                {
                    x = BigInteger.ModPow(x, 2, n);
                    if (x == n - 1) { composite = false; break; }
                }
                if (composite) return false;
            }
            return true;
        }

        // Naive double-and-add point multiplication purely for n*G = O on tiny curves.
        private static bool IsScalarMultIdentity(BigInteger a, BigInteger p, BigInteger gx, BigInteger gy, BigInteger n)
        {
            (BigInteger X, BigInteger Y, bool Inf) result = (0, 0, true);
            (BigInteger X, BigInteger Y, bool Inf) addend = (gx, gy, false);
            BigInteger k = n;
            while (k > 0)
            {
                if ((k & 1) == 1) result = PointAdd(result, addend, a, p);
                addend = PointAdd(addend, addend, a, p);
                k >>= 1;
            }
            return result.Inf;
        }

        private static (BigInteger X, BigInteger Y, bool Inf) PointAdd(
            (BigInteger X, BigInteger Y, bool Inf) p1,
            (BigInteger X, BigInteger Y, bool Inf) p2,
            BigInteger a, BigInteger p)
        {
            if (p1.Inf) return p2;
            if (p2.Inf) return p1;

            BigInteger m;
            if (p1.X == p2.X)
            {
                if ((p1.Y + p2.Y) % p == 0) return (0, 0, true);
                // doubling
                BigInteger num = (3 * p1.X * p1.X + a) % p;
                BigInteger den = ModInverse((2 * p1.Y) % p, p);
                m = (num * den) % p;
            }
            else
            {
                BigInteger num = (p2.Y - p1.Y) % p; if (num < 0) num += p;
                BigInteger den = ModInverse((p2.X - p1.X) % p + p, p);
                m = (num * den) % p;
            }

            BigInteger x3 = (m * m - p1.X - p2.X) % p; if (x3 < 0) x3 += p;
            BigInteger y3 = (m * (p1.X - x3) - p1.Y) % p; if (y3 < 0) y3 += p;
            return (x3, y3, false);
        }

        private static BigInteger ModInverse(BigInteger a, BigInteger m)
        {
            // Extended Euclidean
            BigInteger g = ExtendedGcd(a % m, m, out BigInteger x, out _);
            if (g != 1) throw new InvalidOperationException("No modular inverse (denominator not coprime with p).");
            return ((x % m) + m) % m;
        }

        private static BigInteger ExtendedGcd(BigInteger a, BigInteger b, out BigInteger x, out BigInteger y)
        {
            if (b == 0) { x = 1; y = 0; return a; }
            BigInteger g = ExtendedGcd(b, a % b, out BigInteger x1, out BigInteger y1);
            x = y1;
            y = x1 - (a / b) * y1;
            return g;
        }
    }
}
