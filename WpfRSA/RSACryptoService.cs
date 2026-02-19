using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace WpfRSA
{
    /// <summary>
    /// Provides RSA cryptographic operations including key generation, encryption, and decryption.
    /// EDUCATIONAL NOTE: This service uses System.Random for prime generation to keep the
    /// implementation simple and readable. For production cryptography, use RNGCryptoServiceProvider
    /// or a vetted library. See ECCKeyManager for a secure-random example.
    /// </summary>
    public class RSACryptoService
    {
        private Random random = new Random();

        // Event for logging operations
        public event EventHandler<string> LogOperation;

        /// <summary>
        /// Initializes a new instance of the RSACryptoService class.
        /// </summary>
        public RSACryptoService()
        {
        }

        #region Key Generation

        /// <summary>
        /// Generates a random prime number within the specified range.
        /// </summary>
        /// <param name="min">The minimum value (inclusive).</param>
        /// <param name="max">The maximum value (inclusive).</param>
        /// <returns>A random prime number.</returns>
        public int GenerateRandomPrime(int min, int max)
        {
            if (min < 2) min = 2; // Smallest prime is 2

            Log($"Searching for a prime between {min} and {max}...");

            const int maxAttempts = 10000;
            int candidate;
            int attempts = 0;
            do
            {
                if (++attempts > maxAttempts)
                    throw new InvalidOperationException(
                        $"Could not find a prime between {min} and {max} after {maxAttempts} attempts. Try a wider range.");
                candidate = random.Next(min, max + 1);
            } while (!IsPrime(candidate));

            return candidate;
        }

        /// <summary>
        /// Checks if a number is prime.
        /// </summary>
        /// <param name="number">The number to check.</param>
        /// <returns>True if the number is prime, false otherwise.</returns>
        public bool IsPrime(int number)
        {
            if (number < 2) return false;
            if (number == 2) return true;
            if (number % 2 == 0) return false;

            var boundary = (int)Math.Floor(Math.Sqrt(number));

            for (int i = 3; i <= boundary; i += 2)
            {
                if (number % i == 0)
                    return false;
            }

            return true;
        }

        /// <summary>
        /// Computes the modulus (n) from two prime numbers p and q.
        /// </summary>
        /// <param name="p">The first prime number.</param>
        /// <param name="q">The second prime number.</param>
        /// <returns>The modulus n = p * q.</returns>
        public BigInteger CalculateModulus(BigInteger p, BigInteger q)
        {
            BigInteger n = p * q;
            Log($"Calculated n = p × q: {p} × {q} = {n}");
            return n;
        }

        /// <summary>
        /// Finds a random public exponent (e) that is coprime to the Euler totient function of n.
        /// </summary>
        /// <param name="p">The first prime number.</param>
        /// <param name="q">The second prime number.</param>
        /// <returns>A suitable public exponent e.</returns>
        public BigInteger FindPublicExponent(BigInteger p, BigInteger q)
        {
            // Calculate φ(n) = (p-1)(q-1)
            BigInteger phi = (p - 1) * (q - 1);
            Log($"Calculated φ(n) = (p-1)(q-1) = ({p}-1)({q}-1) = {phi}");

            // Find a random suitable e (coprime to φ(n))
            BigInteger publicExponent = FindRandomCoprime(phi);
            Log($"Found random coprime e: {publicExponent} (gcd(e, φ(n)) = {GCD(publicExponent, phi)})");

            return publicExponent;
        }

        /// <summary>
        /// Finds a random number that is coprime to the given value n.
        /// </summary>
        /// <param name="n">The number to find a coprime for.</param>
        /// <returns>A number that is coprime to n.</returns>
        public BigInteger FindRandomCoprime(BigInteger n)
        {
            // Common public exponents used in practice (small Fermat numbers)
            BigInteger[] commonExponents = { 3, 5, 17, 257, 65537 };

            // Check if any common exponent is suitable
            foreach (var exp in commonExponents.OrderBy(x => random.Next()))
            {
                if (exp < n && GCD(exp, n) == 1)
                {
                    Log($"Found common exponent {exp} that is coprime to φ(n)");
                    return exp;
                }
            }

            // Boundaries for random search
            BigInteger lowerBound = 3;
            BigInteger upperBound = n.IsEven ? n - 2 : n - 1;  // Stay below φ(n)

            // Limit the upper bound to a reasonable size for better performance
            if (upperBound > 100000)
                upperBound = 100000;

            // Maximum attempts to find a coprime
            int maxAttempts = 100;
            int attempts = 0;

            Log($"Searching for a random coprime between {lowerBound} and {upperBound}");

            while (attempts++ < maxAttempts)
            {
                // Generate a random number within range using Int32 values
                int randomValue = random.Next(3, int.MaxValue);
                BigInteger candidate = new BigInteger(randomValue);

                // For larger values, we can add more randomness
                if (upperBound > int.MaxValue)
                {
                    candidate = (candidate * random.Next(1, int.MaxValue)) % upperBound;
                }
                else
                {
                    candidate = candidate % upperBound;
                }

                // Ensure it's at least lowerBound and odd
                if (candidate < lowerBound)
                    candidate = lowerBound;
                if (candidate.IsEven)
                    candidate++;

                // Check if coprime
                if (GCD(candidate, n) == 1)
                {
                    Log($"Found coprime after {attempts} attempts");
                    return candidate;
                }
            }

            // If random search fails, fall back to deterministic approach
            Log("Random search exhausted, falling back to deterministic approach");

            for (BigInteger candidate = lowerBound; candidate < upperBound; candidate += 2)
            {
                if (GCD(candidate, n) == 1)
                    return candidate;
            }

            throw new InvalidOperationException("Could not find a coprime for " + n);
        }

        /// <summary>
        /// Calculates the private exponent (d) given p, q, and e.
        /// </summary>
        /// <param name="p">The first prime number.</param>
        /// <param name="q">The second prime number.</param>
        /// <param name="e">The public exponent.</param>
        /// <returns>The private exponent d.</returns>
        public BigInteger CalculatePrivateExponent(BigInteger p, BigInteger q, BigInteger e)
        {
            // Calculate φ(n) = (p-1)(q-1)
            BigInteger phi = (p - 1) * (q - 1);

            // Calculate d as modular multiplicative inverse of e modulo phi
            BigInteger d = ModInverse(e, phi);

            Log($"Calculated d (modular multiplicative inverse of e modulo φ(n)): {d}");
            Log($"Verification: (e × d) mod φ(n) = ({e} × {d}) mod {phi} = {(e * d) % phi}");

            return d;
        }

        /// <summary>
        /// Regenerates RSA keys to accommodate a large message value.
        /// </summary>
        /// <param name="message">The message to encrypt.</param>
        /// <param name="minSize">Optional minimum prime size.</param>
        /// <param name="maxSize">Optional maximum prime size.</param>
        /// <returns>A tuple containing (p, q, n, e) values.</returns>
        public (int p, int q, BigInteger n, BigInteger e) GenerateKeysForLargeMessage(BigInteger message, int? minSize = null, int? maxSize = null)
        {
            try
            {
                Log($"Attempting to generate larger primes to fit message value: {message}");

                // Calculate minimum bit length needed for n
                int bitsNeeded = message.ToByteArray().Length * 8 + 16; // add 16 bits of padding
                int primeBitsNeeded = bitsNeeded / 2 + 1;

                // Estimate prime range based on bits needed
                long minSizeL = (long)Math.Max(10, Math.Pow(2, primeBitsNeeded - 1));
                long maxSizeL = long.MaxValue;

                // Use provided values if specified
                if (minSize.HasValue)
                    minSizeL = minSize.Value;
                if (maxSize.HasValue)
                    maxSizeL = maxSize.Value;

                // Ensure minSize is positive and not too small
                minSizeL = Math.Max(10, minSizeL);

                // Limit range for performance
                if (minSizeL > 100000)
                {
                    // For very large primes, limit the range for performance
                    // Make sure maxSize doesn't overflow
                    try
                    {
                        checked
                        {
                            maxSizeL = Math.Min(long.MaxValue / 2, minSizeL * 10);
                        }
                    }
                    catch (OverflowException)
                    {
                        maxSizeL = long.MaxValue / 2; // In case of overflow
                    }
                }

                // Convert to int safely if possible, otherwise limit to int.MaxValue
                int safeMinSize = (int)Math.Min(minSizeL, int.MaxValue);
                int safeMaxSize = (int)Math.Min(maxSizeL, int.MaxValue);

                Log($"Need primes approximately {primeBitsNeeded} bits in size ({safeMinSize} to {safeMaxSize})");

                // Generate new primes
                int newP = GenerateRandomPrime(safeMinSize, safeMaxSize);
                int newQ = GenerateRandomPrime(safeMinSize, safeMaxSize);

                Log($"Generated new prime p: {newP}");
                Log($"Generated new prime q: {newQ}");

                // Calculate n
                BigInteger newN = CalculateModulus(newP, newQ);

                // Calculate e
                BigInteger phi = (new BigInteger(newP) - 1) * (new BigInteger(newQ) - 1);
                BigInteger newE = FindRandomCoprime(phi);

                Log($"Recalculated φ(n) = (p-1)(q-1) = ({newP}-1)({newQ}-1) = {phi}");
                Log($"Found new coprime e: {newE} (gcd(e, φ(n)) = {GCD(newE, phi)})");

                // Verify if the new n is large enough
                if (message >= newN)
                {
                    Log($"ERROR: Even with larger primes, n = {newN} is still too small for message {message}");
                    throw new ArgumentException("Message is still too large for the generated keys. Try increasing the prime range.");
                }

                Log($"Success! New key parameters can encrypt the message value: {message}");
                return (newP, newQ, newN, newE);
            }
            catch (Exception ex)
            {
                Log($"ERROR generating keys: {ex.Message}");
                throw new Exception("Failed to generate larger keys", ex);
            }
        }

        #endregion

        #region Encryption and Decryption

        /// <summary>
        /// Encrypts a message using RSA.
        /// </summary>
        /// <param name="message">The message to encrypt.</param>
        /// <param name="e">The public exponent.</param>
        /// <param name="n">The modulus.</param>
        /// <returns>The encrypted ciphertext.</returns>
        public BigInteger Encrypt(BigInteger message, BigInteger e, BigInteger n)
        {
            if (message <= 0 || message >= n)
            {
                throw new ArgumentException($"Message value {message} must be between 1 and {n - 1}.");
            }

            BigInteger ciphertext = ModPow(message, e, n);

            Log($"Encryption:");
            Log($"m = {message}");
            Log($"c = m^e mod n = {message}^{e} mod {n} = {ciphertext}");

            return ciphertext;
        }

        /// <summary>
        /// Decrypts a ciphertext using RSA.
        /// </summary>
        /// <param name="ciphertext">The ciphertext to decrypt.</param>
        /// <param name="d">The private exponent.</param>
        /// <param name="n">The modulus.</param>
        /// <returns>The decrypted message.</returns>
        public BigInteger Decrypt(BigInteger ciphertext, BigInteger d, BigInteger n)
        {
            if (ciphertext <= 0 || ciphertext >= n)
            {
                throw new ArgumentException($"Ciphertext must be between 1 and {n - 1}");
            }

            BigInteger decryptedMessage = ModPow(ciphertext, d, n);

            Log($"Decryption:");
            Log($"c = {ciphertext}");
            Log($"m = c^d mod n = {ciphertext}^{d} mod {n} = {decryptedMessage}");

            return decryptedMessage;
        }

        /// <summary>
        /// Modular exponentiation: calculates (base^exponent) mod modulus efficiently.
        /// </summary>
        public BigInteger ModPow(BigInteger baseValue, BigInteger exponent, BigInteger modulus)
        {
            if (modulus == 1)
                return 0;

            // Ensure exponent is positive
            if (exponent < 0)
            {
                // For negative exponents, we need the modular multiplicative inverse
                baseValue = ModInverse(baseValue, modulus);
                exponent = -exponent;
            }

            // Handle the case where base is negative
            baseValue = baseValue % modulus;
            if (baseValue < 0)
                baseValue += modulus;

            // Efficient modular exponentiation using the square-and-multiply algorithm
            BigInteger result = 1;
            baseValue = baseValue % modulus;

            while (exponent > 0)
            {
                // If exponent is odd, multiply result with base
                if ((exponent & 1) == 1)
                {
                    result = (result * baseValue) % modulus;
                }

                // Square the base
                baseValue = (baseValue * baseValue) % modulus;

                // Divide exponent by 2
                exponent >>= 1;
            }

            return result;
        }

        #endregion

        #region Text Conversion

        /// <summary>
        /// Converts ASCII text to a numeric value for RSA encryption.
        /// </summary>
        /// <param name="text">The ASCII text to convert.</param>
        /// <returns>A BigInteger representation of the text.</returns>
        public BigInteger ConvertAsciiToNumber(string text)
        {
            byte[] bytes = Encoding.ASCII.GetBytes(text);

            // Convert the bytes to a single large integer
            // Each byte represents one ASCII character
            BigInteger result = 0;
            foreach (byte b in bytes)
            {
                // Shift left 8 bits (1 byte) and add the next byte
                result = (result << 8) + b;
            }

            Log($"ASCII Text: \"{text}\"");
            Log($"Converted to numeric value: {result}");

            return result;
        }

        /// <summary>
        /// Converts a numeric value to ASCII text.
        /// </summary>
        /// <param name="number">The numeric value to convert.</param>
        /// <returns>The ASCII text representation.</returns>
        public string ConvertNumberToAscii(BigInteger number)
        {
            // Convert the large integer back to bytes
            List<byte> bytes = new List<byte>();

            // If the number is 0, return an empty string
            if (number == 0)
            {
                return string.Empty;
            }

            while (number > 0)
            {
                byte b = (byte)(number & 0xFF);  // Get the last 8 bits
                bytes.Add(b);
                number >>= 8;  // Shift right 8 bits
            }

            // Reverse the bytes since we processed them in reverse order
            bytes.Reverse();

            string result = Encoding.ASCII.GetString(bytes.ToArray());
            Log($"Converted to ASCII text: \"{result}\"");

            return result;
        }

        #endregion

        #region Helper Methods

        /// <summary>
        /// Calculates the Greatest Common Divisor (GCD) of two numbers using the Euclidean algorithm.
        /// </summary>
        public BigInteger GCD(BigInteger a, BigInteger b)
        {
            while (b != 0)
            {
                BigInteger temp = b;
                b = a % b;
                a = temp;
            }
            return a;
        }

        /// <summary>
        /// Calculates the modular multiplicative inverse using the Extended Euclidean Algorithm.
        /// </summary>
        public BigInteger ModInverse(BigInteger a, BigInteger m)
        {
            BigInteger m0 = m;
            BigInteger y = 0, x = 1;

            if (m == 1)
                return 0;

            while (a > 1)
            {
                // q is quotient
                BigInteger q = a / m;
                BigInteger t = m;

                // m is remainder now, process same as Euclid's algo
                m = a % m;
                a = t;
                t = y;

                // Update y and x
                y = x - q * y;
                x = t;
            }

            // Make x positive
            if (x < 0)
                x += m0;

            return x;
        }

        /// <summary>
        /// Logs an operation if a handler is registered.
        /// </summary>
        private void Log(string message)
        {
            LogOperation?.Invoke(this, message);
        }

        #endregion
    }
}