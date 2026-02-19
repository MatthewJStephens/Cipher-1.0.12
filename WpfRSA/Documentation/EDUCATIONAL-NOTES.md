# Cipher 1.0.11 — Educational Cryptography Application

## Purpose

This application is a **learning tool for studying and developing cryptographic
methods**. It provides interactive, step-by-step walkthroughs of RSA and
Elliptic Curve Cryptography (ECC) algorithms so users can observe how keys are
generated, how messages are encrypted and decrypted, and how digital signatures
work.

Because the goal is education rather than production security, several
deliberate simplifications are present. Each is documented below so users
understand exactly where the implementation diverges from real-world practice.

---

## Known Educational Simplifications

### 1. RSA — System.Random for Prime Generation

`RSACryptoService` uses `System.Random` instead of a cryptographically secure
random number generator. This keeps the code short and easy to follow. The
primes produced are **not unpredictable** and must not be used for real
encryption.

**Where**: `RSACryptoService.cs`
**Production alternative**: `RNGCryptoServiceProvider` (see `ECCKeyManager` for
an example).

### 2. secp256k1 — P-256 Stand-In

Windows CNG does not support the secp256k1 curve (used by Bitcoin and
Ethereum). When the user selects secp256k1, the application uses NIST P-256 as
a stand-in and logs a clear notice. The key generation workflow and address
formatting steps are identical; only the underlying curve differs.

**Consequence**: Bitcoin and Ethereum addresses generated in this mode are
structurally correct demonstrations of the address format but are **not valid
on-chain addresses**.

**Where**: `ECCKeyManager.cs` (GenerateKeysUsingCNG, secp256k1 case)
**Production alternative**: BouncyCastle or a native secp256k1 library.

### 3. Ethereum Addresses — SHA-256 Instead of Keccak-256

Real Ethereum addresses are derived using Keccak-256. This application
substitutes SHA-256 to avoid an external dependency. The derivation workflow
(hash the public key, take the last 20 bytes, hex-encode with `0x` prefix) is
correct; only the hash function differs.

**Where**: `ECCAddressFormatUtil.cs` (GetEthereumAddress)
**Production alternative**: A Keccak-256 implementation from BouncyCastle or a
standalone package.

### 4. ECC Key Generation Methods — Educational Walkthroughs

The application offers three key generation methods:

| Method | What It Does |
|---|---|
| **Windows CNG (Random)** | Generates real keys via Windows CNG |
| **Manual Point Operations** | Logs the double-and-add algorithm steps, then uses CNG for actual key material |
| **Deterministic (HMAC)** | Logs HMAC-SHA256 derivation steps, then uses CNG for actual key material |

The Manual and Deterministic methods are **educational walkthroughs**: they
show the user what each algorithm *would* do, then delegate to CNG for the
actual cryptographic key. This is logged clearly in the operation log.

**Where**: `ECCKeyManager.cs` (GenerateKeysUsingPointOperations,
GenerateKeysDeterministic)

### 5. ECC Encryption Scheme Selector — ECIES Only

The Encryption Scheme dropdown offers ECIES, ECDH+AES, ECC ElGamal, and
Custom. Currently, **only ECIES is implemented** for encrypt/decrypt
operations. The other schemes are listed for educational reference — selecting
them displays explanatory help text describing how the scheme works, but the
actual encrypt/decrypt buttons always use ECIES.

**Where**: `MainWindow.xaml.cs` (ComboBoxECCScheme_SelectionChanged),
`ECCOperationsManager.cs`

---

## Architecture Overview

```
MainWindow.xaml.cs
 ├── RSAOperationsManager  → RSACryptoService
 ├── ECCParameterManager   → ECCCryptoService (facade)
 ├── ECCKeyGenerationManager → ECCCryptoService
 ├── ECCOperationsManager  → ECCCryptoService
 └── CurveVisualizationManager → ECCCryptoService
                                    ├── ECCKeyManager
                                    ├── ECCEncryptionService
                                    ├── ECCSignatureService
                                    └── ECCCurveService
```

- **Manager classes** handle UI interaction and delegate to services.
- **Service classes** contain the cryptographic logic.
- **Logging** flows from services via `LogOperation` events through
  `ECCCryptoService` (facade) to `MainWindow.AppendToWorking`, which
  deduplicates messages and forwards to `LogWindow`.

---

## Future Development Opportunities

1. **Implement secp256k1** via BouncyCastle for real Bitcoin/Ethereum key
   generation.
2. **Add Keccak-256** for correct Ethereum address derivation.
3. **Implement ECDH+AES and ECC ElGamal** encryption schemes to make the
   scheme selector fully functional.
4. **Complete Manual Point Operations** with real elliptic curve arithmetic
   (point addition, doubling, scalar multiplication).
5. **Implement Deterministic Key Derivation** that produces CNG-compatible
   keys from HMAC output.
6. **Replace System.Random** in RSA with `RNGCryptoServiceProvider` for a
   more realistic demonstration.
