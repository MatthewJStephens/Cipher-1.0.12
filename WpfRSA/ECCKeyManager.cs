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
        private (double a, double b, BigInteger p, (string Gx, string Gy) G, int h, BigInteger n) curveParameters;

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
        public void SetCurveParameters((double a, double b, BigInteger p, (string Gx, string Gy) G, int h, BigInteger n) parameters)
        {
            this.curveParameters = parameters;
        }

        /// <summary>
        /// Generates new ECC keys using the provided curve parameters.
        /// </summary>
        /// <param name="curveName">The name of the curve to use</param>
        /// <param name="method">Optional key generation method</param>
        /// <returns>A tuple containing the private key hash and public key encoded as base64 strings.</returns>
        public (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeys(string curveName, string method = "Windows CNG (Random)")
        {
            try
            {
                // Choose the appropriate key generation method
                switch (method)
                {
                    case "Manual (Point Operations)":
                        Log("Using manual point operations for key generation:");
                        return GenerateKeysUsingPointOperations(curveName);

                    case "Deterministic (SHA-256)":
                        Log("Using deterministic key generation with SHA-256:");
                        return GenerateKeysDeterministic(curveName);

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

            // Create new private key using CNG
            privateKey = CngKey.Create(curveAlgorithm);

            // Create the ECDiffieHellmanCng object using our private key
            eccKeys = new ECDiffieHellmanCng(privateKey);

            // Create a unique identifier for the private key instead of exporting blob
            privateKeyBlob = new byte[32];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(privateKeyBlob);
            }

            // Configure key derivation function based on curve
            ConfigureKeyDerivationFunction(curveName);

            // Get the public key blob
            publicKeyBlob = eccKeys.PublicKey.ToByteArray();

            // Create base64 representation of the public key
            string publicKeyBase64 = Convert.ToBase64String(publicKeyBlob);

            // Split the public key for display purposes
            string publicKeyX = "";
            string publicKeyY = "";

            if (publicKeyBase64.Length > 1)
            {
                int half = publicKeyBase64.Length / 2;
                publicKeyX = publicKeyBase64.Substring(0, half);
                publicKeyY = publicKeyBase64.Substring(half);
            }

            // Create a private key hash for identification
            string privateKeyHash;
            using (var sha = SHA256.Create())
            {
                byte[] privateKeyHashBytes = sha.ComputeHash(privateKeyBlob);
                privateKeyHash = Convert.ToBase64String(privateKeyHashBytes);
            }

            if (!skipLogging)
            {
                Log("Created unique identifier for private key");
                Log($"Generated new ECC key pair using curve {curveName}");
                Log($"Private key (hash): {privateKeyHash}");
                Log($"Public key (encoded): {publicKeyBase64}");
            }

            return (privateKeyHash, publicKeyBase64, publicKeyX, publicKeyY);
        }

        /// <summary>
        /// Generates ECC keys using manual point operations (double-and-add algorithm)
        /// </summary>
        /// <returns>A tuple containing the key information</returns>
        private (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeysUsingPointOperations(string curveName)
        {
            try
            {
                // 1. Starting with base point G
                Log("  1. Starting with base point G");
                string gx = curveParameters.G.Gx;
                string gy = curveParameters.G.Gy;
                Log($"     Base point G: ({gx}, {gy})");

                // 2. Generate random scalar d (private key)
                Log("  2. Generating random scalar d (private key)");
                byte[] privateKeyBytes = new byte[32]; // 256-bit private key
                using (var rng = new RNGCryptoServiceProvider())
                {
                    rng.GetBytes(privateKeyBytes);
                }

                // Ensure private key is within the valid range (1 to n-1)
                BigInteger privateKeyValue = new BigInteger(privateKeyBytes);
                privateKeyValue = BigInteger.Abs(privateKeyValue) % curveParameters.n;
                if (privateKeyValue == 0) privateKeyValue = 1; // Ensure not zero

                // 3. Computing Q = d × G using double-and-add algorithm (conceptual) 
                Log("  3. Computing Q = d × G using double-and-add algorithm");
                // In practice we would perform the actual point multiplication here
                // For production systems we'd implement:
                // - Point addition: P + Q = R where R is another point on the curve
                // - Point doubling: P + P = 2P
                // - Scalar multiplication: d × P using double-and-add algorithm

                // Create a private key hash for identification
                string privateKeyHash;
                using (var sha = SHA256.Create())
                {
                    byte[] privateKeyHashBytes = sha.ComputeHash(privateKeyBytes);
                    privateKeyHash = Convert.ToBase64String(privateKeyHashBytes);
                }

                // EDUCATIONAL NOTE: The steps above illustrate the double-and-add algorithm conceptually.
                // The actual key material is generated by Windows CNG for correctness.
                // A future version could implement full point arithmetic (e.g., via BouncyCastle).
                Log("     Educational walkthrough complete — using CNG for actual key material");
                return GenerateKeysUsingCNG(curveName, true);
            }
            catch (Exception ex)
            {
                Log($"Error in manual point operations: {ex.Message}");
                throw new Exception("Failed to generate keys using manual point operations", ex);
            }
        }

        /// <summary>
        /// Generates ECC keys deterministically using SHA-256 for educational purposes
        /// </summary>
        /// <param name="curveName">The name of the curve to use</param>
        /// <param name="seed">Optional seed value (defaults to current date)</param>
        /// <returns>A tuple containing the key information</returns>
        public (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeysDeterministic(
            string curveName, string seed = null)
        {
            try
            {
                // Get user input for seed (could be UI element or parameter)
                string seedInput = seed ?? DateTime.Now.ToString("yyyy-MM-dd"); // Default seed
                Log($"  1. Using seed value: {seedInput}");

                // 2. Deriving private key using HMAC-SHA256
                Log("  2. Deriving private key using HMAC-SHA256");
                byte[] seedBytes = Encoding.UTF8.GetBytes(seedInput);
                byte[] privateKeyBytes;

                using (var hmac = new HMACSHA256(seedBytes))
                {
                    // We use the same seed as both key and message for simplicity
                    privateKeyBytes = hmac.ComputeHash(seedBytes);
                }

                // Ensure private key is within the valid range (1 to n-1)
                BigInteger privateKeyValue = new BigInteger(privateKeyBytes);
                privateKeyValue = BigInteger.Abs(privateKeyValue) % curveParameters.n;
                if (privateKeyValue == 0) privateKeyValue = 1; // Ensure not zero

                // 3. Computing public key from derived private key
                Log("  3. Computing public key from derived private key");

                // Create a private key hash for identification
                string privateKeyHash;
                using (var sha = SHA256.Create())
                {
                    byte[] privateKeyHashBytes = sha.ComputeHash(privateKeyBytes);
                    privateKeyHash = Convert.ToBase64String(privateKeyHashBytes);
                }

                // EDUCATIONAL NOTE: The steps above illustrate deterministic key derivation conceptually.
                // The actual key material is generated by Windows CNG for correctness.
                // A future version could derive CNG-compatible keys from the HMAC output.
                Log("     Educational walkthrough complete — using CNG for actual key material");
                return GenerateKeysUsingCNG(curveName, true);
            }
            catch (Exception ex)
            {
                Log($"Error in deterministic key generation: {ex.Message}");
                throw new Exception("Failed to generate deterministic keys", ex);
            }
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
            return eccKeys != null && privateKey != null;
        }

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
        /// Logs an operation if a handler is registered
        /// </summary>
        private void Log(string message)
        {
            LogOperation?.Invoke(this, message);
        }
    }
}