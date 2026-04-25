using System;
using System.Collections.Generic;
using System.Linq;

namespace WpfRSA.Ecc
{
    /// <summary>
    /// Central registry of every ECC scheme the application knows about.
    /// New schemes are added by registering an <see cref="IEccScheme"/>
    /// here — no other code needs to change.
    /// </summary>
    public static class EccSchemeRegistry
    {
        private static readonly Dictionary<string, IEccScheme> _schemes;

        static EccSchemeRegistry()
        {
            _schemes = new Dictionary<string, IEccScheme>(StringComparer.Ordinal);
            Register(new EciesScheme());
            Register(new EcdhAesScheme());
            Register(new EcdsaScheme());
            Register(new EcElGamalScheme());
            Register(new EddsaScheme());
            Register(new X25519Scheme());
            Register(new BitcoinPlaceholderScheme());
            Register(new EthereumPlaceholderScheme());
            Register(new CustomPlaceholderScheme());
        }

        public static void Register(IEccScheme scheme)
        {
            if (scheme == null) throw new ArgumentNullException(nameof(scheme));
            _schemes[scheme.Name] = scheme;
        }

        public static IEnumerable<IEccScheme> All => _schemes.Values;

        public static IEnumerable<IEccScheme> ForKind(EccOperationKind kind) =>
            _schemes.Values.Where(s => s.Kind == kind);

        /// <summary>
        /// Validates the requested name and returns the scheme. Returns
        /// null when no scheme is registered under that name — callers
        /// must treat null as "user has not yet selected a scheme" and
        /// must NOT silently substitute a default. (Per project spec:
        /// no fallback / guessing patterns.)
        /// </summary>
        public static IEccScheme Find(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            _schemes.TryGetValue(name, out var s);
            return s;
        }
    }

    // ---------------------------------------------------------------------
    // Concrete schemes
    // ---------------------------------------------------------------------

    /// <summary>Helper base that locks down the boilerplate.</summary>
    internal abstract class SchemeBase : IEccScheme
    {
        public abstract string Name { get; }
        public abstract string Description { get; }
        public abstract EccOperationKind Kind { get; }
        public virtual IReadOnlyList<EccFieldDescriptor> Inputs { get; } =
            new List<EccFieldDescriptor>();
        public virtual IReadOnlyList<EccFieldDescriptor> Outputs { get; } =
            new List<EccFieldDescriptor>();
        public abstract EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine);

        /// <summary>
        /// Default implementation: throws to make it impossible for an
        /// un-wired scheme to silently appear functional. Concrete schemes
        /// that are actually backed by a service override this. (No
        /// fallback / guessing — per project spec.)
        /// </summary>
        public virtual EccOperationResult Execute(EccOperationContext context, EccOperationRequest request)
        {
            throw new NotSupportedException(
                $"Scheme '{Name}' has no Execute implementation. " +
                "Capability check should have prevented dispatch — this is a wiring bug.");
        }
    }

    /// <summary>
    /// ECIES — wraps the existing <see cref="ECCEncryptionService"/>. Runs
    /// against any CNG-supported curve.
    /// </summary>
    internal sealed class EciesScheme : SchemeBase
    {
        public override string Name => "ECIES";
        public override string Description =>
            "Elliptic Curve Integrated Encryption Scheme. Combines an ephemeral ECDH key exchange, " +
            "HMAC-SHA-256 KDF and AES-256-CBC bulk encryption.";
        public override EccOperationKind Kind => EccOperationKind.Encryption;

        public override IReadOnlyList<EccFieldDescriptor> Inputs { get; } = new[]
        {
            new EccFieldDescriptor("Plaintext", "UTF-8 text to encrypt", true)
        };

        public override IReadOnlyList<EccFieldDescriptor> Outputs { get; } = new[]
        {
            new EccFieldDescriptor("EphemeralPublicKey", "Sender's per-message public point", true),
            new EccFieldDescriptor("IV", "AES initialisation vector (derived from KDF)", true),
            new EccFieldDescriptor("Data", "AES-256-CBC ciphertext", true),
        };

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
        {
            if (curve == null)
                return EccCapability.NotImplemented("No curve selected.");

            switch (engine)
            {
                case EccEngine.WindowsCng:
                    return EccCapability.Supported();
                case EccEngine.BouncyCastle:
                    // ECIES requires an ECDH primitive; the BC backend exposes
                    // keygen + ECDSA today but the ECIES wrapper has not been
                    // ported. Refuse explicitly rather than silently routing
                    // through a curve-substituting CNG path.
                    return EccCapability.NotImplemented(
                        "ECIES on the BouncyCastle backend (e.g. secp256k1) is not wired in yet. " +
                        "Use ECDSA, or pick a NIST curve to run ECIES via CNG.");
                case EccEngine.Managed:
                    return EccCapability.NotImplemented(
                        "ECIES on toy curves requires explicit point-arithmetic; not yet implemented.");
                default:
                    return EccCapability.Incompatible(
                        $"No engine is available for curve '{curve.Name}'.");
            }
        }

        public override EccOperationResult Execute(EccOperationContext context, EccOperationRequest request)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (request == null) throw new ArgumentNullException(nameof(request));

            // ECIES is symmetric in its dispatch — the operations panel
            // distinguishes encrypt vs decrypt via which field is populated.
            // Validation-first: if neither is supplied, refuse rather than guess.
            bool hasPlain = !string.IsNullOrEmpty(request.Plaintext);
            bool hasCipher = !string.IsNullOrEmpty(request.Ciphertext);
            if (hasPlain == hasCipher)
            {
                return EccOperationResult.Failed(
                    "ECIES requires exactly one of Plaintext or Ciphertext to be set; supply the field for the direction you want.");
            }

            if (hasPlain)
                return EccOperationResult.Ok(context.CryptoService.Encrypt(request.Plaintext));

            return EccOperationResult.Ok(context.CryptoService.Decrypt(request.Ciphertext));
        }
    }

    /// <summary>ECDH bare key agreement followed by AES-256-GCM (or CBC).</summary>
    internal sealed class EcdhAesScheme : SchemeBase
    {
        public override string Name => "ECDH+AES";
        public override string Description =>
            "Two-party Elliptic Curve Diffie-Hellman key agreement; the resulting shared secret " +
            "is fed through a KDF and used as an AES key. Requires the peer's public point.";
        public override EccOperationKind Kind => EccOperationKind.Encryption;

        public override IReadOnlyList<EccFieldDescriptor> Inputs { get; } = new[]
        {
            new EccFieldDescriptor("PeerPublicKey",
                "Peer's public point (uncompressed 04‖X‖Y)", true),
            new EccFieldDescriptor("Plaintext", "UTF-8 text to encrypt", true),
        };

        public override IReadOnlyList<EccFieldDescriptor> Outputs { get; } = new[]
        {
            new EccFieldDescriptor("SharedSecret", "Derived ECDH shared secret (display only)", false),
            new EccFieldDescriptor("IV", "AES IV", true),
            new EccFieldDescriptor("Data", "AES ciphertext", true),
        };

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
        {
            if (curve == null) return EccCapability.NotImplemented("No curve selected.");
            // The plumbing exists in ECCEncryptionService for CNG curves but
            // there is no UI for the peer key, so we honestly mark it unbuilt.
            return EccCapability.NotImplemented(
                "Two-party ECDH+AES requires a peer public-key input which is not yet exposed in the UI.");
        }
    }

    /// <summary>ECDSA — wraps the existing <see cref="ECCSignatureService"/>.</summary>
    internal sealed class EcdsaScheme : SchemeBase
    {
        public override string Name => "ECDSA";
        public override string Description =>
            "Elliptic Curve Digital Signature Algorithm. Hashes the message and produces an (r, s) pair.";
        public override EccOperationKind Kind => EccOperationKind.Signature;

        public override IReadOnlyList<EccFieldDescriptor> Inputs { get; } = new[]
        {
            new EccFieldDescriptor("Message", "UTF-8 text to sign", true),
        };

        public override IReadOnlyList<EccFieldDescriptor> Outputs { get; } = new[]
        {
            new EccFieldDescriptor("Signature(r,s)", "ECDSA signature, base64-encoded DER", true),
        };

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
        {
            if (curve == null) return EccCapability.NotImplemented("No curve selected.");

            switch (engine)
            {
                case EccEngine.WindowsCng:
                    return EccCapability.Supported();
                case EccEngine.BouncyCastle:
                    // Real ECDSA via BouncyCastle (RFC 6979 deterministic k,
                    // SHA-256). Used for secp256k1 today.
                    return EccCapability.Supported(
                        "ECDSA computed by BouncyCastle (real secp256k1, deterministic k via RFC 6979).");
                case EccEngine.Managed:
                    return EccCapability.NotImplemented(
                        "Managed ECDSA on toy curves needs full point arithmetic; not yet implemented.");
                default:
                    return EccCapability.Incompatible($"No engine for curve '{curve.Name}'.");
            }
        }

        public override EccOperationResult Execute(EccOperationContext context, EccOperationRequest request)
        {
            if (context == null) throw new ArgumentNullException(nameof(context));
            if (request == null) throw new ArgumentNullException(nameof(request));

            if (string.IsNullOrEmpty(request.Message))
                return EccOperationResult.Failed("ECDSA requires a Message to sign or verify.");

            // Verify when a signature is supplied, sign otherwise. Each branch
            // is intentional and validated; no cascading try/fallback.
            if (!string.IsNullOrEmpty(request.SignatureBase64))
            {
                bool ok = context.CryptoService.VerifySignature(request.Message, request.SignatureBase64);
                return EccOperationResult.Verified(ok);
            }

            string sig = context.CryptoService.SignMessage(request.Message);
            return EccOperationResult.Ok(sig);
        }
    }

    /// <summary>Textbook EC ElGamal — encrypts a *point*, not arbitrary bytes.</summary>
    internal sealed class EcElGamalScheme : SchemeBase
    {
        public override string Name => "ECC ElGamal";
        public override string Description =>
            "Textbook EC ElGamal: maps the plaintext to a curve point M, picks random k, " +
            "outputs (C₁, C₂) = (k·G, M + k·Q). Educational only — not used in practice.";
        public override EccOperationKind Kind => EccOperationKind.Encryption;

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
        {
            if (curve == null) return EccCapability.NotImplemented("No curve selected.");
            return EccCapability.NotImplemented(
                "EC ElGamal requires explicit point arithmetic and a plaintext-to-point encoding; " +
                "neither is implemented yet. Description is shown for educational context only.");
        }
    }

    /// <summary>
    /// EdDSA on the Edwards curve Ed25519 \u2014 deterministic signatures, fast,
    /// no per-signature nonce concerns. Self-contained: when no Ed25519 key
    /// material is available the scheme generates an ephemeral pair on first
    /// sign so the demo flow always lands on real cryptography. Foreshadows
    /// the generic <c>CryptoPipeline&lt;TParameters&gt;</c> direction in the
    /// expansion plan, where each scheme owns its own key state.
    /// </summary>
    internal sealed class EddsaScheme : SchemeBase
    {
        // Per-process demo state. Real production code would scope this to a session,
        // but for the educational pipeline a class-static demo key is acceptable
        // \u2014 every Sign call refreshes it on demand and surfaces it in the result Notes.
        private static string _demoSeedHex;
        private static string _demoPublicHex;
        private static string _lastSignatureHex;

        public override string Name => "EdDSA";
        public override string Description =>
            "Edwards-curve Digital Signature Algorithm on Ed25519. Deterministic, fast, " +
            "no per-signature nonce concerns. Computed by BouncyCastle.";
        public override EccOperationKind Kind => EccOperationKind.Signature;

        public override IReadOnlyList<EccFieldDescriptor> Inputs { get; } = new[]
        {
            new EccFieldDescriptor("Message", "UTF-8 text to sign / verify", true),
            new EccFieldDescriptor("Signature(hex)", "Optional: when present, the scheme verifies", false),
        };
        public override IReadOnlyList<EccFieldDescriptor> Outputs { get; } = new[]
        {
            new EccFieldDescriptor("PublicKey", "Ed25519 32-byte public key (hex)", true),
            new EccFieldDescriptor("Signature", "64-byte detached Ed25519 signature (hex)", true),
        };

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
        {
            // Ed25519 lives on its own curve regardless of the Weierstrass curve picked
            // in the dropdown. We mark the scheme Supported unconditionally so the
            // pipeline lets the user explore EdDSA without forcing them to also
            // change the visible curve. Notes make the curve choice explicit.
            return EccCapability.Supported(
                "Runs on the dedicated Ed25519 curve regardless of the curve selected above " +
                "(BouncyCastle backend). Output is a 32-byte public key + 64-byte signature.");
        }

        public override EccOperationResult Execute(EccOperationContext context, EccOperationRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (string.IsNullOrEmpty(request.Message))
                return EccOperationResult.Failed("EdDSA requires a Message to sign or verify.");

            try
            {
                if (!string.IsNullOrEmpty(request.SignatureBase64))
                {
                    if (string.IsNullOrEmpty(_demoPublicHex))
                        return EccOperationResult.Failed(
                            "No Ed25519 public key has been generated yet. Sign a message first to create one.");
                    bool ok = WpfRSA.Crypto.BouncyCastleEccEngine.VerifyEd25519(
                        _demoPublicHex, request.Message, request.SignatureBase64);
                    return EccOperationResult.Verified(ok,
                        ok ? "Ed25519 signature verified against the in-session public key."
                           : "Ed25519 signature is INVALID for the in-session public key.");
                }

                if (string.IsNullOrEmpty(_demoSeedHex))
                {
                    var pair = WpfRSA.Crypto.BouncyCastleEccEngine.GenerateEd25519KeyPair();
                    _demoSeedHex = pair.seedHex;
                    _demoPublicHex = pair.publicKeyHex;
                }
                _lastSignatureHex = WpfRSA.Crypto.BouncyCastleEccEngine.SignEd25519(_demoSeedHex, request.Message);
                return EccOperationResult.Ok(_lastSignatureHex,
                    $"Ed25519 public key (in-session): {_demoPublicHex}");
            }
            catch (Exception ex)
            {
                return EccOperationResult.Failed("Ed25519 operation failed: " + ex.Message);
            }
        }
    }

    /// <summary>
    /// X25519 \u2014 Diffie-Hellman on the Montgomery curve Curve25519. Demonstrates
    /// shared-secret derivation rather than an encryption scheme; the result is the
    /// raw 32-byte ECDH secret that a downstream KDF would feed into AES.
    /// </summary>
    internal sealed class X25519Scheme : SchemeBase
    {
        private static string _demoPrivateHex;
        private static string _demoPublicHex;

        public override string Name => "X25519";
        public override string Description =>
            "Diffie-Hellman key agreement on Curve25519 (Montgomery form). " +
            "Yields a 32-byte shared secret for use with a KDF + AEAD.";
        public override EccOperationKind Kind => EccOperationKind.Encryption;

        public override IReadOnlyList<EccFieldDescriptor> Inputs { get; } = new[]
        {
            new EccFieldDescriptor("PeerPublicKey", "Peer's 32-byte X25519 public key (hex). Empty \u2192 a fresh peer is generated.", false),
        };
        public override IReadOnlyList<EccFieldDescriptor> Outputs { get; } = new[]
        {
            new EccFieldDescriptor("OurPublicKey", "Our X25519 public key (hex)", true),
            new EccFieldDescriptor("SharedSecret", "32-byte ECDH shared secret (hex). NOT a key by itself \u2014 feed through a KDF.", true),
        };

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
            => EccCapability.Supported(
                "Runs on the dedicated Curve25519 curve regardless of the curve selected above (BouncyCastle backend).");

        public override EccOperationResult Execute(EccOperationContext context, EccOperationRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            try
            {
                if (string.IsNullOrEmpty(_demoPrivateHex))
                {
                    var pair = WpfRSA.Crypto.BouncyCastleEccEngine.GenerateX25519KeyPair();
                    _demoPrivateHex = pair.privateKeyHex;
                    _demoPublicHex = pair.publicKeyHex;
                }

                string peerPubHex = request.PeerPublicKey;
                string peerNote = null;
                if (string.IsNullOrEmpty(peerPubHex))
                {
                    // Generate a synthetic peer so the demo always produces a real shared secret.
                    var peer = WpfRSA.Crypto.BouncyCastleEccEngine.GenerateX25519KeyPair();
                    peerPubHex = peer.publicKeyHex;
                    peerNote = $" (peer was synthesised this turn: {peerPubHex})";
                }

                string secret = WpfRSA.Crypto.BouncyCastleEccEngine.AgreeX25519(_demoPrivateHex, peerPubHex);
                return EccOperationResult.Ok(secret,
                    $"X25519 shared secret derived. Our public key (in-session): {_demoPublicHex}{peerNote}");
            }
            catch (Exception ex)
            {
                return EccOperationResult.Failed("X25519 agreement failed: " + ex.Message);
            }
        }
    }

    /// <summary>
    /// Placeholder for the legacy "Bitcoin" entry in the scheme combo. Bitcoin
    /// does not define an encryption scheme; this exists to be honest about
    /// that rather than silently routing to ECIES.
    /// </summary>
    internal sealed class BitcoinPlaceholderScheme : SchemeBase
    {
        public override string Name => "Bitcoin";
        public override string Description =>
            "Bitcoin does not define an encryption scheme. The Bitcoin protocol uses ECDSA (signing) " +
            "on secp256k1 and Base58Check addresses; for those, select ECDSA or use the address panel.";
        public override EccOperationKind Kind => EccOperationKind.Encryption;

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
            => EccCapability.Incompatible(
                "Bitcoin is a transaction protocol, not an encryption scheme. Use ECDSA + Base58Check address.");
    }

    /// <summary>Same as Bitcoin — Ethereum has no native encryption scheme.</summary>
    internal sealed class EthereumPlaceholderScheme : SchemeBase
    {
        public override string Name => "Ethereum";
        public override string Description =>
            "Ethereum uses ECDSA on secp256k1 and Keccak-256 for addresses; it does not define an " +
            "encryption scheme. Select ECDSA or use the address panel.";
        public override EccOperationKind Kind => EccOperationKind.Encryption;

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
            => EccCapability.Incompatible(
                "Ethereum is a transaction protocol, not an encryption scheme. Use ECDSA + Keccak-256 address.");
    }

    /// <summary>User-defined scheme placeholder. Not implemented.</summary>
    internal sealed class CustomPlaceholderScheme : SchemeBase
    {
        public override string Name => "Custom";
        public override string Description =>
            "User-defined scheme. Reserved for future scriptable schemes.";
        public override EccOperationKind Kind => EccOperationKind.Encryption;

        public override EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine)
            => EccCapability.NotImplemented("Custom scheme designer is not yet implemented.");
    }
}
