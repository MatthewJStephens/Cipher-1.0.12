# Elliptic Curve Cryptography Tab — Audit & Improvement Plan

> Scope: the **Elliptic Curve Cryptography** tab in `MainWindow.xaml` and its
> supporting code (`ECCCryptoService`, `ECCCurveService`, `ECCKeyManager`,
> `ECCEncryptionService`, `ECCSignatureService`, `ECCAddressFormatUtil`,
> `ECCParameterManager`, `ECCKeyGenerationManager`, `ECCOperationsManager`,
> `CurveVisualizationManager`, `EllipticCurveParameters`, `StandardCurves`).
>
> Goal: turn the tab into a **generic, educational ECC workbench** where every
> section is meaningful for the chosen curve / scheme / address format, custom
> curves are first‑class, and nothing silently falls back to a different
> algorithm without the user being made aware.

---

## 1. Generic ECC flow the tab is trying to model

Any ECC workflow — regardless of scheme — can be decomposed into the same
five stages. The current UI is laid out roughly along these stages, but the
mapping is incomplete (see §3).

```
┌──────────────────────────┐
│ 1. Domain parameters     │   Curve E/Fp:  (a, b, p, G, n, h)
│    (the "curve")         │   + which curve family (short Weierstrass,
│                          │     Montgomery, Edwards, …)
└─────────────┬────────────┘
              │
              ▼
┌──────────────────────────┐
│ 2. Key generation        │   d ∈ [1, n−1]   (private scalar)
│                          │   Q = d·G        (public point)
│                          │   Method: CSPRNG | deterministic | manual
└─────────────┬────────────┘
              │
              ▼
┌──────────────────────────┐
│ 3. Encoding / address    │   Q → octet string (compressed / uncompressed)
│                          │   → hash chain → address (Base58Check, bech32,
│                          │     hex, EIP‑55, …)
└─────────────┬────────────┘
              │
              ▼
┌──────────────────────────┐
│ 4. Cryptographic op      │   (a) Encryption     : ECIES, ECDH+AES, ElGamal
│                          │   (b) Key agreement  : ECDH, X25519
│                          │   (c) Signature      : ECDSA, EdDSA, Schnorr
│                          │   (d) Visualization  : point add / double / k·G
└─────────────┬────────────┘
              │
              ▼
┌──────────────────────────┐
│ 5. Verification / output │   Decrypted text, signature valid?, derived
│                          │   shared secret, traced point sequence, etc.
└──────────────────────────┘
```

The **same parameters** drive every stage — but **which fields matter** and
**which are noise** depends on the choices the user makes at stages 1, 2, 3
and 4. The current UI shows *all* fields *all* the time, which is the root
cause of most of the issues below.

---

## 2. Field‑by‑field relevance matrix

Legend: ✅ relevant · ⚠️ partially / educationally relevant · ❌ irrelevant /
misleading · 🆕 should be exposed but currently isn't.

### 2.1 Curve choice (`ComboBoxCurveName`)

| Curve         | a,b,p editable? | Visualizable? | CNG support | secp256k1 addresses meaningful? | Notes |
|---------------|-----------------|---------------|-------------|---------------------------------|-------|
| NIST P‑256    | ❌ (read‑only conceptually) | ❌ (too large) | ✅ | ❌ | Real world default |
| NIST P‑384    | ❌ | ❌ | ✅ | ❌ | KDF auto‑switched to SHA‑384 |
| NIST P‑521    | ❌ | ❌ | ✅ | ❌ | KDF auto‑switched to SHA‑512 |
| secp256k1     | ❌ | ❌ | ❌ **(silently faked with P‑256)** | ✅ | See §3.2 |
| Basic Curve   | ⚠️ | ✅ | ❌ | ❌ | Toy curve y²=x³−3x+5 mod 97 |
| Custom Curve  | ✅ | ✅ (small p) | ❌ | ❌ | The whole point is editing |
| 🆕 Curve25519 / Ed25519 | — | — | ⚠️ Win10+ | — | Not in `StandardCurves` |
| 🆕 Brainpool P256r1 | — | — | ❌ | ❌ | Commented out — `b` overflows `double` |

### 2.2 ECC Key Generation group

| UI element | Always meaningful? | Comment |
|---|---|---|
| Curve Equation `TextBoxCurveEquation` | ✅ | Always relevant. |
| `a`, `b` | ⚠️ | Stored as `double`, so cannot represent real‑world `b` for secp256k1 / Brainpool / NIST without truncation. Read‑only (greyed background) for non‑custom curves but actually `IsReadOnly="False"` — editable text triggers a forced "Custom Curve" switch. |
| `p` | ⚠️ | Same `double`/BigInteger split: displayed as `≈2^N` for big curves so the user cannot read or edit the real value. |
| Generator G `(x, y)` | ⚠️ | Truncated for display (`6B17D1F2…7BF51F5`), not editable, and **ignored** when key generation falls through to CNG. |
| Order `n`, cofactor `h` | ⚠️ | Display only; not used in any code path that actually computes Q = d·G manually. |
| Key Generation Method (CNG / Manual / Deterministic) | ❌ misleading | Manual and Deterministic both walk through some logging then call `GenerateKeysUsingCNG(curveName, true)`. The result is identical to CNG. |
| Private Key `d` | ✅ | Shown as a SHA‑256 *hash* of a random blob, not as the actual scalar — fine for "don't expose key material" but bad for an *educational* tool where seeing `d` is the point. |
| Public Key X / Y | ⚠️ | X/Y shown are "first half / second half of the Base64 of `eccKeys.PublicKey.ToByteArray()`". That blob is a CNG `ECCPUBLICBLOB`, **not** the affine X‖Y of Q. So the values in the X/Y boxes are not the curve coordinates the user expects. |
| Address Format combo + button | ⚠️ | Bitcoin / Litecoin / BCH addresses only have meaning when keys live on **secp256k1**. With NIST P‑256 keys (which is what gets generated) the address is structurally valid but cryptographically meaningless. |

### 2.3 ECC Encryption / Decryption group

| UI element | Always meaningful? | Comment |
|---|---|---|
| Scheme combo: ECIES | ✅ | The only path that actually executes. |
| Scheme combo: ECDH+AES | ❌ | Selecting it only **prints help text**. Encrypt/Decrypt still calls ECIES. |
| Scheme combo: ECC ElGamal | ❌ | Same — purely informational. |
| Scheme combo: Bitcoin | ❌ | Bitcoin doesn't define an encryption scheme; including it here is conceptually wrong. |
| Scheme combo: Ethereum | ❌ | Same as above. |
| Scheme combo: Custom | ❌ | No UI to actually define the custom scheme. |
| Plaintext / Ciphertext / Deciphered | ✅ | But ciphertext format is ECIES‑specific (`EphemeralPublicKey:…\nIV:…\nData:…`). |
| Static "Note: ECIES…" `TextBlock` | ⚠️ | Doesn't update when scheme changes. |

### 2.4 ECDSA group

| UI element | Always meaningful? | Comment |
|---|---|---|
| Message to sign | ✅ | |
| Sign / Verify buttons | ✅ | Backed by `ECDsaCng` — works for the three NIST curves only. For secp256k1 / Basic / Custom curves it operates on the P‑256 *stand‑in* key, which is not what the labels claim. |
| Signature box | ⚠️ | Single base64 blob; (r, s) components are not separated, even though that is one of the most useful things to *see* in an educational tool. |
| 🆕 Hash algorithm | — | Not exposed; CNG picks based on curve. |
| 🆕 Deterministic `k` (RFC 6979) toggle | — | Not exposed. |
| 🆕 Per‑signature nonce display | — | Not exposed. |

### 2.5 Visualization (`Draw Curve` button)

* Driven by `CurveVisualizationManager` → `CurveVisualizationWindow`.
* Only meaningful for **Basic Curve** and **Custom Curve** (small `p`); for
  NIST/secp256k1 curves there is nothing useful to plot in 2D.
* The button is always enabled regardless of the selected curve.

---

## 3. Key issues

### 3.1 Silent algorithm substitution
* **secp256k1 → P‑256**: `ECCKeyManager.GenerateKeysUsingCNG` falls back to
  `CngAlgorithm.ECDiffieHellmanP256` for secp256k1. The log mentions this
  the *first* time, but the rest of the UI (signature, address derivation)
  keeps speaking as if real secp256k1 were used.
* **Manual / Deterministic key generation → CNG**: both methods do some
  logging, then unconditionally call `GenerateKeysUsingCNG`. The keys
  produced are not derived from the manual / deterministic walkthrough.
* **Ethereum address → SHA‑256 instead of Keccak‑256** (already commented
  in `ECCAddressFormatUtil`).

These are exactly the "fallback / guessing" patterns the project spec
forbids: every code path must be intentional and validated.

### 3.2 Public key X / Y are not curve coordinates
`ECCKeyManager.GenerateKeysUsingCNG` does:
```csharp
string publicKeyBase64 = Convert.ToBase64String(publicKeyBlob);
publicKeyX = publicKeyBase64.Substring(0, half);
publicKeyY = publicKeyBase64.Substring(half);
```
That is *not* `Qx` and `Qy`; it's a textual split of the CNG blob (which
itself starts with a magic header `ECK1`/`ECK3`/`ECK5`). For an educational
tab labelled "Public Key X" / "Public Key Y", this is misleading. The blob
should be parsed (last `2·byteLen` bytes split in half = `Qx ‖ Qy`) and
displayed in hex.

### 3.3 `double` for curve coefficients
`EllipticCurveParameters.A` and `.B` are `double`. As the commented‑out
Brainpool entry already notes, that loses precision for any real‑world
curve. The `b` shown for NIST P‑256 in code (`41058363725152142129…`) is
already truncated to `double` precision and **does not match** the actual
NIST `b`. This makes any *manual* point arithmetic on the displayed values
incorrect.

### 3.4 Custom curves are second‑class
* Only `a`, `b`, `p` are user‑editable. `Gx`, `Gy`, `n`, `h` are read‑only,
  so a user cannot define a true custom curve.
* No "Validate" button — validation is hidden inside `GenerateKeys`.
* No way to *load* / *save* a curve definition.
* No live computation of `#E(F_p)` / Hasse bounds for small curves.

### 3.5 Encryption scheme combo is decorative
Five of six options are no‑ops. This is the single biggest source of user
confusion — selecting "ECC ElGamal" and pressing Encrypt produces ECIES
output with no on‑screen indication.

### 3.6 ECDSA group is opaque
The single base64 signature hides everything that makes ECDSA interesting:
the per‑signature nonce `k`, the `(r, s)` pair, the hash, the verification
equation `u₁G + u₂Q ≟ R`. None of that is visualised or even logged.

### 3.7 Address format coupling
The address combo is only meaningful for secp256k1 keys, but is enabled for
every curve. `ButtonFormatAddress` warns in the log but still produces an
address, which makes the warning easy to miss.

### 3.8 Status / state is implicit
There is no on‑screen indicator of "keys generated for curve X using method
Y at time T". Users can change the curve after generating keys and the
old keys remain — encryption then mixes a P‑256 key with whatever curve is
currently displayed.

---

## 4. Recommended UI / UX improvements

### 4.1 Make sections context‑aware
Drive enable/disable + visibility from the selected curve and scheme.

| Selected curve | Hide / disable |
|---|---|
| NIST P‑256/384/521 | "Draw Curve" (or replace with "Show domain parameters" panel), edit‑boxes for a/b/p (replace with read‑only hex BigInteger view + "Copy"). |
| secp256k1 | Address format combo enabled; ECDSA group enabled with a banner *"using P‑256 stand‑in until BouncyCastle is wired in"*. |
| Basic / Custom | Enable Draw Curve, enable a/b/p/Gx/Gy/n/h editing, enable a "Count points" / "Validate" / "Find generator" mini‑toolbar. |

| Selected scheme | Visible inputs |
|---|---|
| ECIES   | plaintext, ciphertext, KDF info read‑out |
| ECDH+AES | local key, peer public key textbox 🆕, derived shared secret 🆕, then AES IV + ciphertext |
| ECC ElGamal | plaintext as a point/integer 🆕, random `k` 🆕, ciphertext as `(C₁, C₂)` 🆕 |
| ECDSA (move to its own scheme value) | message, hash algo combo 🆕, `k` (or "deterministic") 🆕, `(r, s)` 🆕 |
| Custom | scriptable / disabled with link to docs |

Implement with a single `ViewModel` per scheme + DataTemplate selector, so
the panels are *replaced*, not just relabelled.

### 4.2 Promote BigInteger throughout
1. Change `EllipticCurveParameters.A` / `.B` to `BigInteger`.
2. Add hex parse / display helpers (already partially in
   `ECCParameterManager.FormatHexString`).
3. Introduce a `BigIntegerHexTextBox` user control so all curve fields,
   `Gx`, `Gy`, `n`, and `d` use the same widget (with copy / paste of full
   hex, and a "show in decimal" toggle).
4. Re‑enable the Brainpool curve entry.

### 4.3 Honest key generation methods
* Implement real point arithmetic for `Basic Curve` / `Custom Curve` using
  `BigInteger` (point add, point double, double‑and‑add). With small `p`
  this is already fast enough and matches the educational intent.
* For NIST curves, keep CNG but **show the actual scalar `d`** (CNG won't
  export it for `ECDiffieHellmanCng`, so use `ECDsa.Create(ECCurve.…)` /
  `ExportParameters(true)` which *does* expose `D`, `Q.X`, `Q.Y`).
* Wire up BouncyCastle (already available on .NET Framework 4.7.2 via
  NuGet) for secp256k1 / Curve25519 / Ed25519 / Brainpool — and label the
  curve UI with a small "engine: BC" / "engine: CNG" tag so the user knows
  what is computing each result.
* If a real implementation is genuinely unavailable, **disable** the option
  with an explanatory tooltip — no silent fallback.

### 4.4 Show real public coordinates
Replace the current "split base64" hack with `ECParameters.Q.X` /
`ECParameters.Q.Y` in hex (zero‑padded to the curve's byte length). Add an
"Encoding" combo: `Uncompressed (04‖X‖Y)`, `Compressed (02/03‖X)`, `Raw X`,
which is exactly what the address derivation step needs anyway.

### 4.5 Make ECDSA transparent
* Split the signature box into `r`, `s`, and `k` (when known).
* Add a "Hash" read‑only field showing the digest the signer actually
  signed.
* Add a "Tamper" button that flips one bit of the message so the user can
  watch verification fail.
* Optional: show the verification equation `R = u₁G + u₂Q` evaluated.

### 4.6 First‑class custom curves
Add a `Custom Curve` group box (visible only when that curve is selected):
* Fields: `a`, `b`, `p`, `Gx`, `Gy`, `n`, `h`, all BigInteger.
* Buttons: **Validate**, **Count points** (small p), **Find any generator**,
  **Save**, **Load** (JSON: `{name,a,b,p,gx,gy,n,h}`), **Export to clipboard
  as SEC1/PEM**.
* Live error panel: discriminant, primality of `p` (Miller–Rabin), whether
  `(Gx, Gy)` is on the curve, whether `n·G = O`.
* Hasse bound display: `|#E − (p+1)| ≤ 2√p`.

### 4.7 State & safety
* Add a small banner above the encryption section showing
  *"Active key: curve = …, method = …, generated = …"*. Clear it whenever
  the curve changes; require regeneration.
* Disable Encrypt/Sign/FormatAddress when `HasKeys()` is false rather than
  popping a `MessageBox` after the click.
* Persist last used curve / scheme / address format in `Properties.Settings`.

### 4.8 Visualization upgrades (`CurveVisualizationWindow`)
* Step‑by‑step `k·G` animation with a slider for `k`.
* Show point addition geometrically (line through P, Q, third intersection,
  reflect over x‑axis).
* For prime field curves, add a "lattice mode" view (dots in the `p × p`
  grid) instead of only the real‑plane plot.
* Highlight `G`, `Q = d·G`, and `−Q` distinctly.
* Synchronise the visualizer with edits in the main tab (currently the
  window snapshots the curve at open time).

### 4.9 Logging improvements
* Tag every line with the stage it belongs to: `[CURVE]`, `[KEYGEN]`,
  `[ENC]`, `[SIG]`, `[ADDR]`, `[VIS]`.
* Move the per‑stage walkthrough out of the rolling log into collapsible
  expanders next to each section, so users can compare "what should have
  happened" with "what actually happened".

---

## 5. Suggested layout for a generic ECC tab

```
┌─ Elliptic Curve Cryptography ───────────────────────────────────────────┐
│                                                                         │
│  ┌─ Domain ────────────────────────────────────────────────────────┐    │
│  │ Curve family ▾  [Short Weierstrass | Montgomery | Edwards]      │    │
│  │ Curve         ▾  [P-256 | P-384 | P-521 | secp256k1 | …          │    │
│  │                   Brainpool P256r1 | Curve25519 | Ed25519 |      │    │
│  │                   Basic | Custom]                                │    │
│  │ Engine          : CNG | BouncyCastle | Managed (toy)             │    │
│  │ a, b, p, G, n, h  (BigInteger; editable iff Custom/Basic)        │    │
│  │ [Validate] [Count points] [Save] [Load] [Visualize ▸]            │    │
│  └─────────────────────────────────────────────────────────────────┘    │
│                                                                         │
│  ┌─ Key generation ────────────────────────────────────────────────┐    │
│  │ Method ▾  [CSPRNG | RFC 6979 deterministic | Manual k·G]        │    │
│  │ Seed (deterministic only) [____________________________]        │    │
│  │ d (private scalar) : 0x…                       [Show / Hide]    │    │
│  │ Q = d·G            : (Qx, Qy) hex, with encoding picker         │    │
│  │ Status: keys generated 2025-01-01 12:34 on P-256 via CNG        │    │
│  │ [Generate]   [Clear]                                            │    │
│  └─────────────────────────────────────────────────────────────────┘    │
│                                                                         │
│  ┌─ Address derivation (only for secp256k1) ──────────────────────┐     │
│  │ Format ▾   [Bitcoin | Bitcoin Compressed | Testnet | BCH       │     │
│  │             | Litecoin | Ethereum (Keccak-256)]                │     │
│  │ Pipeline preview:  Q → 04‖X‖Y → SHA-256 → RIPEMD-160 → …       │     │
│  │ Address:   1A1zP1eP…                                            │    │
│  └────────────────────────────────────────────────────────────────┘     │
│                                                                         │
│  ┌─ Operation ─────────────────────────────────────────────────────┐    │
│  │ Scheme ▾  [ECIES | ECDH | ECDH+AES-GCM | ECC ElGamal |          │    │
│  │             ECDSA | EdDSA | Schnorr]                             │    │
│  │ <DataTemplate per scheme: only the inputs that scheme needs>     │    │
│  └─────────────────────────────────────────────────────────────────┘    │
│                                                                         │
│  ┌─ Trace / verification ──────────────────────────────────────────┐    │
│  │ Step-by-step expander per stage; tamper buttons; copy buttons.  │    │
│  └─────────────────────────────────────────────────────────────────┘    │
│                                                                         │
└─────────────────────────────────────────────────────────────────────────┘
```

---

## 6. Concrete refactor checklist

Order is bottom‑up so each step compiles independently.

1. [x] Promote `EllipticCurveParameters.A` and `.B` to `BigInteger`.
2. [x] Fix NIST P‑256/P‑384/P‑521 `b` constants (use the real values via
       `BigInteger.Parse(…, NumberStyles.HexNumber)`).
3. [x] Re‑enable `Brainpool P256r1`, add `Curve25519`, `Ed25519`,
       `secp256r1` alias.
       - `EddsaScheme` now signs/verifies via `BouncyCastleEccEngine.SignEd25519` /
         `VerifyEd25519`, generating an in-session Ed25519 key on first use.
       - New `X25519Scheme` performs Diffie-Hellman via
         `BouncyCastleEccEngine.AgreeX25519`, synthesising a peer when the user
         leaves `PeerPublicKey` empty so the demo always derives a real shared secret.
4. [x] Replace the "base64 split" public‑key X/Y output with real `Qx`/`Qy`
       parsed from the CNG blob (or `ECParameters.Q`).
5. [x] Switch to `ECDsa.Create(ECCurve.NamedCurves.…)` so the **scalar `d`**
       can be displayed for educational use.
6. [x] Add BouncyCastle for `secp256k1`, `Curve25519`, `Ed25519`,
       Brainpool. Remove the silent P‑256 substitution.
7. [x] Implement real `Manual (Point Operations)` for `Basic`/`Custom`
       curves.
       - `WpfRSA\Ecc\ManagedEccMath.cs` is the single managed point-arithmetic
         substrate (AffinePoint, Add/Double/Multiply with `onStep` callback,
         RandomScalar, EnumerateSubgroup, ModInverse). It is reused by items
         7, 10 and 13 — adding a future managed-curve tab requires no extra
         math code.
       - `ECCKeyManager.GenerateKeysUsingPointOperations` now performs real
         left-to-right double-and-add, refuses non-toy curves with
         `NotSupportedException` (no fallback to CNG), logs the first 12
         bit-steps, and throws if `Q = d·G` collapses to infinity (signalling
         a bad generator/order pairing).
8. [x] Make `ComboBoxECCScheme` actually drive behaviour: separate
       `IEccScheme` implementations.
9. [x] Move ECDSA out of the encryption combo into its own scheme value
       and split the signature view into `r`, `s`, `k`, hash.
10. [x] Build a `CustomCurveEditor` user control with Validate / Count
        points / Save / Load.
        - Backend: `Ecc\CustomCurveValidator.cs` (Miller-Rabin primality,
          discriminant ≠ 0, generator-on-curve, Hasse bound, `n·G = O` check)
          and `Ecc\CustomCurveJson.cs` (`wpfrsa.curve/v1` schema, validates on
          import).
        - UI: opt-in `ExpanderCustomCurve` at the bottom of the ECC Key
          Generation groupbox exposes the seven inputs (name, a, b, p, Gx, Gy,
          n, h) plus Validate / Apply to ECC / Save JSON / Load JSON buttons.
          Validation runs the full checklist and shows an individual
          `[OK]/[X ]` line per check (no pass/fail summary hiding real errors).
          Apply pushes validated (a, b, p) through
          `ECCCryptoService.SetCustomCurveParameters` and switches the main
          curve dropdown to `Custom Curve`. An inline "?" help button explains
          every field and the educational-only caveat for toy curves.
11. [x] Replace Ethereum's SHA‑256 stand‑in with a real Keccak‑256.
12. [x] Add per‑stage status banner and disable downstream buttons until
        keys are generated for the *currently selected* curve.
13. [x] Sync `CurveVisualizationWindow` with live curve edits and add the
        animated `k·G` slider.
        - `SliderScalarK_ValueChanged` (in `CurveVisualizationWindow.xaml.cs`)
          calls `ManagedEccMath.Multiply` against the visualization field
          parameters using the same substrate as `ECCKeyManager`, so the slider
          exercises the production point-arithmetic path. The result is shown
          in `TextScalarPoint`, the first six bit-steps in `TextScalarSteps`,
          and a gold ring is drawn on the canvas at the resulting affine point.
        - `FindVisualizationGenerator` prefers the configured `Gx/Gy` if they
          fit the small visualization field, otherwise scans the field for the
          smallest valid `(x, y)`. Returns `Infinity` (and the handler refuses)
          when no affine point exists — no fallback / guessing.
        - `Redraw` re-applies the highlight after each canvas clear.
14. [x] Tag log lines and add per‑section trace expanders.
        - Substrate: `WpfRSA\Pipelines\IPipelineLogger.cs` defines the
          `[PIPELINE][STAGE][KIND]` tagged form. `DelegatePipelineLogger` forwards
          into `TextBoxWorking`; `NullPipelineLogger` is the safe default.
        - `EccPipeline` emits tagged `Domain`, `KeyGeneration`, `Operation` lines.
        - `ECCCryptoService.LogOperation` is now routed through the pipeline
          logger as `[ECC][Service]`, so every line emitted by the legacy
          ECC service is tagged automatically. RSA stays on its own untagged
          stream (separate pipeline).
        - Remaining (cosmetic): per-stage XAML expanders around `TextBoxWorking`
          to filter the rolling log by stage.

Each item is independently shippable and can be PR‑sized.
