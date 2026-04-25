using System;
using System.Collections.Generic;

namespace WpfRSA.Ecc
{
    /// <summary>
    /// The five generic stages every ECC workflow flows through. See
    /// Documentation/ECC-TAB-AUDIT.md §1 for the conceptual diagram.
    /// </summary>
    public enum EccPipelineStage
    {
        Domain,         // Curve / domain parameter selection
        KeyGeneration,  // d ∈ [1, n-1] and Q = d·G
        Encoding,       // Q → octets / address
        Operation,      // ECIES / ECDH / ECDSA / EdDSA / …
        Verification    // Decrypt result, signature check, point trace, …
    }

    /// <summary>
    /// Which engine is doing the actual maths for a given curve. Exposing
    /// this lets the UI tell the user the truth about what is computing
    /// each result instead of silently substituting one curve for another.
    /// </summary>
    public enum EccEngine
    {
        WindowsCng,     // System.Security.Cryptography.* (NIST P-256/384/521)
        BouncyCastle,   // Not yet wired in (secp256k1, Curve25519, Brainpool…)
        Managed,        // In-process BigInteger maths for toy curves
        None            // No engine can run this curve in this build
    }

    /// <summary>
    /// What the user is trying to achieve. Used by the registry to filter
    /// schemes for the "Operation" stage.
    /// </summary>
    public enum EccOperationKind
    {
        Encryption,
        KeyAgreement,
        Signature,
        Visualization
    }

    /// <summary>
    /// How well a (curve, engine, scheme) combination is supported.
    /// Per project spec there is no silent fallback: anything not
    /// <see cref="Supported"/> must carry a non-null <see cref="EccCapability.Reason"/>.
    /// </summary>
    public enum EccSupportLevel
    {
        /// <summary>Real, end-to-end correct implementation.</summary>
        Supported,

        /// <summary>
        /// Runs, but uses a documented stand-in for educational purposes
        /// (e.g. SHA-256 in place of Keccak-256, or P-256 in place of
        /// secp256k1). The user MUST be told via the warnings list.
        /// </summary>
        EducationalStandIn,

        /// <summary>The combination is conceptually valid but not yet wired in.</summary>
        NotImplemented,

        /// <summary>The combination is conceptually invalid (e.g. ECDSA on a Montgomery curve).</summary>
        Incompatible
    }

    /// <summary>
    /// A capability statement for a (curve, engine, scheme) tuple. Reasons
    /// are mandatory for any non-<see cref="EccSupportLevel.Supported"/>
    /// value so the UI can always show *why*.
    /// </summary>
    public sealed class EccCapability
    {
        public EccSupportLevel Level { get; }
        public string Reason { get; }

        public EccCapability(EccSupportLevel level, string reason = null)
        {
            Level = level;
            if (level == EccSupportLevel.Supported)
            {
                Reason = reason; // optional explanatory note
            }
            else
            {
                if (string.IsNullOrWhiteSpace(reason))
                    throw new ArgumentException(
                        "A reason is required for any capability that is not Supported.",
                        nameof(reason));
                Reason = reason;
            }
        }

        /// <summary>True if this capability is allowed to actually execute.</summary>
        public bool CanExecute =>
            Level == EccSupportLevel.Supported ||
            Level == EccSupportLevel.EducationalStandIn;

        public static EccCapability Supported(string note = null)
            => new EccCapability(EccSupportLevel.Supported, note);

        public static EccCapability StandIn(string reason)
            => new EccCapability(EccSupportLevel.EducationalStandIn, reason);

        public static EccCapability NotImplemented(string reason)
            => new EccCapability(EccSupportLevel.NotImplemented, reason);

        public static EccCapability Incompatible(string reason)
            => new EccCapability(EccSupportLevel.Incompatible, reason);
    }

    /// <summary>
    /// One piece of information a scheme expects on its inputs, or produces
    /// on its outputs. Used to drive a context-sensitive panel: the UI only
    /// shows the fields the active scheme actually cares about.
    /// </summary>
    public sealed class EccFieldDescriptor
    {
        public string Name { get; }
        public string Description { get; }
        public bool Required { get; }

        public EccFieldDescriptor(string name, string description, bool required)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            Description = description ?? string.Empty;
            Required = required;
        }
    }

    /// <summary>
    /// A single user-visible warning about the current pipeline configuration.
    /// </summary>
    public sealed class EccPipelineWarning
    {
        public EccPipelineStage Stage { get; }
        public string Message { get; }

        public EccPipelineWarning(EccPipelineStage stage, string message)
        {
            Stage = stage;
            Message = message ?? throw new ArgumentNullException(nameof(message));
        }

        public override string ToString() => $"[{Stage}] {Message}";
    }

    /// <summary>
    /// Snapshot of "have keys been generated, and are they still valid for
    /// the currently selected curve?". Replaces the implicit, easily-stale
    /// state that lived inside <see cref="ECCKeyManager"/>.
    /// </summary>
    public sealed class EccKeyState
    {
        public bool HasKeys { get; }
        public string CurveAtGeneration { get; }
        public string MethodAtGeneration { get; }
        public DateTime? GeneratedAt { get; }

        public static EccKeyState None { get; } = new EccKeyState(false, null, null, null);

        public EccKeyState(bool hasKeys, string curveAtGeneration, string methodAtGeneration, DateTime? generatedAt)
        {
            HasKeys = hasKeys;
            CurveAtGeneration = curveAtGeneration;
            MethodAtGeneration = methodAtGeneration;
            GeneratedAt = generatedAt;
        }

        /// <summary>True if keys exist but were generated against a different curve than is now selected.</summary>
        public bool IsStale(string currentCurve) =>
            HasKeys &&
            !string.IsNullOrEmpty(CurveAtGeneration) &&
            !string.Equals(CurveAtGeneration, currentCurve, StringComparison.Ordinal);
    }

    /// <summary>
    /// Immutable composed view of the whole pipeline at one point in time.
    /// The UI binds to this object; the pipeline emits a new one on every
    /// state change.
    /// </summary>
    public sealed class EccPipelineStatus
    {
        public string CurveName { get; }
        public EccEngine Engine { get; }
        public string EngineDescription { get; }
        public EccKeyState KeyState { get; }
        public IEccScheme ActiveScheme { get; }
        public EccCapability SchemeCapability { get; }
        public IReadOnlyList<EccPipelineWarning> Warnings { get; }
        public IReadOnlyDictionary<EccPipelineStage, bool> StageEnabled { get; }

        public EccPipelineStatus(
            string curveName,
            EccEngine engine,
            string engineDescription,
            EccKeyState keyState,
            IEccScheme activeScheme,
            EccCapability schemeCapability,
            IReadOnlyList<EccPipelineWarning> warnings,
            IReadOnlyDictionary<EccPipelineStage, bool> stageEnabled)
        {
            CurveName = curveName;
            Engine = engine;
            EngineDescription = engineDescription;
            KeyState = keyState ?? EccKeyState.None;
            ActiveScheme = activeScheme;
            SchemeCapability = schemeCapability;
            Warnings = warnings ?? new List<EccPipelineWarning>();
            StageEnabled = stageEnabled ?? new Dictionary<EccPipelineStage, bool>();
        }
    }

    /// <summary>
    /// Event payload for <see cref="EccPipeline.StateChanged"/>.
    /// </summary>
    public sealed class EccPipelineStateChangedEventArgs : EventArgs
    {
        public EccPipelineStatus Status { get; }
        public EccPipelineStateChangedEventArgs(EccPipelineStatus status)
        {
            Status = status ?? throw new ArgumentNullException(nameof(status));
        }
    }
}
