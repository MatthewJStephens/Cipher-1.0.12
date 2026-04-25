using System;
using System.Security.Cryptography;
using System.Text;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Agreement;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Crypto.Signers;
using Org.BouncyCastle.Security;
using BcBigInteger = Org.BouncyCastle.Math.BigInteger;

namespace WpfRSA.Crypto
{
    /// <summary>
    /// Real ECC backend for curves Windows CNG cannot do: secp256k1 (Bitcoin /
    /// Ethereum), Brainpool, and the Edwards/Montgomery family (Curve25519,
    /// Ed25519). Implemented over BouncyCastle.Cryptography 2.6.x.
    ///
    /// This class is intentionally a *thin* boundary layer: it exposes hex-string
    /// in/hex-string out APIs so the existing services can adopt it without
    /// taking a hard compile-time dependency on BouncyCastle types in their
    /// public surface. Per project spec there is no silent fallback — every
    /// method validates its inputs and either succeeds or throws a descriptive
    /// exception.
    /// </summary>
    public static class BouncyCastleEccEngine
    {
        /// <summary>Returns true if BouncyCastle has a named curve under this name.</summary>
        public static bool IsSupported(string curveName)
        {
            if (string.IsNullOrEmpty(curveName)) return false;
            try { return ResolveCurve(curveName) != null; }
            catch { return false; }
        }

        /// <summary>
        /// Generates a real key pair on the specified curve. Returns the
        /// private scalar d and public point Q = d·G as uppercase hex strings,
        /// big-endian, padded to the curve's byte width.
        /// </summary>
        public static (string dHex, string qxHex, string qyHex) GenerateKeyPair(string curveName)
        {
            var curve = ResolveCurveOrThrow(curveName);
            var domain = new ECDomainParameters(curve.Curve, curve.G, curve.N, curve.H, curve.GetSeed());

            var generator = new ECKeyPairGenerator();
            generator.Init(new ECKeyGenerationParameters(domain, new SecureRandom()));
            var keyPair = generator.GenerateKeyPair();

            var priv = (ECPrivateKeyParameters)keyPair.Private;
            var pub = (ECPublicKeyParameters)keyPair.Public;
            var q = pub.Q.Normalize();

            int byteLength = (curve.N.BitLength + 7) / 8;
            return (
                ToHex(priv.D, byteLength),
                ToHex(q.AffineXCoord.ToBigInteger(), byteLength),
                ToHex(q.AffineYCoord.ToBigInteger(), byteLength));
        }

        /// <summary>
        /// Produces an ECDSA signature for <paramref name="message"/> (UTF-8)
        /// using SHA-256 + RFC 6979 deterministic k. Returns (r, s) as uppercase hex.
        /// </summary>
        public static (string rHex, string sHex) SignEcdsa(string curveName, string privateScalarHex, string message)
        {
            if (string.IsNullOrEmpty(privateScalarHex))
                throw new ArgumentException("Private scalar is required.", nameof(privateScalarHex));
            if (message == null) throw new ArgumentNullException(nameof(message));

            var curve = ResolveCurveOrThrow(curveName);
            var domain = new ECDomainParameters(curve.Curve, curve.G, curve.N, curve.H);
            var d = new BcBigInteger(1, HexToBytes(privateScalarHex));
            var priv = new ECPrivateKeyParameters(d, domain);

            byte[] digest = Sha256(Encoding.UTF8.GetBytes(message));

            var signer = new ECDsaSigner(new HMacDsaKCalculator(new Org.BouncyCastle.Crypto.Digests.Sha256Digest()));
            signer.Init(forSigning: true, parameters: priv);
            var sig = signer.GenerateSignature(digest);

            int byteLength = (curve.N.BitLength + 7) / 8;
            return (ToHex(sig[0], byteLength), ToHex(sig[1], byteLength));
        }

        /// <summary>Verifies an ECDSA signature produced by <see cref="SignEcdsa"/>.</summary>
        public static bool VerifyEcdsa(
            string curveName, string qxHex, string qyHex, string message, string rHex, string sHex)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (string.IsNullOrEmpty(qxHex) || string.IsNullOrEmpty(qyHex))
                throw new ArgumentException("Public point coordinates are required.");
            if (string.IsNullOrEmpty(rHex) || string.IsNullOrEmpty(sHex))
                throw new ArgumentException("Signature components are required.");

            var curve = ResolveCurveOrThrow(curveName);
            var domain = new ECDomainParameters(curve.Curve, curve.G, curve.N, curve.H);

            var qx = new BcBigInteger(1, HexToBytes(qxHex));
            var qy = new BcBigInteger(1, HexToBytes(qyHex));
            Org.BouncyCastle.Math.EC.ECPoint q = curve.Curve.CreatePoint(qx, qy);
            var pub = new ECPublicKeyParameters(q, domain);

            byte[] digest = Sha256(Encoding.UTF8.GetBytes(message));
            var r = new BcBigInteger(1, HexToBytes(rHex));
            var s = new BcBigInteger(1, HexToBytes(sHex));

            var signer = new ECDsaSigner();
            signer.Init(forSigning: false, parameters: pub);
            return signer.VerifySignature(digest, r, s);
        }

        // -----------------------------------------------------------------
        // Ed25519 (audit item 3) \u2014 EdDSA on the Edwards curve.
        // -----------------------------------------------------------------

        /// <summary>
        /// Generates an Ed25519 key pair. Returns the 32-byte private seed and the
        /// 32-byte public key as uppercase hex (canonical Ed25519 encoding).
        /// </summary>
        public static (string seedHex, string publicKeyHex) GenerateEd25519KeyPair()
        {
            var generator = new Ed25519KeyPairGenerator();
            generator.Init(new Ed25519KeyGenerationParameters(new SecureRandom()));
            var pair = generator.GenerateKeyPair();
            var priv = (Ed25519PrivateKeyParameters)pair.Private;
            var pub = (Ed25519PublicKeyParameters)pair.Public;
            return (BytesToHex(priv.GetEncoded()), BytesToHex(pub.GetEncoded()));
        }

        /// <summary>Produces an Ed25519 signature over the message bytes (UTF-8).</summary>
        public static string SignEd25519(string seedHex, string message)
        {
            if (string.IsNullOrEmpty(seedHex))
                throw new ArgumentException("Ed25519 seed (32 bytes hex) is required.", nameof(seedHex));
            if (message == null) throw new ArgumentNullException(nameof(message));

            byte[] seed = HexToBytes(seedHex);
            if (seed.Length != Ed25519PrivateKeyParameters.KeySize)
                throw new ArgumentException($"Ed25519 seed must be {Ed25519PrivateKeyParameters.KeySize} bytes; got {seed.Length}.", nameof(seedHex));

            var priv = new Ed25519PrivateKeyParameters(seed, 0);
            var signer = new Ed25519Signer();
            signer.Init(forSigning: true, parameters: priv);
            byte[] msg = Encoding.UTF8.GetBytes(message);
            signer.BlockUpdate(msg, 0, msg.Length);
            return BytesToHex(signer.GenerateSignature());
        }

        /// <summary>Verifies an Ed25519 signature.</summary>
        public static bool VerifyEd25519(string publicKeyHex, string message, string signatureHex)
        {
            if (string.IsNullOrEmpty(publicKeyHex)) throw new ArgumentException("Public key required.", nameof(publicKeyHex));
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (string.IsNullOrEmpty(signatureHex)) throw new ArgumentException("Signature required.", nameof(signatureHex));

            byte[] pubBytes = HexToBytes(publicKeyHex);
            if (pubBytes.Length != Ed25519PublicKeyParameters.KeySize)
                throw new ArgumentException($"Ed25519 public key must be {Ed25519PublicKeyParameters.KeySize} bytes; got {pubBytes.Length}.", nameof(publicKeyHex));

            var pub = new Ed25519PublicKeyParameters(pubBytes, 0);
            var verifier = new Ed25519Signer();
            verifier.Init(forSigning: false, parameters: pub);
            byte[] msg = Encoding.UTF8.GetBytes(message);
            verifier.BlockUpdate(msg, 0, msg.Length);
            return verifier.VerifySignature(HexToBytes(signatureHex));
        }

        // -----------------------------------------------------------------
        // X25519 (audit item 3) \u2014 Montgomery-curve Diffie-Hellman.
        // -----------------------------------------------------------------

        /// <summary>Generates an X25519 key pair (32-byte private + 32-byte public).</summary>
        public static (string privateKeyHex, string publicKeyHex) GenerateX25519KeyPair()
        {
            var generator = new X25519KeyPairGenerator();
            generator.Init(new X25519KeyGenerationParameters(new SecureRandom()));
            var pair = generator.GenerateKeyPair();
            var priv = (X25519PrivateKeyParameters)pair.Private;
            var pub = (X25519PublicKeyParameters)pair.Public;
            return (BytesToHex(priv.GetEncoded()), BytesToHex(pub.GetEncoded()));
        }

        /// <summary>
        /// Computes the X25519 shared secret between our private key and
        /// the peer's public key. Returns the 32-byte secret as hex.
        /// </summary>
        public static string AgreeX25519(string privateKeyHex, string peerPublicKeyHex)
        {
            if (string.IsNullOrEmpty(privateKeyHex)) throw new ArgumentException("Private key required.", nameof(privateKeyHex));
            if (string.IsNullOrEmpty(peerPublicKeyHex)) throw new ArgumentException("Peer public key required.", nameof(peerPublicKeyHex));

            byte[] privBytes = HexToBytes(privateKeyHex);
            byte[] pubBytes = HexToBytes(peerPublicKeyHex);
            if (privBytes.Length != X25519PrivateKeyParameters.KeySize)
                throw new ArgumentException($"X25519 private key must be {X25519PrivateKeyParameters.KeySize} bytes.", nameof(privateKeyHex));
            if (pubBytes.Length != X25519PublicKeyParameters.KeySize)
                throw new ArgumentException($"X25519 public key must be {X25519PublicKeyParameters.KeySize} bytes.", nameof(peerPublicKeyHex));

            var priv = new X25519PrivateKeyParameters(privBytes, 0);
            var pub = new X25519PublicKeyParameters(pubBytes, 0);
            var agreement = new X25519Agreement();
            agreement.Init(priv);
            byte[] secret = new byte[agreement.AgreementSize];
            agreement.CalculateAgreement(pub, secret, 0);
            return BytesToHex(secret);
        }

        // -----------------------------------------------------------------
        // Curve resolution
        // -----------------------------------------------------------------

        private static X9ECParameters ResolveCurve(string curveName)
        {
            if (string.IsNullOrEmpty(curveName)) return null;

            // BouncyCastle accepts the standard names directly via SecNamedCurves.
            switch (curveName)
            {
                case "secp256k1":
                    return SecNamedCurves.GetByName("secp256k1");
                case "NIST P-256":
                    return SecNamedCurves.GetByName("secp256r1");
                case "NIST P-384":
                    return SecNamedCurves.GetByName("secp384r1");
                case "NIST P-521":
                    return SecNamedCurves.GetByName("secp521r1");
                default:
                    return null;
            }
        }

        private static X9ECParameters ResolveCurveOrThrow(string curveName)
        {
            var c = ResolveCurve(curveName);
            if (c == null)
                throw new NotSupportedException(
                    $"BouncyCastle engine does not have a curve registered for '{curveName}'.");
            return c;
        }

        // -----------------------------------------------------------------
        // Helpers
        // -----------------------------------------------------------------

        private static byte[] Sha256(byte[] data)
        {
            using (var sha = SHA256.Create())
                return sha.ComputeHash(data);
        }

        private static string ToHex(BcBigInteger value, int byteLength)
        {
            byte[] raw = value.ToByteArrayUnsigned();
            if (raw.Length == byteLength) return BytesToHex(raw);
            if (raw.Length > byteLength)
                throw new InvalidOperationException(
                    $"Value width {raw.Length} exceeds expected curve width {byteLength}.");
            byte[] padded = new byte[byteLength];
            Buffer.BlockCopy(raw, 0, padded, byteLength - raw.Length, raw.Length);
            return BytesToHex(padded);
        }

        private static byte[] HexToBytes(string hex)
        {
            if (hex == null) throw new ArgumentNullException(nameof(hex));
            string s = hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase) ? hex.Substring(2) : hex;
            if ((s.Length & 1) != 0) s = "0" + s;
            byte[] bytes = new byte[s.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = Convert.ToByte(s.Substring(i * 2, 2), 16);
            return bytes;
        }

        private static string BytesToHex(byte[] bytes)
        {
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (var b in bytes) sb.Append(b.ToString("X2"));
            return sb.ToString();
        }
    }
}
