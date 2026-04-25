using System;
using System.Collections.Generic;

namespace WpfRSA
{
    /// <summary>
    /// Provides Elliptic Curve Cryptography (ECC) services for encryption, decryption,
    /// signing, and verification.
    /// </summary>
    public class ECCCryptoService
    {
        private readonly ECCKeyManager keyManager;
        private readonly ECCEncryptionService encryptionService;
        private readonly ECCSignatureService signatureService;
        private readonly ECCCurveService curveService;

        // Event for logging operations
        public event EventHandler<string> LogOperation;

        /// <summary>
        /// Initializes a new instance of the ECCCryptoService class.
        /// </summary>
        public ECCCryptoService()
        {
            // Initialize component services
            keyManager = new ECCKeyManager();
            curveService = new ECCCurveService();
            encryptionService = new ECCEncryptionService(keyManager);
            signatureService = new ECCSignatureService(keyManager);

            // Set up logging - forward events directly to parent's LogOperation rather than through Log method
            keyManager.LogOperation += (sender, message) => LogOperation?.Invoke(sender, message);
            curveService.LogOperation += (sender, message) => LogOperation?.Invoke(sender, message);
            encryptionService.LogOperation += (sender, message) => LogOperation?.Invoke(sender, message);
            signatureService.LogOperation += (sender, message) => LogOperation?.Invoke(sender, message);

            Log("ECC Crypto Service initialized");
        }

        #region Curve Management Delegations

        /// <summary>
        /// Gets or sets the selected curve name.
        /// </summary>
        public string SelectedCurveName
        {
            get { return curveService.SelectedCurveName; }
            set { curveService.SelectedCurveName = value; }
        }

        /// <summary>
        /// Gets or sets parameter a in the curve equation.
        /// </summary>
        public System.Numerics.BigInteger CurveParameterA
        {
            get { return curveService.CurveParameterA; }
            set { curveService.CurveParameterA = value; }
        }

        /// <summary>
        /// Gets or sets parameter b in the curve equation.
        /// </summary>
        public System.Numerics.BigInteger CurveParameterB
        {
            get { return curveService.CurveParameterB; }
            set { curveService.CurveParameterB = value; }
        }

        /// <summary>
        /// Gets or sets parameter p in the curve equation.
        /// </summary>
        public System.Numerics.BigInteger CurveParameterP
        {
            get { return curveService.CurveParameterP; }
            set { curveService.CurveParameterP = value; }
        }

        /// <summary>
        /// Sets custom curve parameters.
        /// </summary>
        public void SetCustomCurveParameters(System.Numerics.BigInteger a, System.Numerics.BigInteger b, System.Numerics.BigInteger p)
        {
            curveService.SetCustomCurveParameters(a, b, p);
        }

        /// <summary>
        /// Validates current curve parameters.
        /// </summary>
        public bool ValidateCurveParameters(out string errorMessage)
        {
            return curveService.ValidateCurveParameters(out errorMessage);
        }

        /// <summary>
        /// Gets a list of available curve names.
        /// </summary>
        public string[] GetAvailableCurves()
        {
            return curveService.GetAvailableCurves();
        }

        /// <summary>
        /// Gets the curve equation.
        /// </summary>
        public string GetCurveEquation()
        {
            return curveService.GetCurveEquation();
        }

        /// <summary>
        /// Gets the full curve parameters.
        /// </summary>
        public (System.Numerics.BigInteger a, System.Numerics.BigInteger b, System.Numerics.BigInteger p, (string Gx, string Gy) G, int h, System.Numerics.BigInteger n) GetFullCurveParameters()
        {
            return curveService.GetFullCurveParameters();
        }

        /// <summary>
        /// Gets basic curve parameters.
        /// </summary>
        public (System.Numerics.BigInteger a, System.Numerics.BigInteger b, System.Numerics.BigInteger p) GetCurveParameters()
        {
            return curveService.GetCurveParameters();
        }

        /// <summary>
        /// Gets the number of points on the curve.
        /// </summary>
        public int GetCurvePointCount()
        {
            return curveService.GetCurvePointCount();
        }

        #endregion

        #region Key Management Delegations

        /// <summary>
        /// Generates new ECC keys using the specified method.
        /// </summary>
        public (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeys(string method)
        {
            // Push the current curve domain parameters into the key manager so
            // that Manual (Point Operations) and Deterministic modes have a
            // real (a, b, p, G, n, h) tuple to work with. Without this push
            // the manager would see zeros and silently fail — exactly the kind
            // of silent fallback the project spec forbids.
            keyManager.SetCurveParameters(curveService.GetFullCurveParameters());
            return keyManager.GenerateKeys(curveService.SelectedCurveName, method);
        }

        /// <summary>
        /// Generates new ECC keys using the specified method and an explicit
        /// seed string for Deterministic mode. For other methods the seed is
        /// ignored (and therefore optional at the UI level).
        /// </summary>
        public (string privateKeyHash, string publicKey, string publicKeyX, string publicKeyY) GenerateKeys(string method, string seed)
        {
            keyManager.SetCurveParameters(curveService.GetFullCurveParameters());
            return keyManager.GenerateKeys(curveService.SelectedCurveName, method, seed);
        }

        /// <summary>
        /// Checks if keys have been generated.
        /// </summary>
        public bool HasKeys()
        {
            return keyManager.HasKeys();
        }

        /// <summary>
        /// Gets the private key blob if available.
        /// </summary>
        public byte[] GetPrivateKeyBlob()
        {
            return keyManager.GetPrivateKeyBlob();
        }

        /// <summary>
        /// Gets the public key blob.
        /// </summary>
        public byte[] GetPublicKeyBlob()
        {
            return keyManager.GetPublicKeyBlob();
        }

        /// <summary>
        /// Gets the real private scalar d in uppercase hex, or null if unavailable.
        /// </summary>
        public string GetPrivateScalarHex() => keyManager.GetPrivateScalarHex();

        /// <summary>
        /// Gets the real public point Qx in uppercase hex.
        /// </summary>
        public string GetPublicQxHex() => keyManager.GetPublicQxHex();

        /// <summary>
        /// Gets the real public point Qy in uppercase hex.
        /// </summary>
        public string GetPublicQyHex() => keyManager.GetPublicQyHex();

        #endregion

        #region Encryption Delegations

        /// <summary>
        /// Encrypts a plaintext message using ECIES.
        /// </summary>
        public string Encrypt(string plaintext)
        {
            return encryptionService.Encrypt(plaintext, curveService.SelectedCurveName);
        }

        /// <summary>
        /// Decrypts a ciphertext using ECIES.
        /// </summary>
        public string Decrypt(string ciphertext)
        {
            return encryptionService.Decrypt(ciphertext);
        }

        #endregion

        #region Signature Delegations

        /// <summary>
        /// Signs a message using ECDSA.
        /// </summary>
        public string SignMessage(string message)
        {
            return signatureService.SignMessage(message);
        }

        /// <summary>
        /// Verifies a signature using ECDSA.
        /// </summary>
        public bool VerifySignature(string message, string signatureBase64)
        {
            return signatureService.VerifySignature(message, signatureBase64);
        }

        /// <summary>r-component of the most recent ECDSA signature, uppercase hex.</summary>
        public string LastSignatureRHex => signatureService.LastSignatureRHex;

        /// <summary>s-component of the most recent ECDSA signature, uppercase hex.</summary>
        public string LastSignatureSHex => signatureService.LastSignatureSHex;

        /// <summary>Hex digest of the most recent message that was signed/verified.</summary>
        public string LastMessageHashHex => signatureService.LastMessageHashHex;

        /// <summary>Hash algorithm used for the most recent ECDSA operation.</summary>
        public string LastHashAlgorithm => signatureService.LastHashAlgorithm;

        #endregion

        #region Helper Methods

        /// <summary>
        /// Logs an operation if a handler is registered
        /// </summary>
        private void Log(string message)
        {
            LogOperation?.Invoke(this, message);
        }

        #endregion
    }
}