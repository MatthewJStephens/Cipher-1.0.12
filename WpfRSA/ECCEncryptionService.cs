using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace WpfRSA
{
    /// <summary>
    /// Provides Elliptic Curve Integrated Encryption Scheme (ECIES) functionality
    /// </summary>
    public class ECCEncryptionService
    {
        private readonly ECCKeyManager keyManager;

        // Event for logging operations
        public event EventHandler<string> LogOperation;

        /// <summary>
        /// Initializes a new instance of the ECCEncryptionService class.
        /// </summary>
        /// <param name="keyManager">Key manager to use for encryption/decryption operations</param>
        public ECCEncryptionService(ECCKeyManager keyManager)
        {
            this.keyManager = keyManager ?? throw new ArgumentNullException(nameof(keyManager));
        }

        /// <summary>
        /// Encrypts a plaintext message using ECIES.
        /// </summary>
        /// <param name="plaintext">The plaintext to encrypt.</param>
        /// <param name="curveName">The curve name being used</param>
        /// <returns>The formatted ciphertext containing the ephemeral public key, IV, and encrypted data.</returns>
        public string Encrypt(string plaintext, string curveName)
        {
            try
            {
                if (!keyManager.HasKeys())
                {
                    throw new InvalidOperationException("Please generate ECC keys first.");
                }

                if (string.IsNullOrEmpty(plaintext))
                {
                    throw new ArgumentException("Plaintext cannot be empty.");
                }

                // Create an ephemeral key for this encryption using the same algorithm
                CngAlgorithm curveAlgorithm;
                switch (curveName)
                {
                    case "NIST P-384": curveAlgorithm = CngAlgorithm.ECDiffieHellmanP384; break;
                    case "NIST P-521": curveAlgorithm = CngAlgorithm.ECDiffieHellmanP521; break;
                    default: curveAlgorithm = CngAlgorithm.ECDiffieHellmanP256; break; // Default to P-256
                }

                // Generate ephemeral key for this encryption
                CngKey ephemeralKey = CngKey.Create(curveAlgorithm);
                ECDiffieHellmanCng ephemeralECDH = new ECDiffieHellmanCng(ephemeralKey);
                ephemeralECDH.KeyDerivationFunction = keyManager.ECCKeys.KeyDerivationFunction;
                ephemeralECDH.HashAlgorithm = keyManager.ECCKeys.HashAlgorithm;

                // Get the ephemeral public key
                byte[] ephemeralPublicKey = ephemeralECDH.PublicKey.ToByteArray();

                // Derive shared secret with recipient's public key
                byte[] sharedSecret = ephemeralECDH.DeriveKeyMaterial(keyManager.ECCKeys.PublicKey);

                // Encrypt using the shared secret
                string ciphertext = EncryptWithSharedSecret(plaintext, sharedSecret, ephemeralPublicKey);

                // Single, consolidated log message instead of multiple lines
                Log($"ECIES Encryption: Plaintext length: {plaintext.Length} characters. Ciphertext contains ephemeral public key, IV, and encrypted data.");

                return ciphertext;
            }
            catch (Exception ex)
            {
                Log($"Error during ECC encryption: {ex.Message}");
                throw new Exception("Failed to encrypt using ECC", ex);
            }
        }

        /// <summary>
        /// Encrypts plaintext using a shared secret
        /// </summary>
        private string EncryptWithSharedSecret(string plaintext, byte[] sharedSecret, byte[] ephemeralPublicKey)
        {
            using (var hmac = new HMACSHA256(sharedSecret))
            {
                byte[] keyMaterial = hmac.ComputeHash(Encoding.UTF8.GetBytes("ECC-Encrypt"));
                byte[] ivMaterial = hmac.ComputeHash(Encoding.UTF8.GetBytes("ECC-IV"));

                // Create AES key and IV
                byte[] key = new byte[32]; // 256-bit key
                byte[] iv = new byte[16];  // 128-bit IV
                Array.Copy(keyMaterial, key, Math.Min(keyMaterial.Length, 32));
                Array.Copy(ivMaterial, iv, Math.Min(ivMaterial.Length, 16));

                // Encrypt the plaintext
                byte[] plainBytes = Encoding.UTF8.GetBytes(plaintext);
                byte[] encryptedBytes;

                using (var aes = new AesCryptoServiceProvider())
                {
                    aes.Key = key;
                    aes.IV = iv;
                    aes.Padding = PaddingMode.PKCS7;

                    using (var encryptor = aes.CreateEncryptor())
                    using (var ms = new MemoryStream())
                    {
                        using (var cs = new CryptoStream(ms, encryptor, CryptoStreamMode.Write))
                        {
                            cs.Write(plainBytes, 0, plainBytes.Length);
                            cs.FlushFinalBlock();
                        }
                        encryptedBytes = ms.ToArray();
                    }
                }

                // Format the ciphertext with metadata
                string ephemeralPublicBase64 = Convert.ToBase64String(ephemeralPublicKey);
                string ivBase64 = Convert.ToBase64String(iv);
                string encryptedBase64 = Convert.ToBase64String(encryptedBytes);

                // Create formatted ciphertext
                return $"EphemeralPublicKey:{ephemeralPublicBase64}\nIV:{ivBase64}\nData:{encryptedBase64}";
            }
        }

        /// <summary>
        /// Decrypts a ciphertext using ECIES.
        /// </summary>
        /// <param name="ciphertext">The formatted ciphertext to decrypt.</param>
        /// <returns>The decrypted plaintext.</returns>
        public string Decrypt(string ciphertext)
        {
            try
            {
                if (!keyManager.HasKeys())
                {
                    throw new InvalidOperationException("Please generate ECC keys first.");
                }

                if (string.IsNullOrEmpty(ciphertext))
                {
                    throw new ArgumentException("Ciphertext cannot be empty.");
                }

                // Parse the components from the formatted ciphertext
                Dictionary<string, string> parts = ParseCiphertext(ciphertext);

                // Extract the components
                byte[] ephemeralPublicBlob = Convert.FromBase64String(parts["EphemeralPublicKey"]);
                byte[] iv = Convert.FromBase64String(parts["IV"]);
                byte[] encryptedData = Convert.FromBase64String(parts["Data"]);

                // Import the ephemeral public key
                CngKey ephemeralPublicKey;
                try
                {
                    ephemeralPublicKey = CngKey.Import(ephemeralPublicBlob, CngKeyBlobFormat.EccPublicBlob);
                }
                catch (Exception ex)
                {
                    throw new CryptographicException("Failed to import ephemeral public key", ex);
                }

                // Create ECDiffieHellmanCng instance for the ephemeral public key
                ECDiffieHellmanCng ephemeralECDH = new ECDiffieHellmanCng(ephemeralPublicKey);
                byte[] sharedSecret;

                try
                {
                    // Derive shared secret using our private key and the ephemeral public key
                    sharedSecret = keyManager.ECCKeys.DeriveKeyMaterial(ephemeralECDH.PublicKey);
                }
                catch (Exception ex)
                {
                    Log($"Error deriving shared secret: {ex.Message}");
                    throw new CryptographicException("Failed to derive shared secret", ex);
                }

                // Decrypt using the shared secret
                string decryptedText = DecryptWithSharedSecret(sharedSecret, iv, encryptedData);

                // Single log line with relevant information
                Log($"ECIES Decryption: Completed successfully. Message length: {decryptedText.Length} characters");

                return decryptedText;
            }
            catch (Exception ex)
            {
                Log($"Error during ECC decryption: {ex.Message}");
                throw new Exception("Failed to decrypt using ECC", ex);
            }
        }

        /// <summary>
        /// Parse the ciphertext into its components
        /// </summary>
        private Dictionary<string, string> ParseCiphertext(string ciphertext)
        {
            Dictionary<string, string> parts = new Dictionary<string, string>();
            foreach (string line in ciphertext.Split('\n'))
            {
                int colonIndex = line.IndexOf(':');
                if (colonIndex > 0)
                {
                    string key = line.Substring(0, colonIndex);
                    string value = line.Substring(colonIndex + 1);
                    parts[key] = value;
                }
            }

            // Check if all required components are present
            if (!parts.ContainsKey("EphemeralPublicKey") ||
                !parts.ContainsKey("IV") ||
                !parts.ContainsKey("Data"))
            {
                throw new FormatException("Invalid ciphertext format. Missing required components.");
            }

            return parts;
        }

        /// <summary>
        /// Decrypts data using a shared secret
        /// </summary>
        private string DecryptWithSharedSecret(byte[] sharedSecret, byte[] iv, byte[] encryptedData)
        {
            using (var hmac = new HMACSHA256(sharedSecret))
            {
                byte[] keyMaterial = hmac.ComputeHash(Encoding.UTF8.GetBytes("ECC-Encrypt"));
                byte[] key = new byte[32]; // 256-bit key
                Array.Copy(keyMaterial, key, Math.Min(keyMaterial.Length, key.Length));

                // Decrypt the data
                byte[] decryptedBytes;
                using (var aes = new AesManaged())
                {
                    aes.Key = key;
                    aes.IV = iv;
                    aes.Padding = PaddingMode.PKCS7;

                    using (var decryptor = aes.CreateDecryptor())
                    {
                        try
                        {
                            using (var ms = new MemoryStream())
                            {
                                using (var cs = new CryptoStream(new MemoryStream(encryptedData), decryptor, CryptoStreamMode.Read))
                                {
                                    byte[] buffer = new byte[1024];
                                    int bytesRead;
                                    while ((bytesRead = cs.Read(buffer, 0, buffer.Length)) > 0)
                                    {
                                        ms.Write(buffer, 0, bytesRead);
                                    }
                                }
                                decryptedBytes = ms.ToArray();
                            }
                        }
                        catch (Exception ex)
                        {
                            // Keep a simplified error log
                            Log("ECIES Decryption failed");
                            throw new CryptographicException("Failed to decrypt data", ex);
                        }
                    }
                }

                return Encoding.UTF8.GetString(decryptedBytes);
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