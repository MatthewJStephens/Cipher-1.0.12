# Extensible Expansion Concepts

> **Audience.** Future maintainers and educators extending this app from
> "RSA + ECC demo" into a **comprehensive public-key cryptography
> workbench**.
>
> **Standing constraint.** Every addition must follow `MATTSTEPHENS-SPEC.md`:
> validation-first, no fallback / guessing patterns, every code path
> intentional. Educational stand-ins are allowed *only* if the UI tells the
> user honestly that they are stand-ins (the existing `EccPipeline` warning
> system is the template).
>
> **Status legend.**
> - ✅ already in app
> - 🟡 partially in app
> - 🔵 candidate, not yet in app
> - 🔴 candidate, gated on a non-trivial dependency or research effort
>
> **Date.** 2025-11. Companion to `AUDIT.md` and `ECC-TAB-AUDIT.md`. Where
> those files prescribe fixes for what exists, **this file proposes what to
> build next**.

---

## 1. Audit of the current public-key surface

| Family | Scheme | Status | Backend | Notes |
|---|---|---|---|---|
| Integer factorisation | RSA-OAEP / PKCS#1 v1.5 enc | ✅ | `RSACryptoServiceProvider` | Keysizes 512–4096 supported in UI |
| Integer factorisation | RSA-PSS / PKCS#1 v1.5 sig | 🟡 | CNG | Sign exists, PSS variant not exposed |
| Discrete log (mod p) | Diffie–Hellman | 🔴 | none | Conceptually adjacent — would showcase pre-EC public-key |
| Discrete log (mod p) | DSA | 🔴 | none | Mostly historical — useful as a comparison to ECDSA |
| ECC (Weierstrass) | ECDSA | ✅ | CNG (NIST), BouncyCastle (secp256k1) | RFC 6979 deterministic k via BC |
| ECC (Weierstrass) | ECDH | 🟡 | CNG | Used internally by ECIES; no standalone two-party UI |
| ECC (Weierstrass) | ECIES | ✅ | CNG (NIST only) | BC port not yet wired |
| ECC (Weierstrass) | EC ElGamal (textbook) | 🔵 | none | Educational classic — encrypts a *point* |
| ECC (Edwards) | Ed25519 / Ed448 | 🔴 | BC (available) | Listed in scheme combo, not wired |
| ECC (Edwards) | EdDSA-Hash (Ed25519ph) | 🔴 | BC | Variant for pre-hashed inputs |
| ECC (Montgomery) | X25519 / X448 | 🔴 | BC | Modern key exchange (TLS 1.3, Signal) |
| Pairing-based | BLS12-381 sig | 🔴 | BC (`Org.BouncyCastle.Crypto.Signers.BlsSigner` not present in 2.x — needs custom) | Used in Eth 2 / Filecoin |
| Pairing-based | Identity-Based Enc (IBE) | 🔴 | none | Boneh–Franklin — landmark scheme |
| Pairing-based | Boneh–Lynn–Shacham short sig | 🔴 | research | 48-byte sigs |
| Lattice-based (PQC) | Kyber / ML-KEM (FIPS 203) | 🔴 | BC has it | NIST PQC standard for KEM |
| Lattice-based (PQC) | Dilithium / ML-DSA (FIPS 204) | 🔴 | BC has it | NIST PQC standard for signatures |
| Lattice-based (PQC) | Falcon / FN-DSA (FIPS 206 draft) | 🔴 | BC has it | Compact lattice sigs |
| Hash-based (PQC) | SLH-DSA / SPHINCS+ (FIPS 205) | 🔴 | BC has it | Hash-only, conservative PQC |
| Code-based (PQC) | Classic McEliece | 🔴 | BC has it | Big keys, fast ops |
| Code-based (PQC) | HQC | 🔴 | research | NIST 4th-round alt KEM |
| Isogeny-based | SIKE / CSIDH | 🔴 | research | SIKE was broken in 2022 — keep as cautionary tale |
| Symbolic / KEM hybrids | X25519 + Kyber768 (hybrid TLS) | 🔴 | BC | Demonstrate transition strategy |

> The "🔴 BC has it" rows are the ones that move fastest now that
> `BouncyCastle.Cryptography 2.6.2` is referenced. Most need only a thin
> hex-in/hex-out wrapper analogous to `BouncyCastleEccEngine`.

---

## 2. Expansion themes

The expansion is organised into **eight themes**. Each theme is independent
and can be picked up without blocking the others.

### Theme A — Modern ECC families (Edwards & Montgomery)

**Why.** Real protocols (TLS 1.3, SSH, Signal, age, WireGuard, Ethereum
beacon chain) increasingly use Curve25519/Ed25519. The tab currently *names*
EdDSA in the scheme combo but reports `NotImplemented` — extending the BC
engine fills this in for free.

**Concrete deliverables.**
- `BouncyCastleEccEngine.GenerateEd25519KeyPair()`, `SignEd25519`, `VerifyEd25519`
  via `Org.BouncyCastle.Crypto.Parameters.Ed25519PrivateKeyParameters` and
  `Ed25519Signer`. (Same for Ed448.)
- `BouncyCastleEccEngine.GenerateX25519KeyPair()` + `DeriveSharedSecret` via
  `X25519Agreement`. Lets us build a **two-party ECDH demo** using the field
  reserved in the `EcdhAesScheme` capability (`PeerPublicKey`).
- `EdDSA` and `X25519` rows in `EccSchemeRegistry` go from `NotImplemented`
  to `Supported(BouncyCastle)` — the existing capability gating + warning
  system handles the rest.
- Visualizer: add an "Edwards / Montgomery" view that draws the *twisted
  Edwards* form (closed curve, no point at infinity to the eye) so users
  can see why the addition formulas differ from short-Weierstrass.

**Library.** `BouncyCastle.Cryptography 2.6.x` (already in csproj). No new
dependency.

### Theme B — Post-Quantum Cryptography (FIPS 203/204/205)

**Why.** PQC migration is the single biggest live story in applied
crypto. An educational app that showcases NIST's standards — side-by-side
with their classical counterparts — is uniquely valuable.

**Concrete deliverables.**
- New tab **"Post-Quantum"** with three sub-tabs: KEM, Signatures, Hybrid.
- **KEM (ML-KEM-512/768/1024).** `Org.BouncyCastle.Pqc.Crypto.Crystals.Kyber.*`
  (still under `Pqc.Crypto`). UI pattern: Generate keypair → Encapsulate →
  Decapsulate, showing all three artefacts in hex. A toggle compares ciphertext
  size against RSA-OAEP and X25519.
- **Signatures (ML-DSA-44/65/87, SLH-DSA, Falcon).** Same Sign/Verify panel
  as ECDSA, with a column for **public-key size, signature size, sign time,
  verify time** so users can see the trade space without leaving the screen.
- **Hybrid mode.** The TLS 1.3 transition pattern: derive shared secret as
  `KDF(X25519_secret ‖ Kyber_secret)`. Concrete, current, easy to motivate.
- Honest warnings: Falcon's floating-point sampling is implementation-sensitive
  — surface that as an `EducationalStandIn` warning if the BC implementation
  is constant-time-questionable on the user's runtime.

**Library.** `BouncyCastle.Cryptography 2.6.x` ships PQC. No new dependency.

### Theme C — Pairing-based crypto & threshold signatures

**Why.** BLS aggregate signatures back proof-of-stake Ethereum. Threshold
schemes are the foundation of MPC wallets. Both are *visually* compelling:
"50 signers produce 1 signature".

**Concrete deliverables.**
- BLS12-381: `MclDotNet` (managed bindings to `mcl`) **or** custom
  implementation atop BC's `Fp12` / pairing primitives. The latter is more
  educational — show the embedding degree, the Tate vs Weil pairings,
  optimal Ate. (Research effort: meaningful.)
- **Aggregate-sig demo.** Three users sign three different messages, the
  app aggregates into one 96-byte signature, batch-verifies. This single
  demo justifies the whole theme.
- **Threshold ECDSA (GG18 / GG20 / FROST-style).** Round-by-round visualiser
  showing how a private key is *never reconstructed* during signing. The
  app doesn't need to be production-grade — the diagram is the point.

**Library.** `MclDotNet` (NuGet, MIT) for pairings; BC for threshold
arithmetic; possibly `chia-blockchain.bls-signatures` C# port for BLS.

### Theme D — Identity-Based & Attribute-Based Encryption

**Why.** IBE and ABE are *conceptually* different — public keys are
arbitrary strings (an email, a role, a policy expression). Showing this is
a major teaching moment that no other open-source workbench does well.

**Concrete deliverables.**
- Boneh–Franklin IBE: master key gen, extract user key from `"alice@x.com"`,
  encrypt to that string, decrypt with the extracted key. Built atop the
  pairing layer from Theme C.
- Ciphertext-Policy ABE: encrypt to a Boolean predicate
  `("Engineering" AND "Senior") OR "Admin"`, decrypt only if attributes match.
- "Try to break it" mode: change one attribute, watch decryption fail in
  real-time. Cements the concept better than any textbook proof.

**Library.** `Charm-Crypto` is Python; for .NET we'd ride BC's pairing
primitives directly. Larger build effort.

### Theme E — Zero-Knowledge Proofs

**Why.** ZK is the single trendiest area in cryptography (zk-rollups,
identity, voting). An *educational* ZK pane that walks users through a
real proof — not just "trust me, the prover knows the secret" — is
extraordinary value.

**Concrete deliverables.**
- **Schnorr identification protocol.** Three rounds, animated. Click "Prover
  step", "Verifier challenge", "Prover response". Use the existing visualizer
  to show *commitments as curve points*.
- **Schnorr → Fiat–Shamir.** Same protocol, made non-interactive by hashing
  the transcript. Same UI, with a checkbox that switches between the two and
  shows where the hash is inserted.
- **Pedersen commitments + range proofs.** Build to a tiny **bulletproof**
  for `0 ≤ x < 2^8`. Show the inner-product argument step-by-step.
- **zk-SNARK lite.** Implement Groth16 over BLS12-381 *for a single fixed
  circuit* (e.g. "prove I know a hash preimage"). Don't try to be a circuit
  compiler — pick one circuit and trace every step.

**Library.** `BouncyCastle.Cryptography` for hashes + BigInts; `MclDotNet`
or the pairing layer from Theme C for Groth16.

### Theme F — Multi-party computation primitives

**Why.** Continues theme C's "no single party holds the secret" story.

**Concrete deliverables.**
- **Shamir's Secret Sharing.** Already a classic teaching tool. Slider for
  `(t, n)`, watch shares regenerate, drop a share, show that `t-1` doesn't
  reconstruct.
- **VSS (Verifiable SSS, Feldman/Pedersen).** Adds a commitment so dealers
  can be caught cheating.
- **Oblivious Transfer (1-out-of-2 OT).** Build the simplest BB / NP05
  protocol; explain why it's the foundation of all MPC.
- **Garbled circuits, baby example.** AND-gate of two bits, fully visualised.

**Library.** Pure managed code over BC primitives. No new dependency.

### Theme G — Symmetric building blocks (so the pipelines are honest end-to-end)

**Why.** Every PKC scheme uses symmetric primitives somewhere (KDF, AEAD).
The current ECIES flow uses AES-CBC; modern hybrids want AEAD.

**Concrete deliverables.**
- AES-GCM, ChaCha20-Poly1305, AES-GCM-SIV — all available in BC.
- HKDF (RFC 5869) extraction/expansion with the salt and info fields shown.
- **KDF visualiser**: "Here is the IKM, here is the salt, here is `info`,
  here is the OKM". Same pattern as the ECDSA detail panel.
- Replace ECIES's hand-rolled HMAC-SHA256 KDF + AES-CBC with HKDF-SHA-256 +
  AES-GCM (keeping the legacy version selectable for comparison).

**Library.** BC. No new dependency.

### Theme H — Forensics, attack & misuse demos

**Why.** What separates educational from *deeply* educational is showing
how things fail. The existing **"Tamper r" button** is the template.

**Concrete deliverables.**
- **Reused-nonce ECDSA recovery.** Two ECDSA signatures with the same `k`
  → recover `d`. Demo it on toy keys, then show why RFC 6979 prevents it.
- **Bleichenbacher PKCS#1 v1.5 oracle (RSA).** Sign error messages used as
  an oracle, recover plaintext over thousands of queries, animated counter.
- **Common-modulus RSA attack.** Two users share `n`, different `e`,
  attacker recovers plaintext via extended Euclidean.
- **Small-`e` Håstad broadcast.** Same plaintext sent to three parties with
  `e=3` → recover via CRT + cube root.
- **Twist attack on weak ECC.** Show a curve whose twist has small subgroups,
  attempt scalar leakage via invalid-curve points.
- **Side-channel timing visualisation.** Add a deliberate non-constant-time
  scalar-mult and chart the timing distribution per scalar bit. (Don't ship
  this as a real implementation — gate behind a "vulnerable mode" toggle.)

**Library.** Pure managed code. The whole point is that the attacks are
educational.

---

## 3. Architecture extensions

The existing pipeline + scheme registry already supports most of this — the
required changes are additive.

### 3.1 Generalise `EccPipeline` → `CryptoPipeline`

The 5-stage flow (Domain → KeyGen → Encoding → Operation → Verification) is
not specific to ECC. RSA fits. Lattice schemes fit. Pairing schemes fit. The
right move is:

- Rename the *concept* to `CryptoPipeline<TParameters>` with subclasses
  `EccPipeline`, `RsaPipeline`, `PqcKemPipeline`, `PqcSigPipeline`,
  `PairingPipeline`. Each owns its own parameter type.
- Promote `IEccScheme` → `ICryptoScheme` with the same shape but generic
  in `TParameters`.
- Move `EccCapability`, `EccPipelineWarning`, `EccPipelineStage` to a
  shared `Crypto.Pipelines` namespace. (Stage names are domain-agnostic.)

### 3.2 Engine registry

Today the engine is hard-coded inside `EccPipeline.GetEngineForCurve`.
Replace with an `IEngineRegistry` lookup keyed by `(family, parameter-set)`:

```text
("EC.Weierstrass", "secp256k1") → BouncyCastleEcc
("EC.Edwards",    "Ed25519")    → BouncyCastleEdwards
("PQC.Lattice",   "ML-KEM-768") → BouncyCastlePqc
("Pairing",       "BLS12-381")  → MclEngine
```

Each engine declares which schemes it can run; the pipeline composes the
set across engines so the user sees *every* scheme that *some* engine can
execute on the chosen parameter set.

### 3.3 Field descriptors drive the UI

`EccFieldDescriptor` already declares scheme inputs/outputs. The MainWindow
should *render* fields from this descriptor list rather than baking them
into XAML — that way adding a new scheme automatically gains its UI.

Promote to `CryptoFieldDescriptor` with extra hints:
- `Kind` ∈ `{Bytes, Hex, Base64, Utf8, Integer, CurvePoint, Scalar, Policy}`.
- `MaxBytes` for size-preview in the PQC table.
- `SizeAxis` ∈ `{None, BitsPerSecurityLevel, ConstantTime, Memory}` so the
  PQC comparison table knows what to chart.

### 3.4 Tagged structured logging

`AppendToWorking` is a free-text sink. Replace with `IPipelineLogger.Emit(stage, kind, payload)`:

- `stage` from `CryptoPipelineStage`.
- `kind` ∈ `{Info, Warning, Error, KeyMaterial, Diagram}`.
- `payload` may be a string or a structured dictionary that the log window
  can render as a collapsible JSON node.

Logs become filterable per stage — addresses item 14 of the ECC audit.

### 3.5 Side-by-side comparison harness

A `CompareSchemesWindow` that takes a list of schemes and runs them against
the same input over `N` iterations, charting:

- key-gen time, sign time, verify time, encrypt/decrypt time
- public-key size, ciphertext/signature size
- security level (claimed)

`BenchmarkDotNet` handles the timing rigorously without us writing a
stopwatch loop.

### 3.6 Persistent test vectors

Each scheme should ship with **NIST/RFC test vectors** under
`Documentation/TestVectors/<scheme>.json` and a one-button "Run vectors"
flow that asserts every implementation against them. This is the cheap
defence against silent breakage when libraries are upgraded.

---

## 4. Library survey

Versions current as of 2025-11. All ship for `net472` unless noted.

### 4.1 Already in the project

| Library | Version | Used for |
|---|---|---|
| `BouncyCastle.Cryptography` | 2.6.2 | secp256k1 ECDSA, future Ed25519/X25519/PQC |

### 4.2 Recommended additions (small, high-value)

| Library | License | Net472 | What it unlocks | Theme |
|---|---|---|---|---|
| `MclDotNet` *or* hand-rolled BC pairings | MIT | yes (managed) | BLS12-381, IBE, BLS sigs, ZK | C, D, E |
| `OxyPlot.Wpf` | MIT | yes | Comparison charts (sizes, timings, KDF distributions) | A, B, F |
| `BenchmarkDotNet` | MIT | yes | Side-by-side scheme benchmarking | 3.5 |
| `xunit` + `xunit.runner.visualstudio` | Apache | yes | Test-vector harness | 3.6 |
| `FluentAssertions` | Apache | yes | Readable test failures | 3.6 |
| `MaterialDesignThemes` | MIT | yes | Modern WPF surface for the new tabs without rewriting XAML | UX |
| `System.Text.Json` (via `System.Text.Json` 8 NuGet) | MIT | yes (with package) | JSON test-vector loading, key import/export | 3.6 |
| `Markdig.Wpf` | BSD | yes | Render the audit MDs *inside* the app as a "Why?" pane next to each scheme | UX |

### 4.3 Specialty / theme-specific

| Library | License | Theme | Notes |
|---|---|---|---|
| `Nethereum` | MIT | Forensics (Ethereum interop) | Real Ethereum address verification, mainnet RPC for "is this address real?" |
| `NBitcoin` | MIT | Forensics (Bitcoin interop) | Real Base58Check / bech32, BIP-32/39/44 HD wallet demos |
| `libsodium-net` (`Sodium.Core`) | MIT | A | Curve25519/Ed25519 reference impl — useful as a *cross-check* against BC |
| `CryptoNet` (NIST PQC reference managed) | MIT | B | Currently sparse — BC remains primary |
| `Open Quantum Safe (liboqs) C# bindings` | MIT | B | Broader PQC algorithm set than BC — adds HQC, Classic McEliece |
| `Chaos.NaCl` | MIT | A | Compact Ed25519/X25519 — useful where BC is overkill |
| `MimeKit` / `MailKit` | MIT | UX (S/MIME demo) | If we ever build the "encrypted email" walkthrough |
| `iText7` | AGPL — careful | Forensics | PDF-signature verification demos |

### 4.4 Considered & deliberately not adding (yet)

| Library | Why not |
|---|---|
| `Microsoft.AspNet.WebApi.Client` | No HTTP API surface in the app today. |
| `Newtonsoft.Json` | `System.Text.Json` covers our needs and is the modern path. |
| `Serilog` | Over-engineered for the in-app log sink — `IPipelineLogger` (3.4) is enough. |
| `Argon2.NET` | No password-encrypted-key story yet; revisit when one lands. |

---

## 5. Concrete next-iteration plan

Suggested order of attack — each step is independently shippable and
keeps the build green.

1. **Edwards / Montgomery via BC** (Theme A). Smallest delta, biggest
   curriculum win. Wire Ed25519 signing + X25519 ECDH into the existing
   scheme registry. Introduce a "Two-party ECDH" tab using the
   `PeerPublicKey` field.
2. **Generalise the pipeline** (3.1–3.2). Rename `EccPipeline` →
   `CryptoPipeline<EccParameters>`; add `IEngineRegistry`; carry
   capabilities through unchanged.
3. **PQC tab — KEM first** (Theme B). ML-KEM-768 only at first. New tab,
   new pipeline subclass, reuses field-descriptor UI rendering.
4. **Comparison harness** (3.5). Pull in `BenchmarkDotNet` + `OxyPlot.Wpf`.
   First chart: KEM + RSA-OAEP + X25519 ciphertext sizes. Cheap, dramatic.
5. **PQC signatures** (Theme B). ML-DSA + SLH-DSA + Falcon. Reuses 3.5 for
   the signature-size chart.
6. **Tagged structured logging** (3.4). Closes ECC audit item 14.
7. **Forensics tab — ECDSA nonce-reuse** (Theme H). Self-contained, ~150
   lines, immediately compelling.
8. **Test-vector harness** (3.6). Lock everything down before adding more
   schemes.
9. **Pairing layer** (Theme C–E). Larger build; do not start until 1–8 are
   in production.

---

## 6. Non-goals

To stay focused, the following are explicitly **out of scope** for this
expansion:

- **A protocol simulator.** This app teaches *primitives*. TLS handshakes,
  Signal sessions, OAuth flows belong in their own dedicated tools.
- **A wallet.** Address derivation is fine as a demo; key custody is not.
  No private keys ever touch disk.
- **A formal-verification environment.** F\*, EasyCrypt, Coq belong elsewhere.
- **Network attacks.** No live BGP-hijack demos, no TLS interception, no
  real-server probing. Forensics demos run on synthetic inputs only.
- **Cryptocurrency operations beyond address derivation.** No transaction
  signing for mainnet, no wallet imports of real seed phrases.

---

## 7. Spec compliance checklist (apply per added scheme)

Before merging any new scheme implementation, verify:

- [ ] **Validation-first.** Every public method validates inputs before
      mutating state; failure throws or returns a `Failed` result with a
      reason. No silent fallback.
- [ ] **Capability surface.** `GetCapability(parameterSet, engine)` covers
      every engine the registry might pick. Non-`Supported` results carry
      a non-empty `Reason`.
- [ ] **Pipeline-gated.** All UI dispatch goes through
      `CryptoPipeline.Dispatch(...)` so the capability check + key-state
      check actually runs.
- [ ] **Honest warnings.** Any educational stand-in (toy curve, weakened
      parameters, simplified KDF) emits an `EducationalStandIn` warning
      visible in the pipeline status panel.
- [ ] **Test vectors.** At least one NIST / RFC vector is added to
      `Documentation/TestVectors/`; the harness asserts it.
- [ ] **Field descriptors.** Inputs and outputs declared on the scheme
      object — the UI is *generated* from them, not hand-wired in XAML.
- [ ] **Tagged log lines.** Every key step emits a structured log entry
      tagged with the pipeline stage.
- [ ] **Documentation.** A short markdown stub under `Documentation/Schemes/<name>.md`
      describing the algorithm, parameters, and security level.

---

## 8. Why this matters

Mainstream crypto education is split between toy demos that hide the maths
and reference implementations that hide the *intent*. A pipeline-driven,
honest, side-by-side workbench — covering classical, modern, and
post-quantum public-key crypto — fills a real gap. Every theme in §2
costs 1–4 weeks of engineering on top of the existing scaffolding. The
scaffolding is already paid for. The ROI on the next few themes is unusually
high.

The single strongest signal we are on the right track: the secp256k1 work
that just landed retired a long-standing "educational stand-in" warning
**without** changing a line of UI code. That is what extensibility is
supposed to feel like.
