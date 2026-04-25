using System;
using System.Windows;
using System.Windows.Controls;
using System.Numerics;

namespace WpfRSA
{
    /// <summary>
    /// Manages RSA cryptographic operations (key generation, encryption, decryption)
    /// </summary>
    public class RSAOperationsManager
    {
        private readonly RSACryptoService rsaService;
        private readonly TextBox minPrimeTextBox;
        private readonly TextBox maxPrimeTextBox;
        private readonly TextBox pTextBox;
        private readonly TextBox qTextBox;
        private readonly TextBox nTextBox;
        private readonly TextBox eTextBox;
        private readonly TextBox dTextBox;
        private readonly TextBox mTextBox;
        private readonly TextBox cTextBox;
        private readonly TextBox asciiInputTextBox;
        private readonly TextBox decryptedMTextBox;

        // Delegate for logging
        public delegate void LogMessageHandler(string message);
        private readonly LogMessageHandler logHandler;

        /// <summary>
        /// Initializes a new instance of RSAOperationsManager
        /// </summary>
        public RSAOperationsManager(
            RSACryptoService rsaService,
            TextBox minPrimeTextBox,
            TextBox maxPrimeTextBox,
            TextBox pTextBox,
            TextBox qTextBox,
            TextBox nTextBox,
            TextBox eTextBox,
            TextBox dTextBox,
            TextBox mTextBox,
            TextBox cTextBox,
            TextBox asciiInputTextBox,
            LogMessageHandler logHandler = null,
            TextBox decryptedMTextBox = null)
        {
            this.rsaService = rsaService ?? throw new ArgumentNullException(nameof(rsaService));
            this.minPrimeTextBox = minPrimeTextBox ?? throw new ArgumentNullException(nameof(minPrimeTextBox));
            this.maxPrimeTextBox = maxPrimeTextBox ?? throw new ArgumentNullException(nameof(maxPrimeTextBox));
            this.pTextBox = pTextBox ?? throw new ArgumentNullException(nameof(pTextBox));
            this.qTextBox = qTextBox ?? throw new ArgumentNullException(nameof(qTextBox));
            this.nTextBox = nTextBox ?? throw new ArgumentNullException(nameof(nTextBox));
            this.eTextBox = eTextBox ?? throw new ArgumentNullException(nameof(eTextBox));
            this.dTextBox = dTextBox ?? throw new ArgumentNullException(nameof(dTextBox));
            this.mTextBox = mTextBox ?? throw new ArgumentNullException(nameof(mTextBox));
            this.cTextBox = cTextBox ?? throw new ArgumentNullException(nameof(cTextBox));
            this.asciiInputTextBox = asciiInputTextBox ?? throw new ArgumentNullException(nameof(asciiInputTextBox));
            this.decryptedMTextBox = decryptedMTextBox; // This can be null for backward compatibility
            this.logHandler = logHandler;
        }

        /// <summary>
        /// Handles random prime P generation
        /// </summary>
        public void HandleGenerateRandomP()
        {
            try
            {
                int min = int.Parse(minPrimeTextBox.Text);
                int max = int.Parse(maxPrimeTextBox.Text);

                int prime = rsaService.GenerateRandomPrime(min, max);
                pTextBox.Text = prime.ToString();
            }
            catch (Exception ex)
            {
                Log($"Error generating prime P: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles random prime Q generation
        /// </summary>
        public void HandleGenerateRandomQ()
        {
            try
            {
                int min = int.Parse(minPrimeTextBox.Text);
                int max = int.Parse(maxPrimeTextBox.Text);

                int prime = rsaService.GenerateRandomPrime(min, max);
                qTextBox.Text = prime.ToString();
            }
            catch (Exception ex)
            {
                Log($"Error generating prime Q: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles modulus calculation
        /// </summary>
        public void HandleCalculateModulus()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pTextBox.Text) || string.IsNullOrWhiteSpace(qTextBox.Text))
                {
                    Log("Please generate values for p and q first.");
                    return;
                }

                BigInteger p = BigInteger.Parse(pTextBox.Text);
                BigInteger q = BigInteger.Parse(qTextBox.Text);
                BigInteger n = rsaService.CalculateModulus(p, q);

                nTextBox.Text = n.ToString();
            }
            catch (Exception ex)
            {
                Log($"Error calculating modulus: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles finding public exponent e
        /// </summary>
        public void HandleFindPublicExponent()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pTextBox.Text) || string.IsNullOrWhiteSpace(qTextBox.Text))
                {
                    Log("Please generate values for p and q first.");
                    return;
                }

                BigInteger p = BigInteger.Parse(pTextBox.Text);
                BigInteger q = BigInteger.Parse(qTextBox.Text);

                BigInteger publicExponent = rsaService.FindPublicExponent(p, q);
                eTextBox.Text = publicExponent.ToString();
            }
            catch (Exception ex)
            {
                Log($"Error finding public exponent: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles finding private exponent d
        /// </summary>
        public void HandleFindPrivateExponent()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pTextBox.Text) ||
                    string.IsNullOrWhiteSpace(qTextBox.Text) ||
                    string.IsNullOrWhiteSpace(eTextBox.Text))
                {
                    Log("Please generate values for p, q, and e first.");
                    return;
                }

                BigInteger p = BigInteger.Parse(pTextBox.Text);
                BigInteger q = BigInteger.Parse(qTextBox.Text);
                BigInteger publicExponent = BigInteger.Parse(eTextBox.Text);

                BigInteger d = rsaService.CalculatePrivateExponent(p, q, publicExponent);
                dTextBox.Text = d.ToString();
            }
            catch (Exception ex)
            {
                Log($"Error finding private exponent: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles RSA encryption
        /// </summary>
        public void HandleEncrypt()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(mTextBox.Text) ||
                    string.IsNullOrWhiteSpace(eTextBox.Text) ||
                    string.IsNullOrWhiteSpace(nTextBox.Text))
                {
                    Log("Please enter message (m), public exponent (e), and modulus (n) values.");
                    return;
                }

                BigInteger message = BigInteger.Parse(mTextBox.Text);
                BigInteger publicExponent = BigInteger.Parse(eTextBox.Text);
                BigInteger n = BigInteger.Parse(nTextBox.Text);

                // Check if message is within valid range
                if (message <= 0 || message >= n)
                {
                    if (HandleLargeMessage(message, n))
                    {
                        // Message was handled and keys regenerated
                        publicExponent = BigInteger.Parse(eTextBox.Text);
                        n = BigInteger.Parse(nTextBox.Text);
                    }
                    else
                    {
                        // User canceled or operation failed
                        return;
                    }
                }

                BigInteger ciphertext = rsaService.Encrypt(message, publicExponent, n);
                cTextBox.Text = ciphertext.ToString();

                // Clear the decrypted message box if it exists
                if (decryptedMTextBox != null)
                {
                    decryptedMTextBox.Text = string.Empty;
                }
            }
            catch (Exception ex)
            {
                Log($"Error encrypting message: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles RSA decryption
        /// </summary>
        public void HandleDecrypt()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(cTextBox.Text) ||
                    string.IsNullOrWhiteSpace(dTextBox.Text) ||
                    string.IsNullOrWhiteSpace(nTextBox.Text))
                {
                    Log("Please enter ciphertext (c), private exponent (d), and modulus (n) values.");
                    return;
                }

                BigInteger ciphertext = BigInteger.Parse(cTextBox.Text);
                BigInteger d = BigInteger.Parse(dTextBox.Text);
                BigInteger n = BigInteger.Parse(nTextBox.Text);

                BigInteger decryptedMessage = rsaService.Decrypt(ciphertext, d, n);

                // Display the decrypted message in the decrypted message text box
                if (decryptedMTextBox != null)
                {
                    decryptedMTextBox.Text = decryptedMessage.ToString();
                    Log($"Decryption successful: {ciphertext} → {decryptedMessage}");
                }
                else
                {
                    mTextBox.Text = decryptedMessage.ToString();
                    Log($"Decryption successful: {ciphertext} → {decryptedMessage} (using mTextBox)");
                }
            }
            catch (Exception ex)
            {
                Log($"Error decrypting message: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles ASCII to numeric conversion
        /// </summary>
        public void HandleConvertAsciiToNumeric()
        {
            try
            {
                if (string.IsNullOrEmpty(asciiInputTextBox.Text))
                {
                    Log("Please enter an ASCII text to convert.");
                    return;
                }

                string asciiText = asciiInputTextBox.Text;
                BigInteger numericValue = rsaService.ConvertAsciiToNumber(asciiText);

                mTextBox.Text = numericValue.ToString();
            }
            catch (Exception ex)
            {
                Log($"Error converting ASCII to integer: {ex.Message}");
            }
        }

        /// <summary>
        /// Handles numeric to ASCII conversion
        /// </summary>
        public void HandleConvertNumericToAscii()
        {
            try
            {
                // Check if we have a decrypted message available
                string sourceText = string.Empty;
                BigInteger numericValue;

                if (decryptedMTextBox != null && !string.IsNullOrWhiteSpace(decryptedMTextBox.Text))
                {
                    // Use decrypted message if it's available
                    sourceText = decryptedMTextBox.Text;
                    numericValue = BigInteger.Parse(sourceText);
                    Log($"Converting decrypted message to ASCII");
                    Log($"Numeric value from decryptedMTextBox: {numericValue}");
                }
                else if (!string.IsNullOrWhiteSpace(mTextBox.Text))
                {
                    // Fall back to regular message box
                    sourceText = mTextBox.Text;
                    numericValue = BigInteger.Parse(sourceText);
                    Log($"Converting message to ASCII");
                    Log($"Numeric value from mTextBox: {numericValue}");
                }
                else
                {
                    Log("Please enter or decrypt a numeric message to convert to ASCII.");
                    return;
                }

                string asciiText = rsaService.ConvertNumberToAscii(numericValue);
                Log($"Result after conversion: \"{asciiText}\"");

                asciiInputTextBox.Text = asciiText;
            }
            catch (Exception ex)
            {
                Log($"Error in HandleConvertNumericToAscii: {ex.Message}");
            }
        }


        /// <summary>
        /// Handles messages that are too large for the current key
        /// </summary>
        /// <returns>Always false. Auto-regenerating keys silently would violate
        /// spec M4 (validate, never fallback) — the user must explicitly request
        /// new larger primes via the Generate buttons.</returns>
        private bool HandleLargeMessage(BigInteger message, BigInteger n)
        {
            Log($"REFUSED: message value {message} exceeds modulus n = {n - 1}.");
            Log($"  fix: regenerate primes p,q so that n > {message}, then encrypt again.");
            return false;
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