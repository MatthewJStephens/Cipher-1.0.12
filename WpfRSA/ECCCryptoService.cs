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
        public double CurveParameterA
        {
            get { return curveService.CurveParameterA; }
            set { curveService.CurveParameterA = value; }
        }

        /// <summary>
        /// Gets or sets parameter b in the curve equation.
        /// </summary>
        public double CurveParameterB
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
        public void SetCustomCurveParameters(double a, double b, System.Numerics.BigInteger p)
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
        public (double a, double b, System.Numerics.BigInteger p, (string Gx, string Gy) G, int h, System.Numerics.BigInteger n) GetFullCurveParameters()
        {
            return curveService.GetFullCurveParameters();
        }

        /// <summary>
        /// Gets basic curve parameters.
        /// </summary>
        public (double a, double b, System.Numerics.BigInteger p) GetCurveParameters()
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
            return keyManager.GenerateKeys(curveService.SelectedCurveName, method);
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