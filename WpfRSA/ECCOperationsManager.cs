using System;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using WpfRSA.Ecc;

namespace WpfRSA
{
    /// <summary>
    /// Manages ECC cryptographic operations (encryption, decryption, signing, verification)
    /// </summary>
    public class ECCOperationsManager
    {
        private readonly ECCCryptoService eccService;
        private readonly TextBox plaintextTextBox;
        private readonly TextBox ciphertextTextBox;
        private readonly TextBox decipheredTextBox;
        private readonly TextBox messageToSignTextBox;
        private readonly TextBox signatureTextBox;
        // Split ciphertext views (audit: do not lump EphemeralPublicKey/IV/Data
        // into a single confusing string). These are optional \u2014 when null,
        // only the legacy composite textbox is used.
        private TextBox ephemeralPublicKeyTextBox;
        private TextBox ivTextBox;
        private TextBox dataTextBox;
        private EccPipeline pipeline;

        // Delegate for logging
        public delegate void LogMessageHandler(string message);
        private readonly LogMessageHandler logHandler;

        /// <summary>
        /// Initializes a new instance of ECCOperationsManager
        /// </summary>
        public ECCOperationsManager(
            ECCCryptoService eccService,
            TextBox plaintextTextBox,
            TextBox ciphertextTextBox,
            TextBox messageToSignTextBox,
            TextBox signatureTextBox,
            LogMessageHandler logHandler = null,
            TextBox decipheredTextBox = null)
        {
            this.eccService = eccService ?? throw new ArgumentNullException(nameof(eccService));
            this.plaintextTextBox = plaintextTextBox ?? throw new ArgumentNullException(nameof(plaintextTextBox));
            this.ciphertextTextBox = ciphertextTextBox ?? throw new ArgumentNullException(nameof(ciphertextTextBox));
            this.messageToSignTextBox = messageToSignTextBox ?? throw new ArgumentNullException(nameof(messageToSignTextBox));
            this.signatureTextBox = signatureTextBox ?? throw new ArgumentNullException(nameof(signatureTextBox));
            this.decipheredTextBox = decipheredTextBox;
            this.logHandler = logHandler;
        }

        /// <summary>
        /// Attaches the three split ciphertext textboxes
        /// (EphemeralPublicKey / IV / Data). When set, Encrypt fans out the
        /// composite ciphertext into these three fields and Decrypt rebuilds
        /// the composite string from whichever fields are populated. Passing
        /// nulls is allowed and keeps the legacy single-textbox behaviour.
        /// </summary>
        public void AttachCiphertextPartViews(TextBox ephemeralPublicKey, TextBox iv, TextBox data)
        {
            this.ephemeralPublicKeyTextBox = ephemeralPublicKey;
            this.ivTextBox = iv;
            this.dataTextBox = data;
        }

        /// <summary>
        /// Splits the composite "EphemeralPublicKey:\u2026\nIV:\u2026\nData:\u2026"
        /// string produced by <see cref="ECCEncryptionService"/> into its three
        /// fields. Returns an empty value for any field that is missing so the
        /// caller can surface it as empty rather than guessing. No fallbacks.
        /// </summary>
        private static void ParseCompositeCiphertext(string composite, out string eph, out string iv, out string data)
        {
            eph = string.Empty; iv = string.Empty; data = string.Empty;
            if (string.IsNullOrEmpty(composite)) return;
            foreach (var rawLine in composite.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                int colon = rawLine.IndexOf(':');
                if (colon <= 0) continue;
                string key = rawLine.Substring(0, colon).Trim();
                string val = rawLine.Substring(colon + 1).Trim();
                if (key.Equals("EphemeralPublicKey", StringComparison.OrdinalIgnoreCase)) eph = val;
                else if (key.Equals("IV", StringComparison.OrdinalIgnoreCase)) iv = val;
                else if (key.Equals("Data", StringComparison.OrdinalIgnoreCase)) data = val;
            }
        }

        /// <summary>
        /// Attaches a pipeline. When set, encrypt / decrypt / sign / verify
        /// requests are routed through <see cref="EccPipeline.Dispatch"/> so
        /// the active <see cref="IEccScheme"/> is the one that runs. When
        /// null, behaviour falls back to direct calls on the crypto service
        /// (preserving the pre-pipeline UI flow).
        /// </summary>
        public void AttachPipeline(EccPipeline pipeline)
        {
            this.pipeline = pipeline;
        }

        /// <summary>
        /// Validates a pipeline-dispatched result and surfaces a UX-friendly
        /// message when the pipeline refused to execute. Returns true when
        /// the caller should continue using <paramref name="result"/>; false
        /// when the caller should bail out (the message has already been shown).
        /// </summary>
        private bool TryUsePipelineResult(EccOperationResult result, string operationLabel)
        {
            if (result == null)
            {
                Log($"{operationLabel}: pipeline returned no result.");
                return false;
            }
            if (!result.Success)
            {
                Log($"{operationLabel} refused by pipeline: {result.Notes ?? "operation refused"}");
                return false;
            }
            return true;
        }

        /// <summary>
        /// Handles encryption button click
        /// </summary>
        public void HandleEncryptClick()
        {
            try
            {
                if (!eccService.HasKeys())
                {
                    Log("Please generate ECC keys first.");
                    return;
                }

                string plaintext = plaintextTextBox.Text;
                if (string.IsNullOrEmpty(plaintext))
                {
                    Log("Please enter text to encrypt.");
                    return;
                }

                // Encrypt the plaintext using the ECC service
                string ciphertext;
                if (pipeline != null)
                {
                    var result = pipeline.Dispatch(new EccOperationRequest { Plaintext = plaintext });
                    if (!TryUsePipelineResult(result, "Encryption")) return;
                    ciphertext = result.Output;
                }
                else
                {
                    ciphertext = eccService.Encrypt(plaintext);
                }
                ciphertextTextBox.Text = ciphertext;

                // Fan out into the three split views so each component is
                // shown in its own textbox with its own label \u2014 per the
                // audit: never lump EphemeralPublicKey / IV / Data into one
                // confusing string.
                if (ephemeralPublicKeyTextBox != null || ivTextBox != null || dataTextBox != null)
                {
                    ParseCompositeCiphertext(ciphertext, out string eph, out string iv, out string data);
                    if (ephemeralPublicKeyTextBox != null) ephemeralPublicKeyTextBox.Text = eph;
                    if (ivTextBox != null) ivTextBox.Text = iv;
                    if (dataTextBox != null) dataTextBox.Text = data;
                }
            }
            catch (Exception ex)
            {
                Log($"Error during ECC encryption: {ex.Message}");
                Log($"Error during encryption: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles decryption button click
        /// </summary>
        public void HandleDecryptClick()
        {
            try
            {
                if (!eccService.HasKeys())
                {
                    Log("Please generate ECC keys first.");
                    return;
                }

                string ciphertext = ciphertextTextBox.Text;
                // Prefer the three split textboxes as the source of truth when
                // any of them contain data. We rebuild the composite wire
                // format from them so existing Decrypt code stays unchanged.
                string ephVal = ephemeralPublicKeyTextBox?.Text?.Trim() ?? string.Empty;
                string ivVal  = ivTextBox?.Text?.Trim() ?? string.Empty;
                string dataVal = dataTextBox?.Text?.Trim() ?? string.Empty;
                bool anySplit = ephVal.Length > 0 || ivVal.Length > 0 || dataVal.Length > 0;
                if (anySplit)
                {
                    if (ephVal.Length == 0 || ivVal.Length == 0 || dataVal.Length == 0)
                    {
                        Log("Incomplete ciphertext: Decrypt needs all three fields (EphemeralPublicKey, IV, Data).");
                        Log("  fix: fill the missing field(s), or paste the full wire-format string into the 'Raw ciphertext wire format' expander.");
                        return;
                    }
                    ciphertext = $"EphemeralPublicKey:{ephVal}\nIV:{ivVal}\nData:{dataVal}";
                    ciphertextTextBox.Text = ciphertext;
                }

                if (string.IsNullOrEmpty(ciphertext))
                {
                    Log("Please enter ciphertext to decrypt.");
                    return;
                }

                // Decrypt the ciphertext using the ECC service
                try
                {
                    string decryptedText;
                    if (pipeline != null)
                    {
                        var result = pipeline.Dispatch(new EccOperationRequest { Ciphertext = ciphertext });
                        if (!TryUsePipelineResult(result, "Decryption")) return;
                        decryptedText = result.Output;
                    }
                    else
                    {
                        decryptedText = eccService.Decrypt(ciphertext);
                    }

                    // Update the deciphered text box if it was provided via constructor
                    if (decipheredTextBox != null)
                    {
                        decipheredTextBox.Text = decryptedText;
                        Log("ECIES Decryption: Successfully decrypted text");
                    }
                    else
                    {
                        // Fall back to original behavior if no dedicated textbox was provided
                        plaintextTextBox.Text = decryptedText;
                        Log("ECIES Decryption: Successfully decrypted text (using original textbox)");
                    }
                }
                catch (CryptographicException)
                {
                    // Update the deciphered text box if found
                    if (decipheredTextBox != null)
                    {
                        decipheredTextBox.Text = "[Decryption failed - demonstrating UI flow only]";
                    }
                    else
                    {
                        // Fall back to original behavior
                        plaintextTextBox.Text = "[Decryption failed - demonstrating UI flow only]";
                    }

                    Log("ECIES Decryption: Failed to decrypt (this is expected in demo)");
                }
            }
            catch (Exception ex)
            {
                Log($"Error during ECC decryption: {ex.Message}");
                Log($"Error during decryption: {ex.Message}");
            }
        }



        /// <summary>
        /// Handles signing button click
        /// </summary>
        public void HandleSignClick()
        {
            try
            {
                if (!eccService.HasKeys())
                {
                    Log("Please generate ECC keys first.");
                    return;
                }

                string message = messageToSignTextBox.Text;
                if (string.IsNullOrEmpty(message))
                {
                    Log("Please enter a message to sign.");
                    return;
                }

                // Sign the message using the ECC service
                string signature;
                if (pipeline != null)
                {
                    // Sign / verify always run ECDSA — the encryption-scheme
                    // combo is irrelevant here.
                    var result = pipeline.DispatchByName("ECDSA",
                        new EccOperationRequest { Message = message });
                    if (!TryUsePipelineResult(result, "Signing")) return;
                    signature = result.Output;
                }
                else
                {
                    signature = eccService.SignMessage(message);
                }
                signatureTextBox.Text = signature;
            }
            catch (Exception ex)
            {
                Log($"Error signing message: {ex.Message}");
                Log($"Error signing message: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles verification button click
        /// </summary>
        public void HandleVerifyClick()
        {
            try
            {
                if (!eccService.HasKeys())
                {
                    Log("Please generate ECC keys first.");
                    return;
                }

                string message = messageToSignTextBox.Text;
                string signatureBase64 = signatureTextBox.Text;

                if (string.IsNullOrEmpty(message) || string.IsNullOrEmpty(signatureBase64))
                {
                    Log("Please enter a message and signature to verify.");
                    return;
                }

                // Verify the signature using the ECC service
                bool isValid;
                if (pipeline != null)
                {
                    var result = pipeline.DispatchByName("ECDSA", new EccOperationRequest
                    {
                        Message = message,
                        SignatureBase64 = signatureBase64
                    });
                    if (!TryUsePipelineResult(result, "Verification")) return;
                    if (!result.VerificationOutcome.HasValue)
                    {
                        Log("Active scheme is not a signature scheme; cannot verify.");
                        return;
                    }
                    isValid = result.VerificationOutcome.Value;
                }
                else
                {
                    isValid = eccService.VerifySignature(message, signatureBase64);
                }

                Log($"Signature verification result: {(isValid ? "Valid" : "Invalid")}");
            }
            catch (Exception ex)
            {
                Log($"Error verifying signature: {ex.Message}");
            }
        }

        /// <summary>
        /// Logs a message if a handler is provided
        /// </summary>
        private void Log(string message)
        {
            logHandler?.Invoke(message);
        }
    }
}