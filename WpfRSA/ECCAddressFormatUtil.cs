using System;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;

namespace WpfRSA
{
    public enum AddressFormat
    {
        Bitcoin,
        BitcoinTestnet,
        Ethereum,
        BitcoinCompressed,
        BitcoinCash,
        Litecoin
    }

    public static class ECCAddressFormatUtil
    {
        // Constants for address formats
        private const byte BITCOIN_MAINNET_VERSION = 0x00;
        private const byte BITCOIN_TESTNET_VERSION = 0x6F;
        private const byte LITECOIN_MAINNET_VERSION = 0x30;
        private const byte BITCOIN_CASH_VERSION = 0x00;

        // Converts hex string to byte array with improved error handling



    private static byte[] HexToBytes(string hex)
    {
        if (string.IsNullOrEmpty(hex))
            throw new ArgumentException("Hex string cannot be null or empty");

        // Remove "0x" prefix if present
        if (hex.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            hex = hex.Substring(2);

        // Verify the string contains only valid hex characters
        foreach (char c in hex)
        {
            if (!((c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F')))
                throw new FormatException($"Invalid hex character '{c}' in string: {hex}");
        }

        // Ensure even number of hex characters
        if (hex.Length % 2 != 0)
            hex = "0" + hex;

        try
        {
            return Enumerable.Range(0, hex.Length / 2)
                .Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16))
                .ToArray();
        }
        catch (Exception ex)
        {
            throw new FormatException($"Failed to convert hex string: {hex}", ex);
        }
    }



    // Base58Check encoding (for Bitcoin-style addresses)
    private const string Base58Chars = "123456789ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnopqrstuvwxyz";
    private static string Base58CheckEncode(byte[] data)
    {
        BigInteger intData = new BigInteger(new byte[] { 0 }.Concat(data.Reverse()).ToArray());
        var result = new StringBuilder();
        while (intData > 0)
        {
            int remainder = (int)(intData % 58);
            intData /= 58;
            result.Insert(0, Base58Chars[remainder]);
        }
        // Add '1' for each leading 0 byte
        foreach (var b in data)
        {
            if (b == 0) result.Insert(0, '1');
            else break;
        }
        return result.ToString();
    }

    // Compute Ethereum address: Keccak-256 of the uncompressed public key (X||Y, no 0x04
    // prefix per Ethereum spec), take the last 20 bytes, then apply EIP-55 mixed-case
    // checksum encoding.
    //
    // This uses the in-house managed Keccak-256 implementation in WpfRSA.Crypto.Keccak256
    // (original Keccak with 0x01 padding, NOT FIPS-202 SHA3-256 with 0x06). The resulting
    // addresses are byte-for-byte identical to those produced by Ethereum tooling for the
    // same (X, Y) coordinates.
    //
    // Caveat that remains: this app's secp256k1 key generation falls back to NIST P-256
    // because Windows CNG does not expose secp256k1. So the *derivation algorithm* is real
    // Ethereum, but the *key material* is curve-substituted. That caveat is surfaced in the
    // ECC pipeline status panel — not silently glossed over.
    private static string GetEthereumAddress(byte[] publicKey)
    {
        byte[] hash = WpfRSA.Crypto.Keccak256.ComputeHash(publicKey);
        byte[] address = new byte[20];
        Buffer.BlockCopy(hash, hash.Length - 20, address, 0, 20);
        string lower = BitConverter.ToString(address).Replace("-", "").ToLowerInvariant();
        return "0x" + ApplyEip55Checksum(lower);
    }

    /// <summary>
    /// EIP-55 checksum encoding: hash the lowercase hex address (as ASCII) with Keccak-256;
    /// for each hex character that is a-f, uppercase it iff the corresponding nibble in the
    /// hash is &gt;= 8. Digits are left untouched. The result is a mixed-case address that
    /// every compliant Ethereum wallet/library recognises as valid.
    /// </summary>
    private static string ApplyEip55Checksum(string lowercaseHex)
    {
        if (string.IsNullOrEmpty(lowercaseHex))
            throw new ArgumentException("Address hex cannot be null or empty", nameof(lowercaseHex));

        byte[] hashOfHex = WpfRSA.Crypto.Keccak256.ComputeHash(Encoding.ASCII.GetBytes(lowercaseHex));
        var sb = new StringBuilder(lowercaseHex.Length);
        for (int i = 0; i < lowercaseHex.Length; i++)
        {
            char c = lowercaseHex[i];
            if (c >= '0' && c <= '9')
            {
                sb.Append(c);
                continue;
            }
            // Pull the i-th hex nibble from hashOfHex.
            int nibble = (hashOfHex[i / 2] >> ((1 - (i % 2)) * 4)) & 0xF;
            sb.Append(nibble >= 8 ? char.ToUpperInvariant(c) : c);
        }
        return sb.ToString();
    }

    // Format public key as specified address type
    public static string FormatPublicKeyToAddress(string publicKeyXHex, string publicKeyYHex, AddressFormat format)
    {
        try
        {
            // 1. Create proper public key format
            byte[] pubKeyX = HexToBytes(publicKeyXHex);
            byte[] pubKeyY = HexToBytes(publicKeyYHex);

            switch (format)
            {
                case AddressFormat.BitcoinCompressed:
                    return FormatBitcoinCompressedAddress(pubKeyX, pubKeyY);
                case AddressFormat.Ethereum:
                    return FormatEthereumAddress(pubKeyX, pubKeyY);
                case AddressFormat.BitcoinTestnet:
                    return FormatBitcoinStyleAddress(pubKeyX, pubKeyY, BITCOIN_TESTNET_VERSION);
                case AddressFormat.BitcoinCash:
                    return FormatBitcoinStyleAddress(pubKeyX, pubKeyY, BITCOIN_CASH_VERSION) + " (BCH)";
                case AddressFormat.Litecoin:
                    return FormatBitcoinStyleAddress(pubKeyX, pubKeyY, LITECOIN_MAINNET_VERSION);
                case AddressFormat.Bitcoin:
                default:
                    return FormatBitcoinStyleAddress(pubKeyX, pubKeyY, BITCOIN_MAINNET_VERSION);
            }
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    // Main function: formats public key as a Bitcoin address (legacy API for backward compatibility)
    public static string PublicKeyToBitcoinAddress(string publicKeyXHex, string publicKeyYHex)
    {
        byte[] pubKeyX = HexToBytes(publicKeyXHex);
        byte[] pubKeyY = HexToBytes(publicKeyYHex);
        return FormatBitcoinStyleAddress(pubKeyX, pubKeyY, BITCOIN_MAINNET_VERSION);
    }

    // Format Bitcoin-style address (mainnet, testnet, litecoin, etc.)
    private static string FormatBitcoinStyleAddress(byte[] pubKeyX, byte[] pubKeyY, byte versionByte)
    {
        // 1. Uncompressed public key: 0x04 + X + Y
        byte[] pubKey = new byte[1 + pubKeyX.Length + pubKeyY.Length];
        pubKey[0] = 0x04;
        Buffer.BlockCopy(pubKeyX, 0, pubKey, 1, pubKeyX.Length);
        Buffer.BlockCopy(pubKeyY, 0, pubKey, 1 + pubKeyX.Length, pubKeyY.Length);

        // 2. SHA-256
        byte[] sha256;
        using (var sha = SHA256.Create())
            sha256 = sha.ComputeHash(pubKey);

        // 3. RIPEMD-160
        byte[] ripemd160;
        using (var ripemd = RIPEMD160.Create())
            ripemd160 = ripemd.ComputeHash(sha256);

        // 4. Add version byte
        byte[] versionedPayload = new byte[1 + ripemd160.Length];
        versionedPayload[0] = versionByte;
        Buffer.BlockCopy(ripemd160, 0, versionedPayload, 1, ripemd160.Length);

        // 5. Double SHA-256 for checksum
        byte[] checksum;
        using (var sha = SHA256.Create())
        {
            checksum = sha.ComputeHash(sha.ComputeHash(versionedPayload));
        }

        // 6. Append first 4 bytes of checksum
        byte[] addressBytes = new byte[versionedPayload.Length + 4];
        Buffer.BlockCopy(versionedPayload, 0, addressBytes, 0, versionedPayload.Length);
        Buffer.BlockCopy(checksum, 0, addressBytes, versionedPayload.Length, 4);

        // 7. Base58Check encode
        return Base58CheckEncode(addressBytes);
    }

    // Format Bitcoin compressed address (uses compressed public key)
    private static string FormatBitcoinCompressedAddress(byte[] pubKeyX, byte[] pubKeyY)
    {
        // 1. Compressed public key: 0x02 or 0x03 + X (depending on Y being even/odd)
        byte[] lastByteY = pubKeyY.Length > 0 ? new byte[] { pubKeyY[pubKeyY.Length - 1] } : new byte[] { 0 };
        bool isYEven = (lastByteY[0] & 1) == 0;

        byte[] pubKey = new byte[1 + pubKeyX.Length];
        pubKey[0] = isYEven ? (byte)0x02 : (byte)0x03;
        Buffer.BlockCopy(pubKeyX, 0, pubKey, 1, pubKeyX.Length);

        // 2. SHA-256
        byte[] sha256;
        using (var sha = SHA256.Create())
            sha256 = sha.ComputeHash(pubKey);

        // 3. RIPEMD-160
        byte[] ripemd160;
        using (var ripemd = RIPEMD160.Create())
            ripemd160 = ripemd.ComputeHash(sha256);

        // 4. Add version byte (0x00 for mainnet)
        byte[] versionedPayload = new byte[1 + ripemd160.Length];
        versionedPayload[0] = BITCOIN_MAINNET_VERSION;
        Buffer.BlockCopy(ripemd160, 0, versionedPayload, 1, ripemd160.Length);

        // 5. Double SHA-256 for checksum
        byte[] checksum;
        using (var sha = SHA256.Create())
        {
            checksum = sha.ComputeHash(sha.ComputeHash(versionedPayload));
        }

        // 6. Append first 4 bytes of checksum
        byte[] addressBytes = new byte[versionedPayload.Length + 4];
        Buffer.BlockCopy(versionedPayload, 0, addressBytes, 0, versionedPayload.Length);
        Buffer.BlockCopy(checksum, 0, addressBytes, versionedPayload.Length, 4);

        // 7. Base58Check encode
        return Base58CheckEncode(addressBytes);
    }

    // Format Ethereum address
    private static string FormatEthereumAddress(byte[] pubKeyX, byte[] pubKeyY)
    {
        // 1. Uncompressed public key without prefix byte: X + Y
        byte[] pubKey = new byte[pubKeyX.Length + pubKeyY.Length];
        Buffer.BlockCopy(pubKeyX, 0, pubKey, 0, pubKeyX.Length);
        Buffer.BlockCopy(pubKeyY, 0, pubKey, pubKeyX.Length, pubKeyY.Length);

        return GetEthereumAddress(pubKey);
    }
}
}