using System;
using System.Collections.Generic;

namespace WpfRSA
{
    /// <summary>
    /// Provides help text and information about cryptographic algorithms
    /// </summary>
    public static class AlgorithmHelpProvider
    {
        /// <summary>
        /// Gets the help text for RSA encryption
        /// </summary>
        /// <returns>A string containing the RSA flow description</returns>
        public static string GetRSAHelpText()
        {
            return "RSA key exchange and usage flow:\n" +
                   "  1. Recipient generates two primes (p, q) and computes n = p * q.\n" +
                   "  2. Recipient selects public exponent e and computes private exponent d.\n" +
                   "  3. Recipient keeps p, q, d private. Recipient shares n and e with the sender.\n" +
                   "  4. Sender uses n and e to encrypt messages for the recipient.\n" +
                   "  5. Recipient uses d (and n) to decrypt received messages.\n" +
                   "  Public:    n (modulus), e (public exponent) [shared with sender]\n" +
                   "  Private:   p, q (primes), d (private exponent) [kept by recipient]";
        }

        /// <summary>
        /// Gets the help text for ECC key generation common to both algorithms
        /// </summary>
        /// <returns>A string containing the ECC key generation description</returns>
        public static string GetECCKeyGenerationHelpText()
        {
            return "ECC key generation (common to both ECIES and ECDSA):\n" +
                   "  1. Select curve parameters (a, b, p) and a base point G on the curve.\n" +
                   "  2. Generate a random integer d (private key).\n" +
                   "  3. Calculate public key point Q = d × G (scalar multiplication on the curve).\n" +
                   "  4. The private key d is kept secret while the public key Q and curve parameters are shared.\n";
        }

        /// <summary>
        /// Gets the help text for ECIES encryption flow
        /// </summary>
        /// <returns>A string containing the ECIES flow description</returns>
        public static string GetECIESHelpText()
        {
            return "ECIES encryption flow:\n" +
                   "  1. Sender generates an ephemeral key pair (k, R=k×G).\n" +
                   "  2. Sender derives a shared secret S = k × Q using recipient's public key Q.\n" +
                   "  3. Sender derives encryption key and IV from shared secret S.\n" +
                   "  4. Sender encrypts message using symmetric encryption (AES).\n" +
                   "  5. Sender transmits ephemeral public key R, IV, and ciphertext.\n" +
                   "  6. Recipient calculates same shared secret S = d × R using private key d.\n" +
                   "  7. Recipient derives the same encryption key and decrypts the message.\n" +
                   "  Public:    Recipient's public key Q (X,Y) [shared with sender]\n" +
                   "  Private:   Recipient's private key d [kept by recipient]";
        }

        /// <summary>
        /// Gets the help text for ECDSA signature flow
        /// </summary>
        /// <returns>A string containing the ECDSA flow description</returns>
        public static string GetECDSAHelpText()
        {
            return "ECDSA digital signature flow:\n" +
                   "  1. Signer computes hash H of the message to be signed.\n" +
                   "  2. Signer generates a random number k and computes point R = k×G.\n" +
                   "  3. Signer calculates signature value s = k⁻¹(H + d×R.x) mod n.\n" +
                   "  4. Signature (R.x, s) is sent with the message.\n" +
                   "  5. Verifier computes u₁ = H × s⁻¹ mod n and u₂ = R.x × s⁻¹ mod n.\n" +
                   "  6. Verifier calculates point P = u₁×G + u₂×Q.\n" +
                   "  7. Signature is valid if P.x equals R.x.\n" +
                   "  Public:    Signer's public key Q (X,Y) [used by verifier]\n" +
                   "  Private:   Signer's private key d [kept by signer]";
        }

        /// <summary>
        /// Gets the help text for ECDH+AES encryption scheme
        /// </summary>
        /// <returns>A string containing the ECDH+AES flow description</returns>
        public static string GetECDHAESHelpText()
        {
            return "ECDH+AES encryption flow:\n" +
                   "  1. Both parties have their own key pairs (dA, QA) and (dB, QB).\n" +
                   "  2. Party A calculates shared secret S = dA × QB.\n" +
                   "  3. Party B calculates the same shared secret S = dB × QA.\n" +
                   "  4. Both derive the same AES key from shared secret S using KDF.\n" +
                   "  5. Sender encrypts message with AES using the derived key.\n" +
                   "  6. Recipient decrypts message with AES using the same derived key.\n" +
                   "  7. Unlike ECIES, ECDH uses static key pairs rather than ephemeral ones.\n" +
                   "  Public:    Each party's public key Q (X,Y) [shared with the other party]\n" +
                   "  Private:   Each party's private key d [kept secret by each party]";
        }

        /// <summary>
        /// Gets the help text for ECC ElGamal encryption scheme
        /// </summary>
        /// <returns>A string containing the ECC ElGamal flow description</returns>
        public static string GetECCElGamalHelpText()
        {
            return "ECC ElGamal encryption flow:\n" +
                   "  1. Recipient has key pair (d, Q = d × G).\n" +
                   "  2. Message M is mapped to a point PM on the elliptic curve.\n" +
                   "  3. Sender generates random k and computes R = k × G.\n" +
                   "  4. Sender computes S = PM + k × Q.\n" +
                   "  5. Sender sends the ciphertext (R, S) to recipient.\n" +
                   "  6. Recipient computes PM = S - d × R.\n" +
                   "  7. Recipient maps point PM back to the original message M.\n" +
                   "  Public:    Recipient's public key Q (X,Y) [shared with sender]\n" +
                   "  Private:   Recipient's private key d [kept by recipient]\n" +
                   "  Note:      Mapping messages to curve points can be complex.";
        }

        /// <summary>
        /// Gets the help text for Bitcoin address generation and transactions
        /// </summary>
        /// <returns>A string containing Bitcoin cryptographic flow</returns>
        public static string GetBitcoinHelpText()
        {
            return "Bitcoin address generation and transaction flow:\n" +
                   "  1. Generate a random private key d (256-bit number).\n" +
                   "  2. Derive public key Q = d × G using secp256k1 curve.\n" +
                   "  3. Generate Bitcoin address by hashing the public key with SHA-256 and RIPEMD-160.\n" +
                   "  4. Add version byte and checksum, then Base58Check encode the result.\n" +
                   "  5. To spend bitcoins, create a transaction and sign it using ECDSA with private key d.\n" +
                   "  6. Transaction is validated by verifying ECDSA signature using the public key.\n" +
                   "  7. P2PKH addresses start with '1', P2SH with '3', and SegWit with 'bc1'.\n" +
                   "  Public:    Bitcoin address (derived from public key) [visible on blockchain]\n" +
                   "  Private:   Private key d [stored in wallet, never shared]";
        }

        /// <summary>
        /// Gets the help text for Ethereum address generation and transactions
        /// </summary>
        /// <returns>A string containing Ethereum cryptographic flow</returns>
        public static string GetEthereumHelpText()
        {
            return "Ethereum address generation and transaction flow:\n" +
                   "  1. Generate a random private key d (256-bit number).\n" +
                   "  2. Derive public key Q = d × G using secp256k1 curve.\n" +
                   "  3. Generate Ethereum address by taking the last 20 bytes of keccak-256 hash of public key.\n" +
                   "  4. Add '0x' prefix to the hexadecimal representation for standard format.\n" +
                   "  5. To interact with Ethereum, create a transaction and sign it using private key.\n" +
                   "  6. Transaction includes nonce, gas price, gas limit, recipient, value, and data.\n" +
                   "  7. Smart contracts are executed by the Ethereum Virtual Machine (EVM).\n" +
                   "  Public:    Ethereum address (0x...) [visible on blockchain]\n" +
                   "  Private:   Private key d [stored in wallet, never shared]";
        }

        /// <summary>
        /// Gets the help text for custom ECC schemes
        /// </summary>
        /// <returns>A string containing custom ECC scheme description</returns>
        public static string GetCustomECCHelpText()
        {
            return "Custom ECC scheme implementation guidelines:\n" +
                   "  1. Select appropriate elliptic curve (e.g., NIST P-256, Curve25519, secp256k1).\n" +
                   "  2. Implement secure key generation with proper randomness source.\n" +
                   "  3. Choose appropriate key derivation function (KDF) like HKDF.\n" +
                   "  4. Select a symmetric encryption algorithm (e.g., AES-GCM) for data protection.\n" +
                   "  5. Implement proper authentication of ciphertext (AEAD or separate MAC).\n" +
                   "  6. Consider side-channel attack mitigations for sensitive operations.\n" +
                   "  7. Follow industry standards (NIST, RFC) where possible.\n" +
                   "  Warning:   Custom cryptographic implementations may have security vulnerabilities.\n" +
                   "             Use standard libraries when possible for production systems.";
        }

        /// <summary>
        /// Gets help text for a specific scheme by name
        /// </summary>
        /// <param name="schemeName">The name of the cryptographic scheme</param>
        /// <returns>The help text for the specified scheme</returns>
        public static string GetHelpTextByScheme(string schemeName)
        {
            switch (schemeName)
            {
                case "RSA": return GetRSAHelpText();
                case "ECIES": return GetECIESHelpText();
                case "ECDSA": return GetECDSAHelpText();
                case "ECDH+AES": return GetECDHAESHelpText();
                case "ECC ElGamal": return GetECCElGamalHelpText();
                case "Bitcoin": return GetBitcoinHelpText();
                case "Ethereum": return GetEthereumHelpText();
                case "Custom": return GetCustomECCHelpText();
                case "ECC Key Generation": return GetECCKeyGenerationHelpText();
                default: return $"Help text not available for scheme: {schemeName}";
            }
        }
    }
}