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

                // Create an ECDsa object using our private key
                ECDsaCng ecdsa = new ECDsaCng(keyManager.PrivateKey);

                // Sign the message
                byte[] messageBytes = Encoding.UTF8.GetBytes(message);
                byte[] signature = ecdsa.SignData(messageBytes);

                // Display the signature as Base64
                string signatureBase64 = Convert.ToBase64String(signature);

                Log("ECDSA Signature Generation:");
                Log($"Message length: {message.Length} characters");
                Log($"Signature (base64): {signatureBase64}");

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

                // Create an ECDsa object using our key
                ECDsaCng ecdsa = new ECDsaCng(keyManager.PrivateKey);

                // Verify the signature
                byte[] messageBytes = Encoding.UTF8.GetBytes(message);
                byte[] signatureBytes = Convert.FromBase64String(signatureBase64);

                bool isValid = ecdsa.VerifyData(messageBytes, signatureBytes);

                Log("ECDSA Signature Verification:");
                Log($"Message length: {message.Length} characters");
                Log($"Signature valid: {isValid}");

                return isValid;
            }
            catch (Exception ex)
            {
                Log($"Error verifying signature: {ex.Message}");
                throw new Exception("Failed to verify signature", ex);
            }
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