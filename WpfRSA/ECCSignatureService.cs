using System;
using System.Security.Cryptography;
using System.Text;

namespace WpfRSA
{
    /// <summary>
    /// Provides Elliptic Curve Digital Signature Algorithm (ECDSA) functionality
    /// </summary>
    public class ECCSignatureService
    {
        private readonly ECCKeyManager keyManager;

        // Captured details from the most recent successful Sign/Verify operation,
        // exposed so the UI can render the (r, s, message-hash) triple instead of
        // an opaque base64 blob. Reset to null at the start of every operation.
        private string lastSignatureRHex;
        private string lastSignatureSHex;
        private string lastMessageHashHex;
        private string lastHashAlgorithm;
        private int lastSignatureByteLength;

        // Event for logging operations
        public event EventHandler<string> LogOperation;

        /// <summary>
        /// Initializes a new instance of the ECCSignatureService class.
        /// </summary>
        /// <param name="keyManager">Key manager to use for signing/verification operations</param>
        public ECCSignatureService(ECCKeyManager keyManager)
        {
            this.keyManager = keyManager ?? throw new ArgumentNullException(nameof(keyManager));
        }

        /// <summary>
        /// Gets the r-component of the last signature in uppercase hex (big-endian),
        /// or null if no signature has been produced or verified yet.
        /// </summary>
        public string LastSignatureRHex => lastSignatureRHex;

        /// <summary>
        /// Gets the s-component of the last signature in uppercase hex (big-endian).
        /// </summary>
        public string LastSignatureSHex => lastSignatureSHex;

        /// <summary>
        /// Gets the hex digest of the last message that was signed/verified.
        /// </summary>
        public string LastMessageHashHex => lastMessageHashHex;

        /// <summary>Hash algorithm name used for the last message digest.</summary>
        public string LastHashAlgorithm => lastHashAlgorithm;

        /// <summary>
        /// Signs a message using ECDSA.
        /// </summary>
        /// <param name="message">The message to sign.</param>
        /// <returns>The signature as a base64 string.</returns>
        public string SignMessage(string message)
        {
            try
            {
                if (!keyManager.HasKeys())
                {
                    throw new InvalidOperationException("Please generate ECC keys first.");
                }

                if (string.IsNullOrEmpty(message))
                {
                    throw new ArgumentException("Message cannot be empty.");
                }

                // Reset captured detail so a partial failure cannot leave stale data behind.
                lastSignatureRHex = null;
                lastSignatureSHex = null;
                lastMessageHashHex = null;
                lastHashAlgorithm = null;
                lastSignatureByteLength = 0;

                // BouncyCastle path — used for keys generated on curves CNG
                // cannot do (e.g. secp256k1). The branch is intentional: the
                // key manager flagged itself as BC-mode at generation time.
                if (keyManager.IsBouncyCastleMode)
                {
                    return SignWithBouncyCastle(message);
                }

                // Create an ECDsa object using our private key
                ECDsaCng ecdsa = new ECDsaCng(keyManager.PrivateKey);

                // Sign the message
                byte[] messageBytes = Encoding.UTF8.GetBytes(message);
                byte[] signature = ecdsa.SignData(messageBytes);

                // CNG ECDsaCng.SignData returns the IEEE-P1363 fixed-size format:
                //   r || s, each encoded big-endian and zero-padded to (curve-bit-length / 8).
                CaptureSignatureDetails(signature, messageBytes, ecdsa.HashAlgorithm.Algorithm);

                // Display the signature as Base64
                string signatureBase64 = Convert.ToBase64String(signature);

                Log("ECDSA Signature Generation:");
                Log($"  Hash algorithm : {lastHashAlgorithm}");
                Log($"  Message digest : {lastMessageHashHex}");
                Log($"  Signature r    : {lastSignatureRHex}");
                Log($"  Signature s    : {lastSignatureSHex}");
                Log($"  Signature (base64, IEEE-P1363 r||s): {signatureBase64}");

                return signatureBase64;
            }
            catch (Exception ex)
            {
                Log($"Error signing message: {ex.Message}");
                throw new Exception("Failed to sign message using ECDSA", ex);
            }
        }

        /// <summary>
        /// Verifies a signature using ECDSA.
        /// </summary>
        /// <param name="message">The original message.</param>
        /// <param name="signatureBase64">The signature as a base64 string.</param>
        /// <returns>True if the signature is valid, false otherwise.</returns>
        public bool VerifySignature(string message, string signatureBase64)
        {
            try
            {
                if (!keyManager.HasKeys())
                {
                    throw new InvalidOperationException("Please generate ECC keys first.");
                }

                if (string.IsNullOrEmpty(message) || string.IsNullOrEmpty(signatureBase64))
                {
                    throw new ArgumentException("Message and signature cannot be empty.");
                }

                // Reset before capture
                lastSignatureRHex = null;
                lastSignatureSHex = null;
                lastMessageHashHex = null;
                lastHashAlgorithm = null;
                lastSignatureByteLength = 0;

                if (keyManager.IsBouncyCastleMode)
                {
                    return VerifyWithBouncyCastle(message, signatureBase64);
                }

                // Create an ECDsa object using our key
                ECDsaCng ecdsa = new ECDsaCng(keyManager.PrivateKey);

                // Verify the signature
                byte[] messageBytes = Encoding.UTF8.GetBytes(message);
                byte[] signatureBytes = Convert.FromBase64String(signatureBase64);

                CaptureSignatureDetails(signatureBytes, messageBytes, ecdsa.HashAlgorithm.Algorithm);

                bool isValid = ecdsa.VerifyData(messageBytes, signatureBytes);

                Log("ECDSA Signature Verification:");
                Log($"  Hash algorithm : {lastHashAlgorithm}");
                Log($"  Message digest : {lastMessageHashHex}");
                Log($"  Signature r    : {lastSignatureRHex}");
                Log($"  Signature s    : {lastSignatureSHex}");
                Log($"  Signature valid: {isValid}");

                return isValid;
            }
            catch (Exception ex)
            {
                Log($"Error verifying signature: {ex.Message}");
                throw new Exception("Failed to verify signature", ex);
            }
        }

        /// <summary>
        /// ECDSA signing routed through BouncyCastle for curves CNG cannot do.
        /// Produces an IEEE-P1363 r||s blob (matching the CNG path) and stores
        /// the same captured detail so the UI panel works identically.
        /// </summary>
        private string SignWithBouncyCastle(string message)
        {
            string curveName = keyManager.BouncyCastleCurveName;
            string dHex = keyManager.GetPrivateScalarHex();
            if (string.IsNullOrEmpty(dHex))
                throw new InvalidOperationException(
                    "BouncyCastle key was generated but the private scalar is unavailable.");

            var (rHex, sHex) = Crypto.BouncyCastleEccEngine.SignEcdsa(curveName, dHex, message);

            byte[] r = HexToBytes(rHex);
            byte[] s = HexToBytes(sHex);
            byte[] sig = new byte[r.Length + s.Length];
            Buffer.BlockCopy(r, 0, sig, 0, r.Length);
            Buffer.BlockCopy(s, 0, sig, r.Length, s.Length);

            byte[] messageBytes = Encoding.UTF8.GetBytes(message);
            CaptureSignatureDetails(sig, messageBytes, "SHA256");

            string sigBase64 = Convert.ToBase64String(sig);
            Log($"ECDSA Signature Generation (BouncyCastle, {curveName}):");
            Log($"  Hash algorithm : {lastHashAlgorithm}");
            Log($"  Message digest : {lastMessageHashHex}");
            Log($"  Signature r    : {lastSignatureRHex}");
            Log($"  Signature s    : {lastSignatureSHex}");
            Log($"  Signature (base64, IEEE-P1363 r||s): {sigBase64}");
            return sigBase64;
        }

        /// <summary>ECDSA verification via BouncyCastle for BC-generated keys.</summary>
        private bool VerifyWithBouncyCastle(string message, string signatureBase64)
        {
            string curveName = keyManager.BouncyCastleCurveName;
            string qx = keyManager.GetPublicQxHex();
            string qy = keyManager.GetPublicQyHex();
            byte[] sig = Convert.FromBase64String(signatureBase64);
            if ((sig.Length & 1) != 0)
                throw new InvalidOperationException(
                    $"Signature length {sig.Length} is not a valid IEEE-P1363 (r||s) blob.");

            int half = sig.Length / 2;
            byte[] r = new byte[half];
            byte[] s = new byte[half];
            Buffer.BlockCopy(sig, 0, r, 0, half);
            Buffer.BlockCopy(sig, half, s, 0, half);

            string rHex = BytesToHex(r);
            string sHex = BytesToHex(s);

            byte[] messageBytes = Encoding.UTF8.GetBytes(message);
            CaptureSignatureDetails(sig, messageBytes, "SHA256");

            bool ok = Crypto.BouncyCastleEccEngine.VerifyEcdsa(curveName, qx, qy, message, rHex, sHex);
            Log($"ECDSA Signature Verification (BouncyCastle, {curveName}):");
            Log($"  Hash algorithm : {lastHashAlgorithm}");
            Log($"  Message digest : {lastMessageHashHex}");
            Log($"  Signature r    : {lastSignatureRHex}");
            Log($"  Signature s    : {lastSignatureSHex}");
            Log($"  Signature valid: {ok}");
            return ok;
        }

        private static byte[] HexToBytes(string hex)
        {
            if (string.IsNullOrEmpty(hex)) return new byte[0];
            if ((hex.Length & 1) != 0) hex = "0" + hex;
            byte[] result = new byte[hex.Length / 2];
            for (int i = 0; i < result.Length; i++)
                result[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return result;
        }

        /// <summary>
        /// Splits an IEEE-P1363 ECDSA signature blob into its r and s components
        /// and captures the message hash that was signed. Throws if the blob has
        /// an odd length (impossible for P-1363) so we never silently misreport.
        /// </summary>
        private void CaptureSignatureDetails(byte[] signature, byte[] message, string hashName)
        {
            if (signature == null || signature.Length == 0)
                throw new InvalidOperationException("Signature blob is empty.");
            if ((signature.Length & 1) != 0)
                throw new InvalidOperationException(
                    $"Signature length {signature.Length} is not even; cannot split into (r, s).");

            int half = signature.Length / 2;
            byte[] r = new byte[half];
            byte[] s = new byte[half];
            Buffer.BlockCopy(signature, 0, r, 0, half);
            Buffer.BlockCopy(signature, half, s, 0, half);

            lastSignatureByteLength = signature.Length;
            lastSignatureRHex = BytesToHex(r);
            lastSignatureSHex = BytesToHex(s);
            lastHashAlgorithm = hashName ?? "(unknown)";

            using (var hash = HashAlgorithm.Create(hashName) ?? SHA256.Create())
            {
                byte[] digest = hash.ComputeHash(message);
                lastMessageHashHex = BytesToHex(digest);
            }
        }

        private static string BytesToHex(byte[] bytes)
        {
            if (bytes == null) return null;
            var sb = new StringBuilder(bytes.Length * 2);
            foreach (byte b in bytes) sb.Append(b.ToString("X2"));
            return sb.ToString();
        }

        /// <summary>
        /// Logs an operation if a handler is registered.
        /// </summary>
        private void Log(string message)
        {
            LogOperation?.Invoke(this, message);
        }
    }
}