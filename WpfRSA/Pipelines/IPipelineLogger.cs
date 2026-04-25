using System;
using System.Collections.Generic;

namespace WpfRSA.Pipelines
{
    /// <summary>
    /// Structured logging surface for every crypto pipeline (ECC today;
    /// PQC / pairing / RSA pipelines in the future). Addresses ECC audit
    /// item 14 ("tag every line with the stage it belongs to") and the
    /// expansion plan's requirement that every new scheme emit tagged log
    /// lines via a single abstraction.
    ///
    /// The logger is intentionally tiny so any scheme / engine / UI host
    /// can implement it without pulling a logging framework in. The
    /// MainWindow adapter in WpfRSA.PipelineLogSink renders into the
    /// existing TextBoxWorking; a future structured log window can
    /// replace that sink without touching any call site.
    ///
    /// Per project spec (MATTSTEPHENS-SPEC.md) there is no silent fallback:
    /// callers always specify a stage + kind. "Info", "Warning", "Error"
    /// are explicit values, not defaults.
    /// </summary>
    public interface IPipelineLogger
    {
        void Emit(PipelineLogEntry entry);
    }

    /// <summary>Severity / semantic class of a pipeline log entry.</summary>
    public enum PipelineLogKind
    {
        Info,
        Warning,
        Error,

        /// <summary>
        /// Real cryptographic material (key, signature component, ciphertext).
        /// Flagged separately so the UI can style it monospace / copyable /
        /// optionally redactable.
        /// </summary>
        KeyMaterial,

        /// <summary>
        /// ASCII / structured diagram payload meant to be rendered in a
        /// collapsible expander rather than inline in the rolling log.
        /// </summary>
        Diagram,

        /// <summary>
        /// A step inside an educational walkthrough (e.g. "Round 3 of 24").
        /// Useful for collapsing repetitive sequences in the UI.
        /// </summary>
        Step,
    }

    /// <summary>One structured log record, immutable.</summary>
    public sealed class PipelineLogEntry
    {
        public DateTime Timestamp { get; }
        public string Pipeline { get; }
        public string Stage { get; }
        public PipelineLogKind Kind { get; }
        public string Message { get; }
        public IReadOnlyDictionary<string, string> Data { get; }

        public PipelineLogEntry(
            string pipeline,
            string stage,
            PipelineLogKind kind,
            string message,
            IReadOnlyDictionary<string, string> data = null)
        {
            if (string.IsNullOrEmpty(pipeline)) throw new ArgumentException("pipeline is required", nameof(pipeline));
            if (string.IsNullOrEmpty(stage)) throw new ArgumentException("stage is required", nameof(stage));
            Timestamp = DateTime.Now;
            Pipeline = pipeline;
            Stage = stage;
            Kind = kind;
            Message = message ?? string.Empty;
            Data = data;
        }

        /// <summary>
        /// Canonical tagged string form: <c>[PIPELINE][STAGE][KIND] message</c>.
        /// Used by the simple text sinks until a structured log window lands.
        /// </summary>
        public string ToTaggedLine()
        {
            return $"[{Pipeline}][{Stage}][{Kind}] {Message}";
        }
    }

    /// <summary>
    /// Convenience helpers so call sites stay terse. Usage:
    ///     logger.Info("ECC", "KeyGeneration", "Generated secp256k1 key via BouncyCastle.");
    /// </summary>
    public static class PipelineLoggerExtensions
    {
        public static void Info(this IPipelineLogger log, string pipeline, string stage, string message)
            => log?.Emit(new PipelineLogEntry(pipeline, stage, PipelineLogKind.Info, message));

        public static void Warn(this IPipelineLogger log, string pipeline, string stage, string message)
            => log?.Emit(new PipelineLogEntry(pipeline, stage, PipelineLogKind.Warning, message));

        public static void Error(this IPipelineLogger log, string pipeline, string stage, string message)
            => log?.Emit(new PipelineLogEntry(pipeline, stage, PipelineLogKind.Error, message));

        public static void Key(this IPipelineLogger log, string pipeline, string stage, string label, string hexOrBase64)
            => log?.Emit(new PipelineLogEntry(pipeline, stage, PipelineLogKind.KeyMaterial,
                $"{label} = {hexOrBase64}"));

        public static void Step(this IPipelineLogger log, string pipeline, string stage, string message)
            => log?.Emit(new PipelineLogEntry(pipeline, stage, PipelineLogKind.Step, message));
    }

    /// <summary>
    /// Default text sink — formats each entry via <see cref="PipelineLogEntry.ToTaggedLine"/>
    /// and hands it to the supplied delegate. The MainWindow adapter instantiates this
    /// with AppendToWorking so the existing TextBoxWorking receives every structured
    /// entry unchanged (audit item 14 ships immediately) and a richer sink can replace
    /// it later without churn.
    /// </summary>
    public sealed class DelegatePipelineLogger : IPipelineLogger
    {
        private readonly Action<string> _sink;

        public DelegatePipelineLogger(Action<string> sink)
        {
            _sink = sink ?? throw new ArgumentNullException(nameof(sink));
        }

        public void Emit(PipelineLogEntry entry)
        {
            if (entry == null) return;
            _sink(entry.ToTaggedLine());
        }
    }

    /// <summary>
    /// No-op sink. Used as a safe default so pipeline / scheme code can
    /// always assume <c>logger != null</c> without sprinkling null checks.
    /// </summary>
    public sealed class NullPipelineLogger : IPipelineLogger
    {
        public static readonly NullPipelineLogger Instance = new NullPipelineLogger();
        private NullPipelineLogger() { }
        public void Emit(PipelineLogEntry entry) { }
    }
}
