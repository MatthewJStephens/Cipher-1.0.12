using System;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;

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
        /// Handles encryption button click
        /// </summary>
        public void HandleEncryptClick()
        {
            try
            {
                if (!eccService.HasKeys())
                {
                    MessageBox.Show("Please generate ECC keys first.", "Keys Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string plaintext = plaintextTextBox.Text;
                if (string.IsNullOrEmpty(plaintext))
                {
                    MessageBox.Show("Please enter text to encrypt.", "Input Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Encrypt the plaintext using the ECC service
                string ciphertext = eccService.Encrypt(plaintext);
                ciphertextTextBox.Text = ciphertext;
            }
            catch (Exception ex)
            {
                Log($"Error during ECC encryption: {ex.Message}");
                MessageBox.Show($"Error during encryption: {ex.Message}", "Encryption Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
                    MessageBox.Show("Please generate ECC keys first.", "Keys Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string ciphertext = ciphertextTextBox.Text;
                if (string.IsNullOrEmpty(ciphertext))
                {
                    MessageBox.Show("Please enter ciphertext to decrypt.", "Input Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Decrypt the ciphertext using the ECC service
                try
                {
                    string decryptedText = eccService.Decrypt(ciphertext);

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
                MessageBox.Show($"Error during decryption: {ex.Message}", "Decryption Error",
                              MessageBoxButton.OK, MessageBoxImage.Error);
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
                    MessageBox.Show("Please generate ECC keys first.", "Keys Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string message = messageToSignTextBox.Text;
                if (string.IsNullOrEmpty(message))
                {
                    MessageBox.Show("Please enter a message to sign.", "Input Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Sign the message using the ECC service
                string signature = eccService.SignMessage(message);
                signatureTextBox.Text = signature;
            }
            catch (Exception ex)
            {
                Log($"Error signing message: {ex.Message}");
                MessageBox.Show($"Error signing message: {ex.Message}", "Signature Error", MessageBoxButton.OK, MessageBoxImage.Error);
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
                    MessageBox.Show("Please generate ECC keys first.", "Keys Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                string message = messageToSignTextBox.Text;
                string signatureBase64 = signatureTextBox.Text;

                if (string.IsNullOrEmpty(message) || string.IsNullOrEmpty(signatureBase64))
                {
                    MessageBox.Show("Please enter a message and signature to verify.", "Input Required",
                                  MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                // Verify the signature using the ECC service
                bool isValid = eccService.VerifySignature(message, signatureBase64);

                MessageBox.Show($"Signature verification result: {(isValid ? "Valid" : "Invalid")}",
                               "Verification Result",
                               MessageBoxButton.OK,
                               isValid ? MessageBoxImage.Information : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                Log($"Error verifying signature: {ex.Message}");
                MessageBox.Show($"Error verifying signature: {ex.Message}", "Verification Error",
                               MessageBoxButton.OK, MessageBoxImage.Error);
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