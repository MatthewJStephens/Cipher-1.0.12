using System;
using System.Collections.Generic;
using System.Numerics;

namespace WpfRSA
{
    /// <summary>
    /// Represents the complete set of domain parameters for an elliptic curve.
    /// </summary>
    public class EllipticCurveParameters
    {
        /// <summary>
        /// Gets the coefficient 'a' in the curve equation y² = x³ + ax + b (mod p).
        /// Stored as <see cref="BigInteger"/> so that real-curve coefficients are
        /// represented exactly without the precision loss inherent in <c>double</c>.
        /// </summary>
        public BigInteger A { get; }

        /// <summary>
        /// Gets the coefficient 'b' in the curve equation y² = x³ + ax + b (mod p).
        /// Stored as <see cref="BigInteger"/> for the same reason as <see cref="A"/>.
        /// </summary>
        public BigInteger B { get; }

        /// <summary>
        /// Gets the prime modulus 'p' in the curve equation y² = x³ + ax + b (mod p)
        /// </summary>
        public BigInteger P { get; }

        /// <summary>
        /// Gets the x-coordinate of the base point (generator) G
        /// </summary>
        public string Gx { get; }

        /// <summary>
        /// Gets the y-coordinate of the base point (generator) G
        /// </summary>
        public string Gy { get; }

        /// <summary>
        /// Gets the order 'n' of the base point G (size of the subgroup)
        /// </summary>
        public BigInteger N { get; }

        /// <summary>
        /// Gets the cofactor 'h' = #E(Fp)/n (ratio of total points to subgroup size)
        /// </summary>
        public int H { get; }

        /// <summary>
        /// Gets the name of the curve
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Gets a string representation of the curve equation
        /// </summary>
        public string Equation => $"y² = x³ + {A}x + {B} (mod {FormatPrimeModulus(P)})";

        /// <summary>
        /// Initializes a new instance of the EllipticCurveParameters class.
        /// </summary>
        /// <param name="name">Name of the curve</param>
        /// <param name="a">Coefficient a in the curve equation</param>
        /// <param name="b">Coefficient b in the curve equation</param>
        /// <param name="p">Prime modulus p</param>
        /// <param name="gx">X-coordinate of the generator point G</param>
        /// <param name="gy">Y-coordinate of the generator point G</param>
        /// <param name="n">Order of the base point</param>
        /// <param name="h">Cofactor</param>
        public EllipticCurveParameters(string name, BigInteger a, BigInteger b, BigInteger p, string gx, string gy, BigInteger n, int h)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            A = a;
            B = b;
            P = p;
            Gx = gx ?? throw new ArgumentNullException(nameof(gx));
            Gy = gy ?? throw new ArgumentNullException(nameof(gy));
            N = n;
            H = h;
        }

        /// <summary>
        /// Formats the prime modulus for display.
        /// </summary>
        /// <param name="p">The prime modulus</param>
        /// <returns>A formatted string representation</returns>
        private string FormatPrimeModulus(BigInteger p)
        {
            if (p > BigInteger.Pow(10, 20))
            {
                return $"~2^{Math.Log((double)p, 2):F0}";
            }
            return p.ToString();
        }

        /// <summary>
        /// Validates the curve parameters to ensure they form a valid elliptic curve.
        /// </summary>
        /// <param name="errorMessage">Error message if validation fails</param>
        /// <returns>True if parameters are valid, false otherwise</returns>
        public bool Validate(out string errorMessage)
        {
            errorMessage = null;

            // Check if p is prime (for very large values, this is simplified)
            if (P <= 1)
            {
                errorMessage = "Parameter p must be a prime number greater than 1.";
                return false;
            }

            // Normalise a and b into the range [0, p-1] for modular arithmetic.
            BigInteger bigA = ((A % P) + P) % P;
            BigInteger bigB = ((B % P) + P) % P;

            // Check non-singularity: 4a³ + 27b² ≠ 0 (mod p)
            BigInteger left = (4 * BigInteger.ModPow(bigA, 3, P)) % P;
            BigInteger right = (27 * BigInteger.ModPow(bigB, 2, P)) % P;
            BigInteger discriminant = (left + right) % P;

            if (discriminant == 0)
            {
                errorMessage = "Invalid curve: 4a³ + 27b² must not be 0 (mod p).";
                return false;
            }

            return true;
        }

        /// <summary>
        /// Gets the description of the curve suitable for display.
        /// </summary>
        /// <returns>A string describing the curve parameters</returns>
        public override string ToString()
        {
            return $"Curve: {Name}\n" +
                   $"Equation: {Equation}\n" +
                   $"Parameters: a={A}, b={B}, p={FormatPrimeModulus(P)}\n" +
                   $"Base Point G: ({FormatCoordinate(Gx)}, {FormatCoordinate(Gy)})\n" +
                   $"Order n: {FormatPrimeModulus(N)}\n" +
                   $"Cofactor h: {H}";
        }

        /// <summary>
        /// Formats coordinate strings for better display
        /// </summary>
        /// <param name="coordinate">The coordinate value</param>
        /// <returns>Formatted coordinate for display</returns>
        private string FormatCoordinate(string coordinate)
        {
            if (string.IsNullOrEmpty(coordinate))
                return "N/A";

            if (coordinate.Length <= 12)
                return coordinate;

            return $"{coordinate.Substring(0, 6)}...{coordinate.Substring(coordinate.Length - 6)}";
        }
    }

    /// <summary>
    /// Provides a collection of standard elliptic curves used in cryptography.
    /// </summary>
    public static class StandardCurves
    {
        private static readonly Dictionary<string, EllipticCurveParameters> _curves;

        /// <summary>
        /// Static constructor to initialize all standard curves
        /// </summary>
        static StandardCurves()
        {
            _curves = new Dictionary<string, EllipticCurveParameters>
    {
        // NIST P-256 (secp256r1)
        {
            "NIST P-256",
            new EllipticCurveParameters(
                name: "NIST P-256",
                a: -3,
                // FIPS 186-4 / SEC2 canonical b for secp256r1 (full 256-bit precision).
                b: BigInteger.Parse("05AC635D8AA3A93E7B3EBBD55769886BC651D06B0CC53B0F63BF55E1B0E0BCB07", System.Globalization.NumberStyles.HexNumber),
                p: BigInteger.Pow(2, 256) - BigInteger.Pow(2, 224) + BigInteger.Pow(2, 192) + BigInteger.Pow(2, 96) - 1,
                gx: "6B17D1F2E12C4247F8BCE6E563A440F277037D812DEB33A0F4A13945D898C296",
                gy: "4FE342E2FE1A7F9B8EE7EB4A7C0F9E162BCE33576B315ECECBB6406837BF51F5",
                n: BigInteger.Parse("115792089210356248762697446949407573529996955224135760342422259061068512044369"),
                h: 1
            )
        },

        // NIST P-384 (secp384r1)
        {
            "NIST P-384",
            new EllipticCurveParameters(
                name: "NIST P-384",
                a: -3,
                // FIPS 186-4 canonical b for secp384r1 (full 384-bit precision).
                b: BigInteger.Parse("0B3312FA7E23EE7E4988E056BE3F82D19181D9C6EFE8141120314088F5013875AC656398D8A2ED19D2A85C8EDD3EC2AEF", System.Globalization.NumberStyles.HexNumber),
                p: BigInteger.Pow(2, 384) - BigInteger.Pow(2, 128) - BigInteger.Pow(2, 96) + BigInteger.Pow(2, 32) - 1,
                gx: "AA87CA22BE8B05378EB1C71EF320AD746E1D3B628BA79B9859F741E082542A385502F25DBF55296C3A545E3872760AB7",
                gy: "3617DE4A96262C6F5D9E98BF9292DC29F8F41DBD289A147CE9DA3113B5F0B8C00A60B1CE1D7E819D7A431D7C90EA0E5F",
                n: BigInteger.Parse("39402006196394479212279040100143613805079739270465446667948293404245721771496870329047266088258938001861606973112319"),
                h: 1
            )
        },

        // NIST P-521 (secp521r1)
        {
            "NIST P-521",
            new EllipticCurveParameters(
                name: "NIST P-521",
                a: -3,
                // FIPS 186-4 canonical b for secp521r1 (full 521-bit precision; leading 00 keeps BigInteger positive).
                b: BigInteger.Parse("0051953EB9618E1C9A1F929A21A0B68540EEA2DA725B99B315F3B8B489918EF109E156193951EC7E937B1652C0BD3BB1BF073573DF883D2C34F1EF451FD46B503F00", System.Globalization.NumberStyles.HexNumber),
                p: BigInteger.Pow(2, 521) - 1,
                gx: "00C6858E06B70404E9CD9E3ECB662395B4429C648139053FB521F828AF606B4D3DBAA14B5E77EFE75928FE1DC127A2FFA8DE3348B3C1856A429BF97E7E31C2E5BD66",
                gy: "011839296A789A3BC0045C8A5FB42C7D1BD998F54449579B446817AFBD17273E662C97EE72995EF42640C550B9013FAD0761353C7086A272C24088BE94769FD16650",
                n: BigInteger.Parse("6864797660130609714981900799081393217269435300143305409394463459185543183397656052122559640661454554977296311391480858037121987999716643812574028291115057151"),
                h: 1
            )
        },

        // secp256k1 (Bitcoin/Ethereum)
        {
            "secp256k1",
            new EllipticCurveParameters(
                name: "secp256k1",
                a: 0,
                b: 7,
                p: BigInteger.Pow(2, 256) - BigInteger.Pow(2, 32) - 977,
                gx: "79BE667EF9DCBBAC55A06295CE870B07029BFCDB2DCE28D959F2815B16F81798",
                gy: "483ADA7726A3C4655DA4FBFC0E1108A8FD17B448A68554199C47D08FFB10D4B8",
                n: BigInteger.Parse("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEBAAEDCE6AF48A03BBFD25E8CD0364141", System.Globalization.NumberStyles.HexNumber),
                h: 1
            )
        },
        
        // secp192r1 (NIST P-192)
        {
            "secp192r1",
            new EllipticCurveParameters(
                name: "secp192r1",
                a: -3,
                b: 64210519,
                p: BigInteger.Parse("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEFFFFFFFFFFFFFFFF", System.Globalization.NumberStyles.HexNumber),
                gx: "188DA80EB03090F67CBF20EB43A18800F4FF0AFD82FF1012",
                gy: "07192B95FFC8DA78631011ED6B24CDD573F977A11E794811",
                n: BigInteger.Parse("FFFFFFFFFFFFFFFFFFFFFFFF99DEF836146BC9B1B4D22831", System.Globalization.NumberStyles.HexNumber),
                h: 1
            )
        },

        // secp224r1 (NIST P-224)
        {
            "secp224r1",
            new EllipticCurveParameters(
                name: "secp224r1",
                a: -3,
                b: BigInteger.Parse("00B4050A850C04B3ABF54132565044B0B7D7BFD8BA270B39432355FFB4", System.Globalization.NumberStyles.HexNumber),
                p: BigInteger.Parse("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFF000000000000000000000001", System.Globalization.NumberStyles.HexNumber),
                gx: "B70E0CBD6BB4BF7F321390B94A03C1D356C21122343280D6115C1D21",
                gy: "BD376388B5F723FB4C22DFE6CD4375A05A07476444D5819985007E34",
                n: BigInteger.Parse("FFFFFFFFFFFFFFFFFFFFFFFFFFFF16A2E0B8F03E13DD29455C5C2A3D", System.Globalization.NumberStyles.HexNumber),
                h: 1
            )
        },

        // secp192k1 (similar to secp256k1 but smaller)
        {
            "secp192k1",
            new EllipticCurveParameters(
                name: "secp192k1",
                a: 0,
                b: 3,
                p: BigInteger.Parse("FFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFFEFFFFEE37", System.Globalization.NumberStyles.HexNumber),
                gx: "DB4FF10EC057E9AE26B07D0280B7F4341DA5D1B1EAE06C7D",
                gy: "9B2F2F6D9C5628A7844163D015BE86344082AA88D95E2F9D",
                n: BigInteger.Parse("FFFFFFFFFFFFFFFFFFFFFFFE26F2FC170F69466A74DEFD8D", System.Globalization.NumberStyles.HexNumber),
                h: 1
            )
        },
        
        //// NEW CURVE: Brainpool P256r1
        //// Note: This curve is commented out because its 'b' parameter exceeds double capacity.
        //// To implement this curve properly, we would need to modify EllipticCurveParameters
        //// to use BigInteger for coefficients A and B instead of double.
        //{
        //    "Brainpool P256r1",
        //    new EllipticCurveParameters(
        //        name: "Brainpool P256r1",
        //        a: -3,
        //        b: BigInteger.Parse("26DC5C6CE94A4B44F330B5D9BBD77CBF958416295CF7E1CE6BCCDC18FF8C07B6", System.Globalization.NumberStyles.HexNumber),
        //        p: BigInteger.Parse("A9FB57DBA1EEA9BC3E660A909D838D726E3BF623D52620282013481D1F6E5377", System.Globalization.NumberStyles.HexNumber),
        //        gx: "8BD2AEB9CB7E57CB2C4B482FFC81B7AFB9DE27E1E3BD23C23A4453BD9ACE3262",
        //        gy: "547EF835C3DAC4FD97F8461A14611DC9C27745132DED8E545C1D54C72F046997",
        //        n: BigInteger.Parse("A9FB57DBA1EEA9BC3E660A909D838D718C397AA3B561A6F7901E0E82974856A7", System.Globalization.NumberStyles.HexNumber),
        //        h: 1
        //    )
        //},

        // Brainpool P256r1 (RFC 5639) — now supported because A/B are BigInteger.
        // Leading 00 on the hex literals keeps the parsed BigInteger positive.
        {
            "Brainpool P256r1",
            new EllipticCurveParameters(
                name: "Brainpool P256r1",
                a: BigInteger.Parse("007D5A0975FC2C3057EEF67530417AFFE7FB8055C126DC5C6CE94A4B44F330B5D9", System.Globalization.NumberStyles.HexNumber),
                b: BigInteger.Parse("0026DC5C6CE94A4B44F330B5D9BBD77CBF958416295CF7E1CE6BCCDC18FF8C07B6", System.Globalization.NumberStyles.HexNumber),
                p: BigInteger.Parse("00A9FB57DBA1EEA9BC3E660A909D838D726E3BF623D52620282013481D1F6E5377", System.Globalization.NumberStyles.HexNumber),
                gx: "8BD2AEB9CB7E57CB2C4B482FFC81B7AFB9DE27E1E3BD23C23A4453BD9ACE3262",
                gy: "547EF835C3DAC4FD97F8461A14611DC9C27745132DED8E545C1D54C72F046997",
                n: BigInteger.Parse("00A9FB57DBA1EEA9BC3E660A909D838D718C397AA3B561A6F7901E0E82974856A7", System.Globalization.NumberStyles.HexNumber),
                h: 1
            )
        },

        // Basic Curve (for visualization)
        {
            "Basic Curve",
            new EllipticCurveParameters(
                name: "Basic Curve",
                a: -3,
                b: 5,
                p: 97,
                gx: "3",
                gy: "6",
                n: 97,
                h: 1
            )
        }
    };

            // Default "Custom Curve" parameters
            _curves.Add("Custom Curve", new EllipticCurveParameters(
                name: "Custom Curve",
                a: -3,
                b: 8,
                p: 127,
                gx: "1",
                gy: "1",
                n: 131,
                h: 1
            ));
        }

        /// <summary>
        /// Gets a standard curve by its name.
        /// </summary>
        /// <param name="name">Name of the curve</param>
        /// <returns>The curve parameters if found, null otherwise</returns>
        public static EllipticCurveParameters GetCurve(string name)
        {
            if (string.IsNullOrEmpty(name))
                return null;

            if (_curves.TryGetValue(name, out var curve))
                return curve;

            return null;
        }

        /// <summary>
        /// Gets all available curve names.
        /// </summary>
        /// <returns>Array of curve names</returns>
        public static string[] GetAvailableCurveNames()
        {
            string[] names = new string[_curves.Count];
            _curves.Keys.CopyTo(names, 0);
            return names;
        }

        /// <summary>
        /// Creates a custom elliptic curve with the given parameters.
        /// </summary>
        /// <param name="a">Coefficient a</param>
        /// <param name="b">Coefficient b</param>
        /// <param name="p">Prime modulus p</param>
        /// <param name="gx">X-coordinate of generator point (optional)</param>
        /// <param name="gy">Y-coordinate of generator point (optional)</param>
        /// <param name="n">Order of curve (optional)</param>
        /// <param name="h">Cofactor (optional)</param>
        /// <returns>A new custom elliptic curve</returns>
        public static EllipticCurveParameters CreateCustomCurve(
            BigInteger a, BigInteger b, BigInteger p,
            string gx = "1", string gy = "1",
            BigInteger? n = null, int h = 1)
        {
            return new EllipticCurveParameters(
                name: "Custom Curve",
                a: a,
                b: b,
                p: p,
                gx: gx ?? "1",
                gy: gy ?? "1",
                n: n ?? p, // Default to p if order not specified
                h: h
            );
        }

        /// <summary>
        /// Gets a condensed string representation of a curve's prime modulus.
        /// </summary>
        /// <param name="curveName">Name of the curve</param>
        /// <returns>A formatted string representation of the prime modulus</returns>
        public static string GetCondensedPrimeRepresentation(string curveName)
        {
            switch (curveName)
            {
                case "NIST P-256":
                    return "2²⁵⁶ - 2²²⁴ + 2¹⁹² + 2⁹⁶ - 1";
                case "NIST P-384":
                    return "2³⁸⁴ - 2¹²⁸ - 2⁹⁶ + 2³² - 1";
                case "NIST P-521":
                    return "2⁵²¹ - 1";
                case "secp256k1":
                    return "2²⁵⁶ - 2³² - 977";
                case "secp192r1":
                    return "2¹⁹² - 2⁶⁴ - 1";
                case "secp224r1":
                    return "2²²⁴ - 2⁹⁶ + 1";
                case "secp192k1":
                    return "2¹⁹² - 2³² - 2²² - 2¹ - 1";
                case "Brainpool P256r1":
                    return "A9FB57DBA1EEA9BC3E660A909D838D726E3BF623D52620282013481D1F6E5377 (hex)";
                default:
                    if (_curves.TryGetValue(curveName, out var curve))
                        return curve.P.ToString();
                    return "Unknown curve";
            }
        }
    }
}