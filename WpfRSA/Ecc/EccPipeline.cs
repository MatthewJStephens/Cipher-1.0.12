using System;
using System.Collections.Generic;
using WpfRSA.Pipelines;

namespace WpfRSA.Ecc
{
    /// <summary>
    /// Generic, extensible orchestrator for the five-stage ECC workflow
    /// described in <c>Documentation/ECC-TAB-AUDIT.md</c>.
    ///
    /// The pipeline does NOT replace the existing service classes — it
    /// composes them and exposes the *truth* about what the application
    /// can and cannot do for any given (curve, engine, scheme) tuple. The
    /// UI binds to <see cref="EccPipelineStatus"/> snapshots emitted via
    /// <see cref="StateChanged"/>, so every control on the ECC tab can be
    /// enabled / disabled / annotated in one place.
    ///
    /// Per project spec there are no fallback / guessing paths here: an
    /// unsupported combination is reported as such and the corresponding
    /// stages stay disabled until the user changes their selection.
    /// </summary>
    public sealed class EccPipeline
    {
        /// <summary>Pipeline tag used in tagged log lines (audit item 14).</summary>
        public const string PipelineTag = "ECC";

        private readonly ECCCryptoService _cryptoService;
        private readonly IPipelineLogger _logger;

        private EllipticCurveParameters _curve;
        private IEccScheme _activeScheme;
        private EccKeyState _keyState = EccKeyState.None;

        public event EventHandler<EccPipelineStateChangedEventArgs> StateChanged;

        /// <summary>
        /// Structured logger shared across the pipeline. Schemes and UI hosts
        /// can pull this and emit through it directly so every line carries
        /// the [ECC][stage][kind] tag set required by audit item 14.
        /// Never null — a no-op logger is substituted when none is supplied.
        /// </summary>
        public IPipelineLogger Logger => _logger;

        public EccPipeline(ECCCryptoService cryptoService)
            : this(cryptoService, logger: null)
        {
        }

        public EccPipeline(ECCCryptoService cryptoService, IPipelineLogger logger)
        {
            _cryptoService = cryptoService ?? throw new ArgumentNullException(nameof(cryptoService));
            _logger = logger ?? NullPipelineLogger.Instance;
            _curve = StandardCurves.GetCurve(cryptoService.SelectedCurveName)
                  ?? StandardCurves.GetCurve("NIST P-256");
            _activeScheme = EccSchemeRegistry.Find("ECIES");
            _logger.Info(PipelineTag, "Pipeline", $"Initialised with curve '{_curve?.Name}', scheme '{_activeScheme?.Name}'.");
        }

        // ----- Selection inputs ------------------------------------------------

        public void SelectCurve(string curveName)
        {
            var newCurve = StandardCurves.GetCurve(curveName);
            if (newCurve == null) return;       // unknown curve names are ignored,
                                                // never substituted (no fallback)
            if (ReferenceEquals(newCurve, _curve)) return;

            var previous = _curve?.Name;
            _curve = newCurve;
            _logger.Info(PipelineTag, "Domain", $"Curve changed: '{previous}' → '{newCurve.Name}' (engine: {GetEngineForCurve(newCurve)}).");

            // Selecting a different curve invalidates any keys that were
            // generated against the previous one. The user must regenerate.
            if (_keyState.HasKeys && _keyState.IsStale(newCurve.Name))
            {
                _keyState = EccKeyState.None;
                _logger.Warn(PipelineTag, "KeyGeneration", "Existing keys invalidated because the curve changed. Regenerate to continue.");
            }

            RaiseStateChanged();
        }

        public void SelectScheme(string schemeName)
        {
            var scheme = EccSchemeRegistry.Find(schemeName);
            if (scheme == null) return;
            if (ReferenceEquals(scheme, _activeScheme)) return;
            _activeScheme = scheme;
            _logger.Info(PipelineTag, "Operation", $"Active scheme set to '{scheme.Name}'.");
            RaiseStateChanged();
        }

        // ----- State updates from the existing managers ------------------------

        /// <summary>
        /// Called by the key-generation manager once a real key has been
        /// produced by the underlying engine.
        /// </summary>
        public void RecordKeyGeneration(string curveName, string method)
        {
            _keyState = new EccKeyState(
                hasKeys: true,
                curveAtGeneration: curveName,
                methodAtGeneration: method,
                generatedAt: DateTime.Now);
            _logger.Info(PipelineTag, "KeyGeneration", $"Key recorded for curve '{curveName}' via method '{method}'.");
            RaiseStateChanged();
        }

        /// <summary>
        /// Explicitly clears the key state (e.g. after an error or when the
        /// user changes parameters that would invalidate the key).
        /// </summary>
        public void InvalidateKeys()
        {
            if (!_keyState.HasKeys) return;
            _keyState = EccKeyState.None;
            RaiseStateChanged();
        }

        // ----- Read-only views -------------------------------------------------

        public EllipticCurveParameters Curve => _curve;
        public IEccScheme ActiveScheme => _activeScheme;
        public EccKeyState KeyState => _keyState;
        public EccEngine Engine => GetEngineForCurve(_curve);

        // ----- Operation dispatch ----------------------------------------------

        /// <summary>
        /// Routes a user-initiated operation through the active scheme. Performs
        /// a capability + key-state check first; if either fails the dispatch
        /// is refused with a descriptive <see cref="EccOperationResult.Failed"/>
        /// rather than silently substituting another scheme. (No fallback /
        /// guessing — per project spec.)
        /// </summary>
        public EccOperationResult Dispatch(EccOperationRequest request)
        {
            return DispatchVia(_activeScheme, request);
        }

        /// <summary>
        /// Dispatch through a specific scheme by name. Used by the Sign /
        /// Verify buttons, which always run ECDSA regardless of the
        /// encryption-scheme combo selection. Returns a failure result if
        /// no such scheme is registered (no silent fallback).
        /// </summary>
        public EccOperationResult DispatchByName(string schemeName, EccOperationRequest request)
        {
            var scheme = EccSchemeRegistry.Find(schemeName);
            if (scheme == null)
                return EccOperationResult.Failed($"No scheme named '{schemeName}' is registered.");
            return DispatchVia(scheme, request);
        }

        private EccOperationResult DispatchVia(IEccScheme scheme, EccOperationRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            if (scheme == null)
                return EccOperationResult.Failed("No scheme is selected.");

            var capability = scheme.GetCapability(_curve, Engine);
            if (!capability.CanExecute)
                return EccOperationResult.Failed(
                    $"Cannot run '{scheme.Name}' on the current configuration: {capability.Reason}");

            if (!_keyState.HasKeys || (_curve != null && _keyState.IsStale(_curve.Name)))
                return EccOperationResult.Failed(
                    "No keys are available for the current curve. Generate keys before running an operation.");

            var context = new EccOperationContext(_cryptoService);
            return scheme.Execute(context, request);
        }

        // ----- Status assembly -------------------------------------------------

        public EccPipelineStatus GetStatus()
        {
            var engine = Engine;
            var capability = _activeScheme?.GetCapability(_curve, engine)
                          ?? EccCapability.NotImplemented("No scheme is selected.");

            var warnings = new List<EccPipelineWarning>();
            CollectCurveWarnings(warnings);
            CollectKeyStateWarnings(warnings);
            CollectSchemeWarnings(warnings, capability);

            var stageEnabled = ComputeStageGating(capability);

            return new EccPipelineStatus(
                curveName: _curve?.Name ?? "(none)",
                engine: engine,
                engineDescription: DescribeEngine(engine, _curve),
                keyState: _keyState,
                activeScheme: _activeScheme,
                schemeCapability: capability,
                warnings: warnings,
                stageEnabled: stageEnabled);
        }

        // ----- Internals -------------------------------------------------------

        private static EccEngine GetEngineForCurve(EllipticCurveParameters curve)
        {
            if (curve == null) return EccEngine.None;
            switch (curve.Name)
            {
                case "NIST P-256":
                case "NIST P-384":
                case "NIST P-521":
                    return EccEngine.WindowsCng;

                case "secp256k1":
                    // BouncyCastle now provides a real secp256k1 engine for
                    // keygen + ECDSA. CNG remains the engine for NIST curves.
                    return EccEngine.BouncyCastle;

                case "Basic Curve":
                case "Custom Curve":
                    // Toy curves have no managed point-arithmetic backend yet,
                    // but the existing keygen forwards them to CNG/P-256 too.
                    return EccEngine.WindowsCng;

                default:
                    return EccEngine.None;
            }
        }

        private static string DescribeEngine(EccEngine engine, EllipticCurveParameters curve)
        {
            switch (engine)
            {
                case EccEngine.WindowsCng:
                    return "Windows CNG (System.Security.Cryptography)";
                case EccEngine.BouncyCastle:
                    return "BouncyCastle (managed)";
                case EccEngine.Managed:
                    return "In-process BigInteger maths";
                case EccEngine.None:
                default:
                    return $"No engine available for '{curve?.Name ?? "<none>"}'";
            }
        }

        private void CollectCurveWarnings(List<EccPipelineWarning> warnings)
        {
            if (_curve == null) return;

            switch (_curve.Name)
            {
                case "secp256k1":
                    // secp256k1 is now executed by the real BouncyCastle backend.
                    // Surface the engine choice for transparency, but the
                    // previous "P-256 stand-in" warning is retired — the
                    // (X, Y) coordinates and signatures are real secp256k1.
                    warnings.Add(new EccPipelineWarning(EccPipelineStage.KeyGeneration,
                        "secp256k1 keys and ECDSA signatures are computed by the BouncyCastle " +
                        "backend (Windows CNG does not implement this curve). Public-point " +
                        "coordinates and (r, s) values match Bitcoin/Ethereum tooling."));
                    warnings.Add(new EccPipelineWarning(EccPipelineStage.Operation,
                        "Address derivation is cryptographically real: Bitcoin uses SHA-256 + " +
                        "RIPEMD-160 + Base58Check, Ethereum uses Keccak-256 + EIP-55 mixed-case checksum."));
                    break;

                case "Basic Curve":
                case "Custom Curve":
                    warnings.Add(new EccPipelineWarning(EccPipelineStage.KeyGeneration,
                        $"'{_curve.Name}' is a toy curve for visualisation. Key generation " +
                        "currently uses NIST P-256 via CNG; manual point arithmetic on the " +
                        "displayed parameters is not yet implemented."));
                    break;
            }
        }

        private void CollectKeyStateWarnings(List<EccPipelineWarning> warnings)
        {
            if (!_keyState.HasKeys)
            {
                warnings.Add(new EccPipelineWarning(EccPipelineStage.KeyGeneration,
                    "No keys have been generated yet. The Operation and Verification stages are disabled."));
                return;
            }

            if (_curve != null && _keyState.IsStale(_curve.Name))
            {
                warnings.Add(new EccPipelineWarning(EccPipelineStage.KeyGeneration,
                    $"Active keys were generated for '{_keyState.CurveAtGeneration}' but the " +
                    $"current curve is '{_curve.Name}'. Regenerate to keep the curve and the keys " +
                    "consistent."));
            }
        }

        private void CollectSchemeWarnings(List<EccPipelineWarning> warnings, EccCapability capability)
        {
            if (_activeScheme == null)
            {
                warnings.Add(new EccPipelineWarning(EccPipelineStage.Operation,
                    "No scheme is selected."));
                return;
            }

            switch (capability.Level)
            {
                case EccSupportLevel.Supported:
                    break;
                case EccSupportLevel.EducationalStandIn:
                    warnings.Add(new EccPipelineWarning(EccPipelineStage.Operation,
                        $"'{_activeScheme.Name}' will run as an educational stand-in: {capability.Reason}"));
                    break;
                case EccSupportLevel.NotImplemented:
                case EccSupportLevel.Incompatible:
                    warnings.Add(new EccPipelineWarning(EccPipelineStage.Operation,
                        $"'{_activeScheme.Name}' cannot execute on the current configuration: {capability.Reason}"));
                    break;
            }
        }

        private IReadOnlyDictionary<EccPipelineStage, bool> ComputeStageGating(EccCapability capability)
        {
            bool hasCurve = _curve != null;
            bool hasKeys = _keyState.HasKeys && hasCurve && !_keyState.IsStale(_curve.Name);
            bool canRunOp = hasKeys && capability != null && capability.CanExecute;

            return new Dictionary<EccPipelineStage, bool>
            {
                { EccPipelineStage.Domain,        hasCurve },
                { EccPipelineStage.KeyGeneration, hasCurve },
                { EccPipelineStage.Encoding,      hasKeys },
                { EccPipelineStage.Operation,     canRunOp },
                { EccPipelineStage.Verification,  canRunOp },
            };
        }

        private void RaiseStateChanged()
        {
            StateChanged?.Invoke(this, new EccPipelineStateChangedEventArgs(GetStatus()));
        }
    }
}
