using System;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace WpfRSA
{
    /// <summary>
    /// Manages ECC key generation and operations
    /// </summary>
    public class ECCKeyManager
    {
        // Core cryptography objects
        private CngKey privateKey;
        private ECDiffieHellmanCng eccKeys;
        private byte[] privateKeyBlob;
        private byte[] publicKeyBlob;

        // Curve parameters for manual operations
        private (BigInteger a, BigInteger b, BigInteger p, (string Gx, string Gy) G, int h, BigInteger n) curveParameters;

        // Real cryptographic material extracted from the CNG blob, exposed for honest UI display.
        private string lastPrivateScalarHex;
        private string lastPublicQxHex;
        private string lastPublicQyHex;

        // BouncyCastle-mode state. When non-null, the active key was generated
        // by the BC backend (e.g. for secp256k1, which CNG cannot do) and the
        // CNG-typed fields (privateKey, eccKeys) are intentionally null.
        // Sign/Verify must route through BouncyCastleEccEngine in this mode.
        private string bcCurveName;

        // Event for logging operations
        public event EventHandler<string> LogOperation;

        /// <summary>
        /// Initializes a new instance of the ECC Key Manager
        /// </summary>
        public ECCKeyManager()
        {
            // Nothing to initialize
        }

        /// <summary>
        /// Sets the curve parameters used for manual key generation operations
        /// </summary>
        /// <param name="parameters">Tuple containing all curve parameters</param>
        public void SetCurveParameters((BigInteger a, BigInteger b, BigInteger p, (string Gx, string Gy) G, int h, BigInteger n) parameters)
        {
            this.curveParameters = parameters;
        }

        /// <summary>
        /// Generates new ECC keys using the provided curve parameters.
        /// </summary>
        /// <param name="curveName">The name of the curve to use</param>
        /// <param name="method">Optional key generation method</param>
        /// <param name="seed">
        /// Seed string for <c>Deterministic (SHA-256)</c>. Ignored by the
        /// other methods. Passing <c>null</c> / empty tells the deterministic
        /// path to refuse (no silent default) so the user understands the
        /// seed is the input that matters.
        /// </param>
        /// <returns>A tuple containing the private key hash and public key encoded as base64 strings.</returns>
        public (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeys(string curveName, string method = "Windows CNG (Random)", string seed = null)
        {
            try
            {
                // BouncyCastle path — used for curves CNG cannot do natively.
                // This is intentional, validated routing (no fallback): the
                // engine is selected because it can actually compute on this
                // curve, not as a recovery from a CNG failure.
                if (curveName == "secp256k1" && Crypto.BouncyCastleEccEngine.IsSupported(curveName))
                {
                    return GenerateKeysUsingBouncyCastle(curveName);
                }

                // Choose the appropriate key generation method
                switch (method)
                {
                    case "Manual (Point Operations)":
                        Log("Using manual point operations for key generation:");
                        return GenerateKeysUsingPointOperations(curveName);

                    case "Deterministic (SHA-256)":
                        Log("Using deterministic key generation with SHA-256:");
                        return GenerateKeysDeterministic(curveName, seed);

                    case "Windows CNG (Random)":
                    default:
                        return GenerateKeysUsingCNG(curveName);
                }
            }
            catch (Exception ex)
            {
                Log($"Error generating ECC keys: {ex.Message}");
                throw new Exception("Failed to generate ECC keys", ex);
            }
        }

        /// <summary>
        /// Generates standard keys using Windows CNG
        /// </summary>
        private (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeysUsingCNG(string curveName, bool skipLogging = false)
        {
            // Leaving CNG mode means the BC scalar from a previous secp256k1
            // run is no longer valid for this key — drop it.
            bcCurveName = null;
            CngAlgorithm curveAlgorithm;

            // Set the curve algorithm based on selection
            switch (curveName)
            {
                case "NIST P-256":
                    curveAlgorithm = CngAlgorithm.ECDiffieHellmanP256;
                    break;
                case "NIST P-384":
                    curveAlgorithm = CngAlgorithm.ECDiffieHellmanP384;
                    break;
                case "NIST P-521":
                    curveAlgorithm = CngAlgorithm.ECDiffieHellmanP521;
                    break;
                case "secp256k1":
                    // Windows CNG doesn't support secp256k1 (Bitcoin/Ethereum curve).
                    // P-256 is used as a stand-in to demonstrate the key generation workflow.
                    curveAlgorithm = CngAlgorithm.ECDiffieHellmanP256;
                    if (!skipLogging)
                    {
                        Log("EDUCATIONAL NOTE: Windows CNG does not support secp256k1.");
                        Log("Using NIST P-256 as a stand-in to demonstrate the key generation workflow.");
                        Log("Cryptocurrency addresses shown are for format demonstration only.");
                    }
                    break;
                case "Basic Curve":
                case "Custom Curve":
                default:
                    // For visualization curves, default to P-256 for key generation
                    curveAlgorithm = CngAlgorithm.ECDiffieHellmanP256;
                    break;
            }

            // Create a new private key using CNG.
            // Mark the key as plaintext-exportable so the UI can show the *real*
            // private scalar d alongside the public point Q. This is for the
            // educational/demo purpose of this tool only — production keys
            // would never be created with AllowPlaintextExport.
            var creationParams = new CngKeyCreationParameters
            {
                ExportPolicy = CngExportPolicies.AllowPlaintextExport
            };
            privateKey = CngKey.Create(curveAlgorithm, null, creationParams);

            // Create the ECDiffieHellmanCng object using our private key
            eccKeys = new ECDiffieHellmanCng(privateKey);

            // Export the real private blob (BCRYPT_ECCPRIVATE_BLOB layout):
            //   [Magic:4][cbKey:4][X:cbKey BE][Y:cbKey BE][d:cbKey BE]
            // Falls through to a hash-based identifier only if the platform
            // refuses the export — surfaced as a warning, never silently faked.
            byte[] realPrivateBlob = null;
            try
            {
                realPrivateBlob = privateKey.Export(CngKeyBlobFormat.EccPrivateBlob);
                privateKeyBlob = realPrivateBlob;
            }
            catch (CryptographicException ex)
            {
                Log($"WARNING: CNG refused to export the private blob ({ex.Message}). " +
                    "The private scalar d will not be available for display.");
                privateKeyBlob = new byte[32];
                using (var rng = new RNGCryptoServiceProvider())
                {
                    rng.GetBytes(privateKeyBlob);
                }
            }

            // Configure key derivation function based on curve
            ConfigureKeyDerivationFunction(curveName);

            // Get the public key blob (BCRYPT_ECCKEY_BLOB layout: Magic + cbKey + X + Y)
            publicKeyBlob = eccKeys.PublicKey.ToByteArray();

            // Parse Qx, Qy from the public blob — these are the real curve point
            // coordinates, not a base64 split that has no mathematical meaning.
            (lastPublicQxHex, lastPublicQyHex) = ParseEccPublicBlob(publicKeyBlob);

            // Parse the real private scalar d from the private blob, when available.
            lastPrivateScalarHex = (realPrivateBlob != null)
                ? ParseEccPrivateScalar(realPrivateBlob)
                : null;

            // Public key (full blob) base64 — retained for backwards compatibility
            // with existing log lines that reference the encoded form.
            string publicKeyBase64 = Convert.ToBase64String(publicKeyBlob);

            // The X/Y returned to the caller are now the real point coordinates
            // expressed as uppercase hex, suitable for direct comparison with the
            // values shown by external tools (openssl, online ECC calculators).
            string publicKeyX = lastPublicQxHex ?? string.Empty;
            string publicKeyY = lastPublicQyHex ?? string.Empty;

            // Create a private key hash for identification (kept as a stable id)
            string privateKeyHash;
            using (var sha = SHA256.Create())
            {
                byte[] privateKeyHashBytes = sha.ComputeHash(privateKeyBlob);
                privateKeyHash = Convert.ToBase64String(privateKeyHashBytes);
            }

            if (!skipLogging)
            {
                Log($"Generated new ECC key pair using curve {curveName} (CNG, exportable).");
                Log($"  Public Qx = {publicKeyX}");
                Log($"  Public Qy = {publicKeyY}");
                if (lastPrivateScalarHex != null)
                    Log($"  Private d  = {lastPrivateScalarHex}");
                Log($"  Private key (SHA-256 fingerprint of blob): {privateKeyHash}");
            }

            return (privateKeyHash, publicKeyBase64, publicKeyX, publicKeyY);
        }

        /// <summary>
        /// Generates a real key pair on a BouncyCastle-supported curve (e.g.
        /// secp256k1). Sets the manager into BouncyCastle mode so subsequent
        /// Sign/Verify calls route through the BC engine.
        /// </summary>
        private (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeysUsingBouncyCastle(string curveName)
        {
            var (dHex, qxHex, qyHex) = Crypto.BouncyCastleEccEngine.GenerateKeyPair(curveName);

            // Drop any CNG state — sign/verify must use the BC path until the
            // user generates a new key on a CNG-supported curve.
            privateKey = null;
            eccKeys = null;

            bcCurveName = curveName;
            lastPrivateScalarHex = dHex;
            lastPublicQxHex = qxHex;
            lastPublicQyHex = qyHex;

            // Synthesise blob fields the rest of the app still reads. The public
            // blob layout matches BCRYPT_ECCKEY_BLOB so existing parsers work
            // unchanged; the magic word is left as P-256's value because callers
            // currently only inspect cbKey + the X/Y region.
            byte[] x = HexToBytesPadded(qxHex);
            byte[] y = HexToBytesPadded(qyHex);
            int cbKey = x.Length;
            publicKeyBlob = new byte[8 + 2 * cbKey];
            Buffer.BlockCopy(BitConverter.GetBytes(0x314B4345), 0, publicKeyBlob, 0, 4); // 'ECK1'
            Buffer.BlockCopy(BitConverter.GetBytes(cbKey), 0, publicKeyBlob, 4, 4);
            Buffer.BlockCopy(x, 0, publicKeyBlob, 8, cbKey);
            Buffer.BlockCopy(y, 0, publicKeyBlob, 8 + cbKey, cbKey);

            byte[] d = HexToBytesPadded(dHex);
            privateKeyBlob = new byte[8 + 3 * cbKey];
            Buffer.BlockCopy(publicKeyBlob, 0, privateKeyBlob, 0, publicKeyBlob.Length);
            Buffer.BlockCopy(d, 0, privateKeyBlob, 8 + 2 * cbKey, cbKey);

            string privateKeyHash;
            using (var sha = SHA256.Create())
                privateKeyHash = Convert.ToBase64String(sha.ComputeHash(privateKeyBlob));

            string publicKeyBase64 = Convert.ToBase64String(publicKeyBlob);

            Log($"Generated REAL {curveName} key pair via BouncyCastle (no CNG stand-in).");
            Log($"  Public Qx = {qxHex}");
            Log($"  Public Qy = {qyHex}");
            Log($"  Private d  = {dHex}");
            Log($"  Private key (SHA-256 fingerprint of blob): {privateKeyHash}");

            return (privateKeyHash, publicKeyBase64, qxHex, qyHex);
        }

        private static byte[] HexToBytesPadded(string hex)
        {
            if (hex == null) return new byte[0];
            if ((hex.Length & 1) != 0) hex = "0" + hex;
            byte[] result = new byte[hex.Length / 2];
            for (int i = 0; i < result.Length; i++)
                result[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return result;
        }

        /// <summary>
        /// Parses Qx, Qy from a BCRYPT_ECCKEY_BLOB-formatted public key blob.
        /// Layout: [Magic:4 LE][cbKey:4 LE][X:cbKey big-endian][Y:cbKey big-endian].
        /// </summary>
        private static (string qxHex, string qyHex) ParseEccPublicBlob(byte[] blob)
        {
            if (blob == null || blob.Length < 8) return (null, null);

            int cbKey = BitConverter.ToInt32(blob, 4);
            if (cbKey <= 0 || blob.Length < 8 + 2 * cbKey) return (null, null);

            byte[] x = new byte[cbKey];
            byte[] y = new byte[cbKey];
            Buffer.BlockCopy(blob, 8, x, 0, cbKey);
            Buffer.BlockCopy(blob, 8 + cbKey, y, 0, cbKey);
            return (BytesToHex(x), BytesToHex(y));
        }

        /// <summary>
        /// Parses the private scalar d from a BCRYPT_ECCPRIVATE_BLOB.
        /// Layout: [Magic:4][cbKey:4][X:cbKey][Y:cbKey][d:cbKey], all big-endian for the coordinates.
        /// </summary>
        private static string ParseEccPrivateScalar(byte[] blob)
        {
            if (blob == null || blob.Length < 8) return null;

            int cbKey = BitConverter.ToInt32(blob, 4);
            int offset = 8 + 2 * cbKey;
            if (cbKey <= 0 || blob.Length < offset + cbKey) return null;

            byte[] d = new byte[cbKey];
            Buffer.BlockCopy(blob, offset, d, 0, cbKey);
            return BytesToHex(d);
        }

        private static string BytesToHex(byte[] bytes)
        {
            if (bytes == null) return null;
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("X2"));
            return sb.ToString();
        }

        /// <summary>
        /// Generates ECC keys using *real* manual point operations
        /// (left-to-right double-and-add over BigInteger arithmetic).
        ///
        /// Audit item 7: this used to log a walkthrough and then defer to CNG
        /// for the actual key material. It now computes Q = d\u00B7G itself on
        /// curves whose generator and order make managed arithmetic feasible
        /// (toy / educational curves). For huge prime-order curves the
        /// computation would still be correct but inappropriately slow, so the
        /// method validates suitability up-front and refuses (no fallback)
        /// rather than secretly switching engines.
        /// </summary>
        private (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeysUsingPointOperations(string curveName)
        {
            // Switching to managed math invalidates any prior BC-mode key state.
            bcCurveName = null;
            privateKey = null;
            eccKeys = null;

            // Validation-first: managed double-and-add is only honest on the
            // small educational curves. Refuse loudly on production-sized ones
            // so the user picks the right tool, not a silent CNG fallback.
            if (curveName != "Basic Curve" && curveName != "Custom Curve")
            {
                throw new NotSupportedException(
                    $"Manual point operations on '{curveName}' would take impractical time. " +
                    "This educational mode is restricted to the 'Basic Curve' and 'Custom Curve' presets. " +
                    "Use 'Windows CNG (Random)' for production-sized curves.");
            }

            BigInteger a = curveParameters.a;
            BigInteger p = curveParameters.p;
            BigInteger n = curveParameters.n;
            BigInteger gx = Ecc.CustomCurveValidator.ParseInteger(curveParameters.G.Gx);
            BigInteger gy = Ecc.CustomCurveValidator.ParseInteger(curveParameters.G.Gy);
            var generator = Ecc.ManagedEccMath.AffinePoint.FromAffine(gx, gy);

            if (!Ecc.ManagedEccMath.IsOnCurve(generator, a, curveParameters.b, p))
                throw new InvalidOperationException(
                    $"Configured generator ({gx}, {gy}) is not on the curve y\u00B2 = x\u00B3 + {a}x + {curveParameters.b} (mod {p}). " +
                    "Edit the curve parameters in the Custom Curve editor to provide a valid generator.");

            Log("  1. Starting with base point G");
            Log($"     G = ({gx}, {gy})  on  y\u00B2 = x\u00B3 + {a}x + {curveParameters.b} (mod {p})");

            Log("  2. Generating random scalar d \u2208 [1, n-1] from a CSPRNG");
            BigInteger d = Ecc.ManagedEccMath.RandomScalar(n);
            Log($"     d = {d}  (n = {n})");

            Log("  3. Computing Q = d \u00B7 G via left-to-right double-and-add");
            int stepCount = 0;
            var Q = Ecc.ManagedEccMath.Multiply(d, generator, a, p, onStep: (bit, op, point) =>
            {
                stepCount++;
                if (stepCount <= 12) Log($"     bit {bit,3}  {op,-6}  -> {point}");
                else if (stepCount == 13) Log("     \u2026 (further steps suppressed for brevity)");
            });
            Log($"     Total point operations performed: {stepCount}");

            if (Q.IsInfinity)
                throw new InvalidOperationException(
                    "Computed Q = d\u00B7G is the point at infinity \u2014 the generator's order does not match the configured n. " +
                    "Run the Custom Curve editor's Validate to diagnose.");

            string qxHex = Q.X.ToString("X");
            string qyHex = Q.Y.ToString("X");

            // Synthesise a deterministic 'blob' so the pipeline's record/sign
            // surface still has something to hash. We never substitute a CNG key.
            byte[] dBytes = d.ToByteArray();
            string privateKeyHashStr;
            using (var sha = SHA256.Create())
            {
                privateKeyHashStr = Convert.ToBase64String(sha.ComputeHash(dBytes));
            }

            // Cache the real material so the UI's r/s/hash + (Qx, Qy) panels
            // show the genuine values from this computation.
            lastPrivateScalarHex = d.ToString("X");
            lastPublicQxHex = qxHex;
            lastPublicQyHex = qyHex;

            // Public-key string: 04 || X || Y (uncompressed SEC-1).
            string publicKeyBase64 = Convert.ToBase64String(BuildUncompressedPoint(qxHex, qyHex));

            Log($"  4. Q = d \u00B7 G = ({qxHex}, {qyHex})");
            Log("     This is REAL managed arithmetic \u2014 no CNG fallback was used.");

            return (privateKeyHashStr, publicKeyBase64, qxHex, qyHex);
        }

        private static byte[] BuildUncompressedPoint(string xHex, string yHex)
        {
            byte[] x = HexToBytes(xHex);
            byte[] y = HexToBytes(yHex);
            byte[] result = new byte[1 + x.Length + y.Length];
            result[0] = 0x04;
            Buffer.BlockCopy(x, 0, result, 1, x.Length);
            Buffer.BlockCopy(y, 0, result, 1 + x.Length, y.Length);
            return result;
        }

        private static byte[] HexToBytes(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return Array.Empty<byte>();
            if ((hex.Length & 1) != 0) hex = "0" + hex;
            byte[] bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++)
                bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return bytes;
        }

        /// <summary>
        /// Generates ECC keys deterministically from a user-supplied seed:
        ///   d = (HMAC-SHA256(seed, seed) reduced mod n), then Q = d\u00B7G
        /// via real managed point arithmetic. Same seed + same curve always
        /// yields the same (d, Q) — that is the *point* of deterministic mode.
        ///
        /// Previous behaviour walked the user through HMAC derivation and then
        /// silently returned a fresh CNG random key, which violated both the
        /// user's expectation and the project's no-fallback rule. That silent
        /// substitution is gone: on production-sized curves the method refuses
        /// (NotSupportedException) rather than guessing.
        /// </summary>
        public (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeysDeterministic(
            string curveName, string seed = null)
        {
            // A deterministic key without a seed is just a random key: refuse
            // rather than invent a default (no fallback / guessing per spec).
            if (string.IsNullOrWhiteSpace(seed))
            {
                throw new ArgumentException(
                    "Deterministic key generation requires a non-empty seed. " +
                    "Enter a seed phrase in the 'Seed (Deterministic only)' box \u2014 " +
                    "the same seed on the same curve always produces the same key pair.",
                    nameof(seed));
            }

            // Managed point arithmetic is only honest on the small educational
            // curves. Refuse loudly on production-sized ones so the user picks
            // the right tool; do not silently fall back to CNG (which would
            // also destroy determinism).
            if (curveName != "Basic Curve" && curveName != "Custom Curve")
            {
                throw new NotSupportedException(
                    $"Deterministic key generation on '{curveName}' is not supported in this educational tool. " +
                    "The managed double-and-add used for determinism is only feasible on the small " +
                    "'Basic Curve' / 'Custom Curve' presets. Use 'Windows CNG (Random)' for production-sized curves.");
            }

            // Switching to managed math invalidates any prior BC/CNG key state.
            bcCurveName = null;
            privateKey = null;
            eccKeys = null;

            BigInteger a = curveParameters.a;
            BigInteger p = curveParameters.p;
            BigInteger n = curveParameters.n;
            if (n <= 1 || p <= 1)
                throw new InvalidOperationException(
                    "Curve parameters (n, p) were not populated before key generation. " +
                    "This is an internal wiring bug \u2014 ECCCryptoService.GenerateKeys must push " +
                    "the current curve domain into the key manager before delegating.");

            BigInteger gx = Ecc.CustomCurveValidator.ParseInteger(curveParameters.G.Gx);
            BigInteger gy = Ecc.CustomCurveValidator.ParseInteger(curveParameters.G.Gy);
            var generator = Ecc.ManagedEccMath.AffinePoint.FromAffine(gx, gy);
            if (!Ecc.ManagedEccMath.IsOnCurve(generator, a, curveParameters.b, p))
                throw new InvalidOperationException(
                    $"Configured generator ({gx}, {gy}) is not on y\u00B2 = x\u00B3 + {a}x + {curveParameters.b} (mod {p}).");

            Log($"  1. Seed: \"{seed}\"  (length={seed.Length})");

            byte[] seedBytes = Encoding.UTF8.GetBytes(seed);
            byte[] hmacOut;
            using (var hmac = new HMACSHA256(seedBytes))
            {
                // HMAC-SHA256(seed, seed) \u2014 the second use of the seed is the
                // message; this gives full 256 bits of derived material.
                hmacOut = hmac.ComputeHash(seedBytes);
            }
            Log($"  2. HMAC-SHA256(seed, seed) = {BytesToHex(hmacOut)}");

            // Positive BigInteger from the 32-byte HMAC output (prepend 0x00).
            byte[] positive = new byte[hmacOut.Length + 1];
            Buffer.BlockCopy(hmacOut, 0, positive, 0, hmacOut.Length);
            // BigInteger ctor reads little-endian, so reverse a big-endian view.
            Array.Reverse(positive);
            BigInteger d = new BigInteger(positive) % n;
            if (d == 0) d = 1; // keep d \u2208 [1, n-1]
            Log($"  3. d = HMAC mod n = {d}    (n = {n})");

            Log("  4. Computing Q = d \u00B7 G via real managed double-and-add");
            int stepCount = 0;
            var Q = Ecc.ManagedEccMath.Multiply(d, generator, a, p, onStep: (bit, op, point) =>
            {
                stepCount++;
                if (stepCount <= 8) Log($"     bit {bit,3}  {op,-6}  -> {point}");
                else if (stepCount == 9) Log("     \u2026 (further steps suppressed)");
            });
            if (Q.IsInfinity)
                throw new InvalidOperationException(
                    "Computed Q = d\u00B7G collapsed to infinity \u2014 the generator's order does not match n. " +
                    "Validate the curve in the Custom Curve editor.");

            string qxHex = Q.X.ToString("X");
            string qyHex = Q.Y.ToString("X");
            lastPrivateScalarHex = d.ToString("X");
            lastPublicQxHex = qxHex;
            lastPublicQyHex = qyHex;

            // Deterministic identifier: SHA-256 of d's big-endian bytes.
            string privateKeyHash;
            using (var sha = SHA256.Create())
            {
                byte[] dBytes = d.ToByteArray();
                privateKeyHash = Convert.ToBase64String(sha.ComputeHash(dBytes));
            }
            string publicKeyBase64 = Convert.ToBase64String(BuildUncompressedPoint(qxHex, qyHex));

            Log($"  5. Q = d \u00B7 G = ({qxHex}, {qyHex})");
            Log("     Same seed + same curve will reproduce this exact key pair.");

            return (privateKeyHash, publicKeyBase64, qxHex, qyHex);
        }

        /// <summary>
        /// Configure the key derivation function based on the curve
        /// </summary>
        private void ConfigureKeyDerivationFunction(string curveName)
        {
            switch (curveName)
            {
                case "NIST P-384":
                    eccKeys.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash;
                    eccKeys.HashAlgorithm = CngAlgorithm.Sha384;
                    break;
                case "NIST P-521":
                    eccKeys.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash;
                    eccKeys.HashAlgorithm = CngAlgorithm.Sha512;
                    break;
                default:
                    eccKeys.KeyDerivationFunction = ECDiffieHellmanKeyDerivationFunction.Hash;
                    eccKeys.HashAlgorithm = CngAlgorithm.Sha256;
                    break;
            }
        }

        /// <summary>
        /// Gets the current private key.
        /// </summary>
        public CngKey PrivateKey => privateKey;

        /// <summary>
        /// Gets the current ECC key pair.
        /// </summary>
        public ECDiffieHellmanCng ECCKeys => eccKeys;

        /// <summary>
        /// Checks if keys have been generated.
        /// </summary>
        public bool HasKeys()
        {
            return (eccKeys != null && privateKey != null) || bcCurveName != null;
        }

        /// <summary>
        /// True when the active key pair was produced by the BouncyCastle
        /// engine (e.g. secp256k1). Sign/Verify must route through the BC
        /// engine when this is true.
        /// </summary>
        public bool IsBouncyCastleMode => bcCurveName != null;

        /// <summary>
        /// The BouncyCastle-supported curve name the active key was generated
        /// against, or null when the key is a CNG key.
        /// </summary>
        public string BouncyCastleCurveName => bcCurveName;

        /// <summary>
        /// Gets the private key blob if available.
        /// </summary>
        public byte[] GetPrivateKeyBlob()
        {
            if (privateKeyBlob == null)
            {
                throw new InvalidOperationException("Private key not available.");
            }
            return (byte[])privateKeyBlob.Clone(); // Return a copy for security
        }

        /// <summary>
        /// Gets the public key blob.
        /// </summary>
        public byte[] GetPublicKeyBlob()
        {
            if (publicKeyBlob == null)
            {
                throw new InvalidOperationException("Public key not available.");
            }
            return (byte[])publicKeyBlob.Clone(); // Return a copy
        }

        /// <summary>
        /// Gets the real private scalar d in uppercase hex (big-endian), or null
        /// if CNG would not export it. Never substituted with random data.
        /// </summary>
        public string GetPrivateScalarHex() => lastPrivateScalarHex;

        /// <summary>
        /// Gets the real public point x-coordinate in uppercase hex (big-endian).
        /// </summary>
        public string GetPublicQxHex() => lastPublicQxHex;

        /// <summary>
        /// Gets the real public point y-coordinate in uppercase hex (big-endian).
        /// </summary>
        public string GetPublicQyHex() => lastPublicQyHex;

        /// <summary>
        /// Logs an operation if a handler is registered
        /// </summary>
        private void Log(string message)
        {
            LogOperation?.Invoke(this, message);
        }
    }
}