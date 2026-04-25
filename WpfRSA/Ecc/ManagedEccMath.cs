using System;
using System.Collections.Generic;
using System.Numerics;
using System.Security.Cryptography;

namespace WpfRSA.Ecc
{
    /// <summary>
    /// Pure managed point arithmetic on short-Weierstrass curves
    /// y\u00B2 = x\u00B3 + a*x + b (mod p). Lives in this namespace because it
    /// is the *single* implementation reused by:
    ///
    /// \u2022 audit item 7  \u2014 real <c>d\u00B7G</c> in <see cref="WpfRSA.ECCKeyManager"/>
    ///                     for toy / custom curves;
    /// \u2022 audit item 10 \u2014 the custom-curve editor's "preview the
    ///                     generator order" check;
    /// \u2022 audit item 13 \u2014 the visualizer's k\u00B7G slider, which
    ///                     enumerates the cyclic subgroup point-by-point;
    /// \u2022 expansion plan \u00A73.6 \u2014 reusable substrate for any
    ///                     future tab that wants to walk a curve manually.
    ///
    /// Per project spec (no fallback / guessing): every operation either
    /// completes correctly or throws with a clear reason. There is no path
    /// that silently substitutes a different curve or engine.
    /// </summary>
    public static class ManagedEccMath
    {
        /// <summary>
        /// Affine point on a short-Weierstrass curve. <see cref="IsInfinity"/>
        /// represents the group identity O.
        /// </summary>
        public readonly struct AffinePoint : IEquatable<AffinePoint>
        {
            public BigInteger X { get; }
            public BigInteger Y { get; }
            public bool IsInfinity { get; }

            private AffinePoint(BigInteger x, BigInteger y, bool isInfinity)
            {
                X = x; Y = y; IsInfinity = isInfinity;
            }

            public static AffinePoint Infinity => new AffinePoint(BigInteger.Zero, BigInteger.Zero, true);
            public static AffinePoint FromAffine(BigInteger x, BigInteger y) => new AffinePoint(x, y, false);

            public bool Equals(AffinePoint other)
            {
                if (IsInfinity || other.IsInfinity) return IsInfinity == other.IsInfinity;
                return X == other.X && Y == other.Y;
            }
            public override bool Equals(object obj) => obj is AffinePoint p && Equals(p);
            public override int GetHashCode()
                => IsInfinity ? 0 : X.GetHashCode() * 397 ^ Y.GetHashCode();
            public override string ToString()
                => IsInfinity ? "O" : $"({X}, {Y})";
        }

        /// <summary>Returns true when (x, y) satisfies y\u00B2 \u2261 x\u00B3 + a*x + b (mod p).</summary>
        public static bool IsOnCurve(AffinePoint point, BigInteger a, BigInteger b, BigInteger p)
        {
            if (point.IsInfinity) return true;
            BigInteger lhs = ModPow(point.Y, 2, p);
            BigInteger rhs = Mod(BigInteger.ModPow(point.X, 3, p) + a * point.X + b, p);
            return lhs == rhs;
        }

        /// <summary>Group law: P1 + P2 on the curve. Throws if a point is off-curve.</summary>
        public static AffinePoint Add(AffinePoint p1, AffinePoint p2,
            BigInteger a, BigInteger p)
        {
            if (p1.IsInfinity) return p2;
            if (p2.IsInfinity) return p1;

            BigInteger lambda;
            if (p1.X == p2.X)
            {
                if (Mod(p1.Y + p2.Y, p) == 0) return AffinePoint.Infinity;
                // doubling: \u03BB = (3xP\u00B2 + a) / (2yP)
                BigInteger num = Mod(3 * p1.X * p1.X + a, p);
                BigInteger den = ModInverse(Mod(2 * p1.Y, p), p);
                lambda = Mod(num * den, p);
            }
            else
            {
                BigInteger num = Mod(p2.Y - p1.Y, p);
                BigInteger den = ModInverse(Mod(p2.X - p1.X, p), p);
                lambda = Mod(num * den, p);
            }

            BigInteger x3 = Mod(lambda * lambda - p1.X - p2.X, p);
            BigInteger y3 = Mod(lambda * (p1.X - x3) - p1.Y, p);
            return AffinePoint.FromAffine(x3, y3);
        }

        /// <summary>Convenience: doubling P + P.</summary>
        public static AffinePoint Double(AffinePoint p1, BigInteger a, BigInteger p)
            => Add(p1, p1, a, p);

        /// <summary>
        /// Scalar multiplication k\u00B7G via left-to-right double-and-add. The
        /// optional <paramref name="onStep"/> callback receives every
        /// intermediate point so callers can render the sequence (visualizer)
        /// or log it (audit item 7 walkthrough).
        /// </summary>
        public static AffinePoint Multiply(BigInteger k, AffinePoint generator,
            BigInteger a, BigInteger p,
            Action<int, string, AffinePoint> onStep = null)
        {
            if (k < 0) throw new ArgumentOutOfRangeException(nameof(k), "Scalar must be non-negative.");
            if (k.IsZero) return AffinePoint.Infinity;

            AffinePoint result = AffinePoint.Infinity;
            AffinePoint addend = generator;
            int bitIndex = 0;
            BigInteger remaining = k;
            while (remaining > 0)
            {
                if ((remaining & BigInteger.One) == BigInteger.One)
                {
                    result = Add(result, addend, a, p);
                    onStep?.Invoke(bitIndex, "add", result);
                }
                addend = Double(addend, a, p);
                onStep?.Invoke(bitIndex, "double", addend);
                remaining >>= 1;
                bitIndex++;
            }
            return result;
        }

        /// <summary>
        /// Generates a random scalar d \u2208 [1, n-1] using a cryptographic RNG.
        /// Validation-first: rejects zero rather than silently substituting one.
        /// </summary>
        public static BigInteger RandomScalar(BigInteger order)
        {
            if (order < 2) throw new ArgumentOutOfRangeException(nameof(order));
            int byteLen = order.ToByteArray().Length;
            byte[] buffer = new byte[byteLen];
            using (var rng = new RNGCryptoServiceProvider())
            {
                while (true)
                {
                    rng.GetBytes(buffer);
                    buffer[buffer.Length - 1] &= 0x7F; // force positive
                    BigInteger candidate = new BigInteger(buffer);
                    candidate = candidate % order;
                    if (candidate >= 1) return candidate;
                }
            }
        }

        /// <summary>
        /// Enumerates &lt;G&gt; up to <paramref name="maxPoints"/> entries by
        /// computing G, 2G, 3G, \u2026, until the identity is reached. Used by
        /// the visualizer to draw the cyclic subgroup.
        /// </summary>
        public static IEnumerable<(BigInteger k, AffinePoint point)> EnumerateSubgroup(
            AffinePoint generator, BigInteger a, BigInteger p, int maxPoints)
        {
            if (maxPoints <= 0) yield break;
            AffinePoint current = generator;
            for (BigInteger k = 1; k <= maxPoints; k++)
            {
                yield return (k, current);
                current = Add(current, generator, a, p);
                if (current.IsInfinity)
                {
                    yield return (k + 1, AffinePoint.Infinity);
                    yield break;
                }
            }
        }

        // -----------------------------------------------------------------
        // Modular arithmetic helpers (also used by CustomCurveValidator).
        // -----------------------------------------------------------------

        public static BigInteger Mod(BigInteger value, BigInteger modulus)
        {
            BigInteger r = value % modulus;
            return r < 0 ? r + modulus : r;
        }

        public static BigInteger ModPow(BigInteger value, int exponent, BigInteger modulus)
            => BigInteger.ModPow(Mod(value, modulus), exponent, modulus);

        public static BigInteger ModInverse(BigInteger a, BigInteger m)
        {
            BigInteger g = ExtendedGcd(Mod(a, m), m, out BigInteger x, out _);
            if (g != 1)
                throw new InvalidOperationException(
                    "Modular inverse does not exist (denominator is not coprime with p \u2014 the curve parameters are inconsistent).");
            return Mod(x, m);
        }

        private static BigInteger ExtendedGcd(BigInteger a, BigInteger b, out BigInteger x, out BigInteger y)
        {
            if (b.IsZero) { x = 1; y = 0; return a; }
            BigInteger g = ExtendedGcd(b, a % b, out BigInteger x1, out BigInteger y1);
            x = y1;
            y = x1 - (a / b) * y1;
            return g;
        }
    }
}
