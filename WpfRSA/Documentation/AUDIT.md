# Cipher 1.0.11 -- Codebase Audit

**Date**: 2025
**Scope**: Full review of all source files in `WpfRSA` project
**Build Status**: Compiles successfully (zero errors)

---

## Summary

The application builds and runs, but contains 21 broken, disjointed, or
problematic pathways spanning five categories: dead/debug code, disconnected
UI wiring, inconsistent patterns, misleading behaviour, and architectural
coupling issues.

Severity key:
- **CRITICAL** -- Produces wrong results or crashes under specific conditions
- **HIGH** -- Broken pathway that silently fails or misleads the user
- **MEDIUM** -- Inconsistency, dead code, or fragile pattern that will cause
  problems during maintenance
- **LOW** -- Cosmetic or style issue

---

## Category 1: Dead Code and Debug Artifacts

### A1. Debug Message Left in Production Code [MEDIUM]

**File**: `ECCKeyManager.cs` line 149
**Issue**: `Log("WTF");` is called during every CNG key generation.
**Impact**: User sees "WTF" in the operation log during normal key generation.
**Fix**: Remove the line.

### A2. Dead Code Block in ECCKeyGenerationManager [MEDIUM]

**File**: `ECCKeyGenerationManager.cs` lines 121-130
```csharp
bool debug = true;
if(!debug)
{
    // Commented-out log lines that never execute
}
```
**Issue**: `debug` is always `true`, so the `if(!debug)` block never executes.
The commented-out code inside is also dead.
**Impact**: Code noise. Confusing intent -- was this meant to suppress logging
or enable it?
**Fix**: Remove the entire dead block.

### A3. Commented-Out Logging in RSACryptoService [LOW]

**File**: `RSACryptoService.cs` lines 437-438
```csharp
//Log($"Numeric value: {number}");
//Log($"Converted to ASCII text: \"{result}\"");
```
**Issue**: Commented-out log lines in `ConvertNumberToAscii`.
**Impact**: The ASCII conversion step produces no log output, unlike every
other operation in the service.
**Fix**: Uncomment or remove. If logging is desired (consistent with the rest
of the service), uncomment.

### A4. Commented-Out HexToBytes Method [LOW]

**File**: `ECCAddressFormatUtil.cs` lines 26-41
**Issue**: An entire previous version of `HexToBytes` is commented out above
the current implementation.
**Impact**: Code noise.
**Fix**: Remove the commented-out method.

### A5. GetCurveParameterExplanation is Dead Code [MEDIUM]

**File**: `EllipticCurveVisualizer.cs` lines 483-530
**Issue**: `GetCurveParameterExplanation()` is a complete method that is never
called from anywhere in the codebase. The same information is rendered inline
by `AddAllCurveText()`.
**Impact**: ~50 lines of unmaintained, unreachable code.
**Fix**: Remove the method, or wire it in if it was intended to replace inline
text generation.

---

## Category 2: Disconnected UI Wiring

### B1. TextBoxECCDeciphered Not Passed to ECCOperationsManager [HIGH]

**File**: `MainWindow.xaml` line 332, `ECCOperationsManager.cs` lines 93-102
**Issue**: `TextBoxECCDeciphered` is defined in XAML but never passed to
`ECCOperationsManager` via its constructor. Instead, the decrypt handler walks
`Application.Current.Windows` to find MainWindow, then calls `FindName()` to
locate the TextBox at runtime:
```csharp
foreach (Window window in Application.Current.Windows)
{
    if (window is MainWindow mainWindow)
    {
        decipheredTextBox = mainWindow.FindName("TextBoxECCDeciphered") as TextBox;
        break;
    }
}
```
**Impact**: Fragile runtime discovery. If the control is renamed, moved, or
if MainWindow isn't the active window, decryption silently falls back to
overwriting the plaintext TextBox. No compile-time safety.
**Fix**: Pass `TextBoxECCDeciphered` as a constructor parameter to
`ECCOperationsManager`, matching the pattern used for every other TextBox.

### B2. ComboBoxECCScheme Selection Has No Effect on Encryption [HIGH]

**File**: `MainWindow.xaml.cs` lines 423-491, `ECCOperationsManager.cs` line 63
**Issue**: The "Encryption Scheme" ComboBox (`ComboBoxECCScheme`) offers ECIES,
ECDH+AES, ECC ElGamal, Bitcoin, Ethereum, and Custom. The selection handler
logs help text and displays scheme descriptions. But the actual encrypt/decrypt
pathway always calls `eccService.Encrypt(plaintext)` which hardcodes ECIES.

The user selects "ECC ElGamal", reads the help text explaining ElGamal, clicks
Encrypt, and gets ECIES output. The scheme selection is purely cosmetic.

**Impact**: User-facing lie. The UI promises multiple encryption schemes but
only one works.
**Fix**: Either (a) implement the additional schemes, or (b) remove the
scheme selector and label the section "ECIES Encryption/Decryption" honestly,
or (c) disable the encrypt/decrypt buttons for unimplemented schemes with a
"Not yet implemented" message.

### B3. TextBoxWorking is Collapsed But Used as Log Buffer [MEDIUM]

**File**: `MainWindow.xaml` line 378
```xml
<TextBox x:Name="TextBoxWorking" Visibility="Collapsed" IsEnabled="False"/>
```
**Issue**: `TextBoxWorking` is hidden and disabled. It serves as an invisible
string buffer -- text is appended to it, then forwarded to `LogWindow`. The
comment says "Hidden TextBox to maintain compatibility with code."

Multiple services call `workingLog.ScrollToEnd()` and
`workingLog.CaretIndex = workingLog.Text.Length` on this collapsed control.
These are no-ops on a hidden TextBox but cost CPU cycles.

**Impact**: Architectural smell. A `TextBox` is being used as a `StringBuilder`.
The `AlgorithmEventHandler` clears it on tab switch, which clears the log
buffer but the user never sees the clear happen.
**Fix**: Replace with a `StringBuilder` or `ObservableCollection<string>` and
push to `LogWindow` directly. Alternatively, if the intent was to show an
inline log, make it visible.

### B4. LogWindow Directly Accesses MainWindow.TextBoxWorking [MEDIUM]

**File**: `LogWindow.xaml.cs` line 40
```csharp
if (Owner is MainWindow mainWindow && mainWindow.TextBoxWorking != null)
{
    mainWindow.TextBoxWorking.Clear();
}
```
**Issue**: `LogWindow` reaches into `MainWindow` to clear `TextBoxWorking`
directly. This couples LogWindow to MainWindow's internal XAML-generated field.
**Impact**: If `TextBoxWorking` is refactored to a `StringBuilder` (per B3),
this breaks. Violates encapsulation -- LogWindow should communicate via events
or callbacks, not by reaching into the parent's controls.
**Fix**: Add a callback or event from LogWindow to MainWindow for "log cleared."

---

## Category 3: Inconsistent Patterns

### C1. Three Independent Log Deduplication Mechanisms [MEDIUM]

The codebase implements log deduplication in three different, incompatible ways:

| Location | Mechanism |
|---|---|
| `MainWindow.xaml.cs` lines 113-127 | `HashSet<string>` with 1-minute time-based clear, cap at 100 |
| `ECCCryptoService.cs` lines 224-238 | Identical `HashSet<string>` pattern, independent instance |
| `ECCKeyGenerationManager.cs` lines 204-211 | `lastLogMessage` string -- only prevents consecutive duplicates |

**Impact**: Some duplicates are caught by one layer but not another. The
`ECCCryptoService` dedup and `MainWindow` dedup can interact to drop non-
duplicate messages that happen to appear within the same time window. The
deduplication behaviour is unpredictable.
**Fix**: Centralise deduplication in one place (the logging method or a shared
log service).

### C2. RSACryptoService Uses System.Random for Prime Generation [MEDIUM]

**File**: `RSACryptoService.cs` line 15
```csharp
private Random random = new Random();
```
**Issue**: `RSACryptoService` uses `System.Random` (not cryptographically
secure) for prime generation and coprime search. `ECCKeyManager` correctly uses
`RNGCryptoServiceProvider`.
**Impact**: For an educational cryptography tool, this is misleading. Primes
generated with `System.Random` are predictable. The inconsistency between RSA
(insecure random) and ECC (secure random) is confusing.
**Fix**: Replace with `RNGCryptoServiceProvider` or at minimum document that
the RSA implementation is for educational demonstration only.

### C3. Error Handling Inconsistency Between RSA and ECC Operations [LOW]

**Issue**: RSA operations (`RSAOperationsManager`) show errors via
`MessageBox.Show` with no logging. ECC operations (`ECCOperationsManager`) both
log errors AND show MessageBox dialogs. Some RSA operations log to the handler,
others do not.

| RSA Method | Logs? | MessageBox? |
|---|---|---|
| HandleGenerateRandomP | No | Yes |
| HandleCalculateModulus | No | Yes |
| HandleEncrypt | No | Yes |
| HandleDecrypt | Yes (if decryptedMTextBox exists) | Yes |

| ECC Method | Logs? | MessageBox? |
|---|---|---|
| HandleEncryptClick | Yes | Yes |
| HandleDecryptClick | Yes | Yes |
| HandleSignClick | Yes | Yes |

**Fix**: Make both sides consistent -- either always log + MessageBox, or
always log and let the user check the log.

---

## Category 4: Misleading Behaviour

### D1. secp256k1 Silently Uses P-256 for Key Generation [CRITICAL]

**File**: `ECCKeyManager.cs` lines 94-98
```csharp
case "secp256k1":
    curveAlgorithm = CngAlgorithm.ECDiffieHellmanP256;
    if (!skipLogging)
        Log("Note: Using P-256 implementation for secp256k1 key generation");
    break;
```
**Issue**: When the user selects secp256k1 (Bitcoin/Ethereum curve), the key
generation silently falls back to NIST P-256 because Windows CNG does not
support secp256k1. A log message mentions this, but:
- The UI still shows "secp256k1" as selected
- Bitcoin/Ethereum address formatting proceeds as if the keys are on secp256k1
- The generated addresses are cryptographically invalid

**Impact**: Every Bitcoin and Ethereum address generated by the application is
wrong. The user sees a Bitcoin address that looks valid but was derived from a
P-256 key, not a secp256k1 key. This is the most serious issue in the codebase.
**Fix**: Either (a) implement secp256k1 via BouncyCastle or manual point
arithmetic, or (b) disable Bitcoin/Ethereum address formatting when using CNG
and display a clear warning, or (c) remove secp256k1 from the curve list until
it can be properly supported.

### D2. Manual and Deterministic Key Generation Fall Back to CNG [HIGH]

**File**: `ECCKeyManager.cs` lines 165-212 and 221-266
**Issue**: Both `GenerateKeysUsingPointOperations` and
`GenerateKeysDeterministic` log educational steps about their respective
algorithms, then call `GenerateKeysUsingCNG(curveName, true)` as a fallback
with `skipLogging = true`. The user sees:
```
  1. Starting with base point G
  2. Generating random scalar d (private key)
  3. Computing Q = d x G using double-and-add algorithm
     Due to security considerations, using CNG for actual key calculation
```
The keys returned are CNG-generated and have no relationship to the educational
steps logged above.
**Impact**: The user believes they are seeing manual point operations or
deterministic derivation. They are not. The key generation method selector is
cosmetic -- all three methods produce CNG keys.
**Fix**: Either implement the actual algorithms or remove the method selector,
or label these as "educational walkthrough + CNG generation" honestly.

### D3. Ethereum Address Uses SHA-256 Instead of Keccak-256 [HIGH]

**File**: `ECCAddressFormatUtil.cs` line 104
```csharp
using (var sha3 = SHA256.Create()) // Note: Using SHA256 as replacement for Keccak256
```
**Issue**: Ethereum addresses require Keccak-256 hashing. The implementation
uses SHA-256 with a comment acknowledging the substitution.
**Impact**: All Ethereum addresses generated are invalid.
**Fix**: Use a Keccak-256 implementation (e.g., from BouncyCastle or a
standalone library), or disable Ethereum address generation with a note.

---

## Category 5: Robustness Issues

### E1. Unbounded Loop in GenerateRandomPrime [HIGH]

**File**: `RSACryptoService.cs` lines 42-45
```csharp
do
{
    candidate = random.Next(min, max + 1);
} while (!IsPrime(candidate));
```
**Issue**: No iteration limit. If the range [min, max] contains no primes
(e.g., min=max=4), or if the range is extremely sparse in primes, this loops
forever and freezes the UI.
**Impact**: UI hang with no recovery. Violates spec D2 (bounded loops).
**Fix**: Add a max-iteration guard. After N attempts, throw or return an error.

### E2. Log Event Chain Creates Duplicate Messages [MEDIUM]

**File**: `ECCCryptoService.cs` lines 36-39, `ECCEncryptionService.cs` lines
30-31, `ECCSignatureService.cs` lines 26
**Issue**: The event forwarding chain is:
```
ECCKeyManager.LogOperation
  -> subscribed by ECCEncryptionService (forwards to its own LogOperation)
  -> subscribed by ECCSignatureService (forwards to its own LogOperation)
  -> subscribed by ECCCryptoService (forwards to its own LogOperation)

ECCCryptoService ALSO subscribes directly to:
  -> ECCKeyManager.LogOperation
  -> ECCEncryptionService.LogOperation
  -> ECCSignatureService.LogOperation
```
When `ECCKeyManager` logs a message, it arrives at `ECCCryptoService` via two
paths: directly (keyManager -> ECCCryptoService) and indirectly (keyManager ->
ECCEncryptionService -> ECCCryptoService). The `isForwardingLog` flag in
`ECCEncryptionService` partially mitigates the indirect path, but the direct
subscription in `ECCCryptoService` still receives it.
**Impact**: Some key manager log messages appear twice in the UI log.
**Fix**: Remove the direct subscription in `ECCCryptoService` for sub-services
that already forward logs, OR have sub-services not forward and let
`ECCCryptoService` be the sole subscriber.

---

## Category 6: Version and Cosmetic Issues

### F1. Version String Mismatch in StatusBar [LOW]

**File**: `MainWindow.xaml` line 8 vs line 391
```xml
<!-- Title bar -->
Title="Public Key Cryptography Calculator 1.0.11"
<!-- Status bar -->
<TextBlock Text="Public Key Cryptography Calculator 1.0.10"/>
```
**Issue**: Title says 1.0.11, status bar says 1.0.10.
**Fix**: Update the status bar to 1.0.11.

### F2. ECCAddressFormatUtil Missing Namespace [LOW]

**File**: `ECCAddressFormatUtil.cs`
**Issue**: `AddressFormat` enum and `ECCAddressFormatUtil` class are in the
global namespace. Every other type in the project is in `namespace WpfRSA`.
**Impact**: Works (C# resolves global types), but inconsistent with the rest
of the codebase. Could cause naming conflicts if the project grows.
**Fix**: Wrap in `namespace WpfRSA { ... }`.

---

## Priority Matrix

| # | Issue | Severity | Effort | Fix Order |
|---|---|---|---|---|
| D1 | secp256k1 silently uses P-256 | CRITICAL | Medium | 1 |
| E1 | Unbounded loop in GenerateRandomPrime | HIGH | Low | 2 |
| B2 | Scheme selector has no effect | HIGH | Low-Med | 3 |
| D2 | Manual/Deterministic keygen is fake | HIGH | Low | 4 |
| D3 | Ethereum uses SHA-256 not Keccak | HIGH | Medium | 5 |
| B1 | TextBoxECCDeciphered not injected | HIGH | Low | 6 |
| A1 | "WTF" debug log message | MEDIUM | Trivial | 7 |
| A2 | Dead debug code block | MEDIUM | Trivial | 8 |
| C1 | Three log dedup mechanisms | MEDIUM | Low | 9 |
| E2 | Log event chain duplicates | MEDIUM | Low | 10 |
| B3 | Collapsed TextBox as log buffer | MEDIUM | Medium | 11 |
| B4 | LogWindow couples to MainWindow | MEDIUM | Low | 12 |
| A5 | Dead method in Visualizer | MEDIUM | Trivial | 13 |
| C2 | System.Random for RSA primes | MEDIUM | Low | 14 |
| F1 | Version mismatch in status bar | LOW | Trivial | 15 |
| F2 | Missing namespace | LOW | Trivial | 16 |
| C3 | Error handling inconsistency | LOW | Low | 17 |
| A3 | Commented-out logging | LOW | Trivial | 18 |
| A4 | Commented-out HexToBytes | LOW | Trivial | 19 |

---

## Recommended Fix Phases

### Phase 1: Immediate (Trivial/Low effort, removes misinformation)
- Fix F1 (version mismatch)
- Fix A1 (remove "WTF")
- Fix A2 (remove dead debug block)
- Fix A3, A4, A5 (remove dead code)
- Fix F2 (add namespace)
- Fix E1 (add iteration guard to prime generation loop)
- Fix B1 (pass TextBoxECCDeciphered via constructor)

### Phase 2: Honesty Pass (Make the UI match what the code actually does)
- Fix B2 (remove or disable unimplemented scheme options)
- Fix D2 (label manual/deterministic keygen honestly)
- Fix D1 (warn clearly about secp256k1 limitation or disable dependent features)
- Fix D3 (disable Ethereum address or add real Keccak)

### Phase 3: Architectural Cleanup
- Fix C1 (centralise log deduplication)
- Fix E2 (clean up log event chain)
- Fix B3 (replace collapsed TextBox with proper log model)
- Fix B4 (decouple LogWindow from MainWindow internals)
- Fix C2 (use secure random for RSA)
- Fix C3 (consistent error handling)
