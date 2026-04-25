using System.Collections.Generic;

namespace WpfRSA.Ecc
{
    /// <summary>
    /// A pluggable description of an ECC operation (ECIES, ECDH, ECDSA, …).
    /// Implementations are pure metadata + a capability check; the actual
    /// crypto work stays in the existing service classes (ECCEncryptionService,
    /// ECCSignatureService, …) and is dispatched by the pipeline once the
    /// scheme reports it can execute.
    ///
    /// Adding a new scheme is a one-file change: create an implementation,
    /// register it in <see cref="EccSchemeRegistry"/>.
    /// </summary>
    public interface IEccScheme
    {
        /// <summary>Stable identifier shown in the UI combo (e.g. "ECIES").</summary>
        string Name { get; }

        /// <summary>One-line description for the help banner.</summary>
        string Description { get; }

        /// <summary>What kind of operation this scheme performs.</summary>
        EccOperationKind Kind { get; }

        /// <summary>The fields the user is expected to provide.</summary>
        IReadOnlyList<EccFieldDescriptor> Inputs { get; }

        /// <summary>The fields this scheme will produce.</summary>
        IReadOnlyList<EccFieldDescriptor> Outputs { get; }

        /// <summary>
        /// Returns a capability describing whether this scheme can run
        /// against the given curve using the given engine. Must be a pure
        /// function — no side effects.
        /// </summary>
        EccCapability GetCapability(EllipticCurveParameters curve, EccEngine engine);

        /// <summary>
        /// Performs the scheme's actual cryptographic work. Implementations
        /// MUST verify the supplied <paramref name="request"/> contains every
        /// field they require and throw <see cref="System.NotSupportedException"/>
        /// (or return a failure <see cref="EccOperationResult"/>) when they
        /// cannot honour the call. Per project spec there is no silent fallback:
        /// schemes that have not been wired in yet must throw with a clear
        /// reason rather than returning placeholder data.
        /// </summary>
        EccOperationResult Execute(EccOperationContext context, EccOperationRequest request);
    }

    /// <summary>
    /// Inputs to <see cref="IEccScheme.Execute"/>. Only the fields the
    /// active scheme declares as required are read; the rest may be null.
    /// </summary>
    public sealed class EccOperationRequest
    {
        public string Plaintext { get; set; }
        public string Ciphertext { get; set; }
        public string Message { get; set; }
        public string SignatureBase64 { get; set; }
        public string PeerPublicKey { get; set; }
    }

    /// <summary>
    /// Cross-cutting services schemes need to actually compute results.
    /// Today this is just the existing <see cref="ECCCryptoService"/>; once
    /// alternate engines are wired in, additional handles can be added here
    /// without changing every <see cref="IEccScheme"/> implementation.
    /// </summary>
    public sealed class EccOperationContext
    {
        public ECCCryptoService CryptoService { get; }

        public EccOperationContext(ECCCryptoService cryptoService)
        {
            CryptoService = cryptoService ?? throw new System.ArgumentNullException(nameof(cryptoService));
        }
    }

    /// <summary>
    /// Outcome of a single <see cref="IEccScheme.Execute"/> call. Encryption
    /// and signature schemes use <see cref="Output"/> for the primary string
    /// result; verification schemes set <see cref="VerificationOutcome"/>.
    /// </summary>
    public sealed class EccOperationResult
    {
        public bool Success { get; }
        public string Output { get; }
        public bool? VerificationOutcome { get; }
        public string Notes { get; }

        private EccOperationResult(bool success, string output, bool? verificationOutcome, string notes)
        {
            Success = success;
            Output = output;
            VerificationOutcome = verificationOutcome;
            Notes = notes;
        }

        public static EccOperationResult Ok(string output, string notes = null)
            => new EccOperationResult(true, output, null, notes);

        public static EccOperationResult Verified(bool isValid, string notes = null)
            => new EccOperationResult(true, null, isValid, notes);

        public static EccOperationResult Failed(string notes)
            => new EccOperationResult(false, null, null, notes);
    }
}
