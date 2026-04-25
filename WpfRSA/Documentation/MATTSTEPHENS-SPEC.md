# MattJStephens Engineering Specification

**Version**: 1.8
**Author**: Matt J Stephens
**Date**: 2025
**Scope**: All software authored by Matt J Stephens (MJS Semantic Engineering,
Zasikizec, and future projects)

---

## Preamble

This specification defines the engineering standards for all of my software. It is
a synthesis of principles I developed independently through building real systems
and principles from the NASA Software Engineering Handbook (NASA-HDBK-2203) and
JPL's Power of 10 coding standard (Gerard Holzmann, 2006) that validate, refine,
or extend my own.

Where my principles and NASA's align, I note the convergence. Where mine go further,
I note the extension. Where NASA covers ground I had not, I adopt the principle.
The result is a single, unified standard that is mine -- informed by, but not
subordinate to, any external standard.

This document is the authoritative reference. If copilot-instructions.md or PLAN.md
conflict with this document, this document wins.

---

## Part 1: Memory Architecture

These rules govern all shared state, persistence, and service lifecycle. They are
the foundation. Every other rule assumes these are in effect.

### M1. Single Source of Memory

**All shared runtime state lives on `GlobalContext.Instance`.**

No service or window stores mutable shared state in its own fields. If two windows
or two services need the same data, it lives on GlobalContext. Period.

This is not a convenience pattern. It is the architecture. It makes the system's
memory model inspectable, debuggable, and deterministic. Any developer (or AI) can
find any shared state by looking at one class.

*NASA alignment: JPL Rule 6 (smallest scope). GlobalContext is the deliberate
exception -- it exists because the data genuinely must be shared. Everything else
is local.*

### M2. Single Source of Persistence

**All persistent memory is saved/loaded through methods on GlobalContext.**

Services perform the I/O work but GlobalContext owns the data and the persistence
contract. `SaveOllamaConfig()`, `LoadBenchmarkCorpus()`, etc. The method names
document what persists and where.

### M3. Full Object Notation

**Direct property access everywhere. No accessor functions.**

`_context.BenchmarkCorpus`, never `_context.GetBenchmarkCorpus()`. When code reads
a property, it must be immediately clear that the memory lives on GlobalContext.
No indirection. No hiding. No abstraction for abstraction's sake.

*NASA alignment: JPL Rule 9 (limit indirection). One level of reference, always.*

### M4. Validate Before Use, Never Fallback

**Do not create fallback constructors that silently construct dependencies.**

If a required object is null, that is a bug to surface, not a condition to silently
handle. Prefer try-catch over undetermined failures. Never let a model constructor
crash the application. Validate that required state exists before using it. If
`BenchmarkCorpus` is null, call `EnsureCorpusLoaded()` explicitly.

*NASA alignment: NASA-HDBK-2203 fault containment. A fault that is contained but
invisible is a liability, not a feature.*

### M5. Services Are Created Once

**All stateful services are instantiated in the GlobalContext constructor, in
dependency order. No lazy initialisation.**

No `if (x == null) x = new X()` pattern. The service graph is fully wired at
startup. This makes the dependency order explicit, inspectable, and deterministic.

*NASA alignment: JPL Rule 3 (no heap allocation after init). The .NET adaptation:
services are the "heap objects" that must exist before work begins.*

### M6. Temporary Side-Effects Must Be Restored

**When a service temporarily mutates GlobalContext state, it must restore the
original values in a `finally` block.**

This prevents state leakage between operations. The system must return to a known
state after every operation, whether it succeeds or fails.

### M7. Shared State vs Operational Artifacts

Not all file I/O is shared state. The distinction:

| Category | Examples | Rule |
|---|---|---|
| **Shared state** | OllamaConfig, BenchmarkCorpus, WorkspaceConfig | MUST persist through GlobalContext methods |
| **Operational artifacts** | Cached pages, generation snapshots, champion files, reports | Services may write directly |
| **Window-local state** | EvolutionWindow._experiment, GenomeEditorWindow._genome | Acceptable for window lifetime |

The test: "Would a second window or a different service need to read this same data
at runtime?" If yes, it belongs on GlobalContext. If no, it is an operational artifact.

### M8. Cross-Application Architecture

All of my apps use the same GlobalContext singleton pattern. This is a deliberate
design philosophy, not an implementation detail.

When designing shared libraries or cross-app features:
- The shared library MUST NOT create its own singleton or static state.
- The shared library MUST NOT reference any app's GlobalContext directly.
- Shared services use constructor injection. Each app's GlobalContext creates and
  owns the shared service instances.
- The GlobalContext pattern is the architecture. It is not a problem to work around.

### M9. UI Reflects GlobalContext (Reactive Dashboard)

GlobalContext is the single source of truth. The UI must reflect it at all times.
When a GlobalContext property changes (Graph, WorkspaceConfig, OllamaConfig, etc.),
any visible UI that displays that data must update. The mechanisms:

1. **PropertyChanged handler in MainWindow** must respond to all displayed properties,
   not just StatusMessage. At minimum: Graph, WorkspaceConfig, CurrentFilePath.
2. **Every tool window that mutates GlobalContext state** must trigger a dashboard
   refresh when it closes. This means `RefreshDashboard() + UpdateStatusBar()` after
   every `ShowDialog()` call, not just `UpdateStatusBar()`.
3. **Workspace switch must reload all persisted state** from the new workspace:
   graph, OllamaConfig, ParsingConfig, EngineConfig. A workspace switch without
   state reload leaves GlobalContext pointing at stale data from the old workspace.
4. **No stale UI.** If the user can see it, it must be current. A dashboard showing
   node count from the old workspace after switching to a new workspace is a bug.

---

## Part 2: Defensive Engineering

These rules govern code quality at the statement level. They are derived from my
own experience building systems that must not fail silently, refined by alignment
with NASA-HDBK-2203 and JPL's Power of 10.

### D1. No Recursion

**No method may call itself directly or indirectly.**

All graph traversals, tree walks, and search algorithms must use iterative
approaches (explicit stack/queue). This prevents stack overflow and makes
worst-case execution time analysable.

*Origin: JPL Rule 1. Adopted because it is correct.*

### D2. Bounded Loops

**Every loop must have a provable upper bound on iterations.**

`for` loops bounded by collection size are acceptable. `while` loops must include
an explicit max-iteration guard:

```csharp
int maxIter = knownUpperBound;
int iter = 0;
while (condition && iter++ < maxIter) { ... }
```

BFS/DFS traversals using `while (queue.Count > 0)` must include a cap based on
graph size (e.g., `Nodes.Count * 2`). Stream readers (`while (line = ReadLine())`)
are exempt because they are bounded by the stream's finite length.

*Origin: JPL Rule 2. Adopted because unbounded loops are a class of bug I have
encountered and this eliminates them.*

### D3. Function Length Limit

**No method exceeds 60 lines of logic** (excluding blank lines, braces, and
single-line comments).

Methods that exceed this limit must be decomposed into named sub-methods. This
makes code reviewable, testable, and fits on a single screen.

Exceptions: auto-generated XAML code-behind event wiring, and data-mapping methods
(e.g., JSON field-by-field mapping) where splitting would reduce clarity rather
than improve it.

*Origin: JPL Rule 4. Adopted because long methods are where bugs hide.*

### D4. Assertions at Invariant Points

**Methods that guard critical invariants include `Debug.Assert()` calls verifying
preconditions, postconditions, and range invariants.**

Assertions are high-value at **boundary and decision points** -- service entry,
pipeline stage transitions, algorithm preconditions, config validation, and
post-computation range checks. They are low-value (noise) on trivial property
getters, simple delegation methods, event wiring, and one-line helpers where the
invariant is self-evident from the code.

The goal is reliability, not coverage density. An assertion that catches a real
invariant violation at a pipeline entry point is worth a hundred assertions that
verify obvious truths in leaf methods. Assertions must never be added mechanically
to meet a count -- each one must document a belief that, if violated, indicates a
real bug.

**Where to assert (high-value):**
- Pipeline entry points: genome not null, document has text, config in bounds
- Service method preconditions: collection not empty, index in range
- Post-computation invariants: score in [0,1], count >= 0, result not null
- State transitions: status changed, collection modified as expected

**Where NOT to assert (noise):**
- Property getters and setters
- Simple delegation methods (one method calling another)
- XAML event handlers that just call a service method
- Data-mapping methods where the type system already enforces correctness

Assertions are:

- **Complementary to null checks** -- a null check handles an expected edge case;
  an assertion verifies an invariant that should never be violated.
- **Active in Debug builds, compiled out in Release** -- zero runtime cost in
  production.
- **Documentation** -- they tell the next developer (or future me) what I believed
  was true when I wrote the code.
- **Machine-checkable** -- unlike comments, they fail loudly when violated.

```csharp
using System.Diagnostics;

Debug.Assert(entityCount >= 0, "Entity count cannot be negative");
Debug.Assert(score >= 0.0 && score <= 1.0, "Score out of normalised range");
```

**Amendment (v1.8) -- Debug.Assert is forbidden in interactive WPF code paths.**
Under the default Windows assertion handler, `Debug.Assert` opens a modal dialog,
which violates the no-dialogs rule (every message must route to the in-window
debug TextBox or pinned working log). In WPF projects (Cipher / WpfRSA and any
future WPF app) the equivalent invariant guard is:

```csharp
if (!(score >= 0.0 && score <= 1.0))
    throw new InvalidOperationException("Score out of normalised range");
// caller's try/catch -> LogError(...) -> TextBoxDebug / TextBoxWorking
```

This preserves JPL Rule 5's intent (machine-checkable invariant documentation
that fails loudly on violation) while routing the failure through the same
logging surface as every other diagnostic. Console / service tier code outside
the UI process may continue to use `Debug.Assert` where no dialog handler is
attached.

*Origin: JPL Rule 5, adapted.
per module. In a WPF application with 400+ methods (many trivial event handlers
and property accessors), a blanket "2 per method" target produces noise rather
than signal. The adapted rule preserves JPL's intent (machine-checkable invariant
documentation) while focusing instrumentation where bugs actually hide: at
boundary crossings and state transitions.*

### D5. No Silent Exception Swallowing

**Every `catch` block must log, propagate, or return a typed error.**

Acceptable patterns:
```csharp
catch (Exception ex) { Debug.WriteLine("Non-critical: " + ex.Message); }
catch (Exception ex) { progressCallback?.Invoke("Warning: " + ex.Message); return default; }
catch (Exception ex) { throw new InvalidOperationException("Context: " + detail, ex); }
```

Unacceptable patterns:
```csharp
catch (Exception) { }
catch (Exception) { return null; }
catch (Exception) { // Skip }
```

A fault that is contained but invisible is worse than a fault that crashes, because
the crash gets fixed and the invisible fault accumulates.

*Origin: NASA-HDBK-2203 fault containment, refined by my own experience debugging
systems where errors vanished into silent catches.*

### D6. Check All Return Values

**Every non-void function call must have its return value checked.**

No fire-and-forget patterns. Async methods must be awaited. OllamaService
responses must check `.Success` before accessing data. If a return value is
deliberately unused, it must be assigned to a discard with a comment.

*Origin: JPL Rule 7. Already substantially compliant in my code.*

### D7. Compile Clean

**The project must build with zero errors and zero warnings.**

Goal: `TreatWarningsAsErrors` in the .csproj. Every build must be verified clean.
A warning is a bug that the compiler is too polite to call a bug.

*Origin: JPL Rule 10. Already substantially compliant.*

### D8. Cancellation Support

**Every long-running async operation must check `_context.OperationToken`
between stages. The CancellationToken is shared runtime state and lives on
GlobalContext (M1). It is never passed as a parameter.**

The user must always be able to cancel an operation. The system must not hold the
UI hostage. Cancellation checks should occur between pipeline stages, between
chunk iterations, and between generation loops -- never inside a single LLM call
(that is the HTTP client's job).

This complements O1 (continuous progress). Together they mean: the user always
knows what is happening, and can always stop it.

The cancellation lifecycle is three methods on GlobalContext:

- `BeginOperation()` -- creates a fresh CancellationTokenSource. Called by windows
  at the start of any user-initiated long-running operation.
- `CancelOperation()` -- cancels the current operation. Called by Cancel buttons
  and window Close handlers.
- `OperationToken` -- the current token. Read by services directly via
  `_context.OperationToken`. Never accepted as a method parameter.

```csharp
// Window: start an operation
_context.BeginOperation();
await _pipelineExecutor.EvaluatePopulationAsync(population, doc, config, progressCb);

// Window: cancel an operation
_context.CancelOperation();

// Service: check cancellation (reads GlobalContext directly -- no parameter)
public async Task<List<ScoredRun>> EvaluatePopulationAsync(
    List<PipelineGenome> population,
    ScrapedDocument document,
    GeneticAlgorithmConfig gaConfig,
    Action<int, int, string> progressCallback)
{
    for (int i = 0; i < population.Count; i++)
    {
        _context.OperationToken.ThrowIfCancellationRequested();
        progressCallback?.Invoke(i + 1, population.Count, "evaluating...");
        await ExecuteAsync(population[i], document, gaConfig, msg => { });
    }
}
```

The M1 test: "Would a second window or a different service need to read this
same data at runtime?" For the CancellationToken, the answer is unambiguously
yes -- MainWindow, EvolutionWindow, LlmParsingService, PipelineExecutor,
BenchmarkCorpusService, and every other service with a loop all need the same
token. Therefore it lives on GlobalContext. Passing it as a parameter violates
M1 and creates the exact class of bug (forgotten parameter, incomplete
threading) that M1 exists to prevent.

*Origin: My own. NASA's flight software does not have a "Cancel" button. Mine does.
The original D8 (v1.1) correctly identified the need but prescribed a parameter-
passing pattern that contradicted M1. This revision (v1.4) corrects the
implementation guidance to align with the foundational architecture.*

### D9. No Hardcoded Bounds

**Every numeric limit that governs iteration bounds, retry counts, or algorithm
caps must be configurable through `GlobalContext.EngineConfig`, never hardcoded
in service code.**

A bounded loop (D2) is only as good as its bound. A hardcoded `maxIter = 50`
is an arbitrary assumption baked into the binary. If the user encounters a graph
that needs 200 iterations, or a DOM with 500,000 nodes, they must be able to
adjust the limit without touching code.

The rule:
- Loop bounds that depend on data size (e.g., `Nodes.Count * multiplier`) read
  the multiplier from `EngineConfig.GraphTraversalMultiplier`.
- Fixed retry caps (e.g., random selection attempts) read from
  `EngineConfig.RandomSelectionMaxAttempts`.
- Algorithm iteration limits (e.g., K-means) read from the corresponding
  `EngineConfig` property.
- Constructor defaults in `EngineConfig` set sensible starting values. The user
  can override all of them via UI, and overrides persist across sessions via
  `GlobalContext.SaveEngineConfig()` / `LoadEngineConfig()`.

The implementation test: if the user wants to change any loop bound, they can
do it from the UI without recompiling. If they close the app and reopen, the
value is still set to what they chose.

**Allowed**: data-driven bounds that are inherently correct, such as
`totalPop + 1` for culling loops or `text.Length` for character scanning.
These do not need EngineConfig because the data itself is the bound.

*Origin: My own. NASA's bounds are set by analysis and do not change at runtime.
My system is exploratory -- the user must be able to tune the machine.*

### D10. Descriptive, Self-Identifying Names

**Every variable must describe what it is, not what it does generically.**

Loop counters and their bounds must identify the operation they govern. The
name must answer "what am I counting?" without reading the surrounding code.

Forbidden:
```csharp
int maxIter = nodes.Count * 2;
int iter = 0;
while (condition && iter++ < maxIter) { ... }
```

Required:
```csharp
int maxBfsSteps = nodes.Count * traversalMultiplier;
int bfsStep = 0;
while (condition && bfsStep++ < maxBfsSteps) { ... }
```

The principle extends beyond loop counters. Any variable whose name requires
reading the surrounding code to understand is mis-named. `maxIter` could mean
anything. `maxPropagationSteps` means exactly one thing.

This is not pedantry. It is the difference between code that can be audited by
reading it and code that must be reverse-engineered by running it. In a codebase
with 40+ services and 400+ methods, generic names are a maintenance liability.

*Origin: My own. NASA mandates "meaningful names" (NASA-STD-8739.8) but does
not prescribe a rule this specific. I do, because I have debugged code where
`iter` meant five different things in five different methods.*

---

## Part 3: Observability

These rules govern the human experience of using the software. They are entirely
my own -- NASA does not build desktop applications with debug TextBoxes. But the
principle (the operator must always know what the system is doing) is shared with
mission control philosophy.

### O1. Continuous Progress Feedback

**The user must NEVER be left staring at a frozen UI.**

Every operation that takes more than 1-2 seconds must show:
1. What is happening now (stage name, chunk number, pass name)
2. How far through (X / N, percentage, or progress bar)
3. How long it has been (elapsed time)
4. How long is left (estimated time remaining)

Users assume the app is broken if they see no updates for more than a few seconds.

### O2. Debug Log TextBox in Every Window

**Every window that performs any operation must include a dark-themed, read-only,
scrollable, copyable TextBox for debug/progress output.**

XAML pattern:
```xml
<TextBox x:Name="DebugLog" IsReadOnly="True" AcceptsReturn="True"
         TextWrapping="Wrap" Height="140" VerticalScrollBarVisibility="Auto"
         FontFamily="Consolas" FontSize="11"
         Background="#FF1E1E1E" Foreground="#FF88CC88"
         BorderThickness="1" BorderBrush="#FF333333"/>
```

Code-behind pattern: `StringBuilder _logBuilder`, `Log(string)` method that
timestamps, appends, caps at 300 lines, sets `DebugLog.Text`, calls `ScrollToEnd()`.

Never use a TextBlock for progress. It cannot be selected or copied.

### O3. Log Everything That Matters

Every debug log must include:
- Stage entry/exit
- Per-chunk / per-individual progress
- Config values at start (model, temperature, endpoint)
- Errors with context
- Elapsed time per stage
- Final summary with counts

---

## Part 4: Philosophical Architecture

These principles are uniquely mine. They define not just how the software is built
but why it is built the way it is. No external standard covers this ground.

### P1. The Three Pillars

Every concept in the system is understood through three philosophical lenses:

| Pillar | Question | Implementation |
|---|---|---|
| **Epistemology** | How do we know this? | Source URL, confidence score, verification status, extraction provenance |
| **Ontology** | How do we categorise this? | Type, category, tags, JSON-LD vocabulary, parent categories |
| **Semantics** | How does this relate to other things? | Links (subject-predicate-object triples), weights, link types |

These are not abstract ideas. They are the data model. Every `ConceptNode` has
`Epistemology`, `Ontology`, and `Links` (semantics) as concrete fields.

### P2. Deeper Philosophical Layers

Beyond the three pillars, additional philosophical frameworks provide engineering
value:

| Layer | Question | Implementation |
|---|---|---|
| **Mereology** | What is this part of? | Parent-child relationships, composition vs aggregation |
| **Teleology** | What is the purpose of this? | Scoring dimensions, fitness functions, goal-oriented extraction |
| **Metaphysics** | What is essential vs accidental? | Required fields vs optional fields, modal status |
| **Provenance** | Who created this and when? | Audit trail, version history, method of creation |

### P3. The Synthesis Principle

**New ideas emerge from combining existing ones. The system should embody this
principle in its design philosophy.**

The evolutionary framework (GA, ecosystem, orchestra, CRISPR) is itself a synthesis
of biology, music, and genetic engineering applied to information extraction. The
system discovers knowledge through synthesis, and its architecture reflects that
process. This is not incidental -- it is the point.

### P4. Evolutionary Framework as Universal Tool

The evolutionary framework is not specific to information extraction. It is a
general-purpose optimisation system that can be applied to any domain where:
- Solutions can be encoded as genomes
- Fitness can be measured
- Mutation and crossover produce meaningful variation

The framework must remain separable and exportable. It should be possible to apply
it to discovering new physics, optimising chemical processes, or any other domain
where directed evolution of strategies is valuable.

### P5. Fitness Is a Surface, Not a Number

**A genome's competence is not a single scalar. It is a surface across habitats.**

The `FitnessProfile` maps a genome's performance across all habitat types (Academic,
Encyclopedic, Technical, Narrative, Minimal, etc.). The composite score is the
laminar view -- smooth, comparable, sortable. The per-habitat scores are the
turbulent view -- revealing specialisation, weakness, and niche identity.

Both views are true. Neither is sufficient alone. A genome with composite 0.72
might be a mediocre generalist or a brilliant specialist with one weakness.
The surface tells you which.

This principle extends beyond extraction. Any domain where performance varies
across contexts benefits from surface-based fitness rather than scalar fitness.

### P6. Coevolutionary Arms Race

**The test material evolves alongside the pipelines.**

Standard benchmarks are static. Static benchmarks reward overfitting. The
coevolutionary system maintains two evolving populations:

- **Population 1 (pipelines)**: the strategies being optimised
- **Population 2 (test pages)**: the challenges they face

Hard pages that pipelines struggle with are preserved and replicated. Easy pages
are culled and replaced by new discoveries. This creates an arms race: the test
material gets harder, which forces the pipelines to get better, which raises the
bar for what counts as "hard."

The result is robustness, not benchmark gaming. A pipeline that survives
coevolutionary pressure can handle content it has never seen before.

### P7. The Hermeneutic Circle

**Understanding the whole requires understanding the parts, and vice versa.**

Gadamer's hermeneutic circle and Frege's compositionality principle are not
abstract philosophy -- they are an engineering technique. The system extracts
knowledge in two ways:

- **Bottom-up**: chunk the document, extract from each chunk, merge results
- **Top-down**: extract from the whole text at once

High agreement between these two views = robust extraction. Low agreement = the
pipeline is sensitive to chunking boundaries, which means its understanding is
fragile.

This is implemented as a zero-LLM-judge scoring dimension. It requires no
external evaluation -- it is a self-consistency check.

### P8. Epistemic Humility

**The system must know what it knows and what it does not.**

A pipeline that is confidently wrong is worse than one that is honestly uncertain.
Epistemic humility is measured by calibration: do entities with 90% confidence
actually appear in 90% of ground-truth sets? Do entities found in multiple chunks
have proportionally higher confidence than those found in one?

Well-calibrated confidence is a prerequisite for trustworthy knowledge. An
overconfident system pollutes the knowledge graph with false certainties.
An underconfident system buries real knowledge in noise.

Self-calibration (no external ground truth needed) checks whether multi-occurrence
entities have higher confidence than single-occurrence entities. If they do not,
the pipeline's confidence scoring is uncalibrated.

### P9. Abductive Reasoning

**After extraction, the system reasons about what is MISSING.**

Peirce's abduction -- inference to the best explanation -- is implemented as a
post-extraction analysis phase. The system detects:

- **Co-occurrence gaps**: entities that appear together in many contexts but lack
  a direct link in the graph
- **Analogical gaps**: entity A has links that structurally similar entity B lacks
- **Mereological gaps**: parts exist without a whole, or a whole without expected
  parts

For each gap, the system generates a hypothesis (a proposed link or node), marks
it as `hypothetical`, and records its confidence and reasoning. Future extractions
from different sources can confirm or defeat these hypotheses.

The knowledge graph becomes scientific: it has a theory (its hypotheses) that it
tests against new data. Knowledge is not just accumulated -- it is actively
refined through prediction and falsification.

---

## Part 5: Graph Format Architecture

The graph format is the physical embodiment of the philosophical architecture
(Part 4). It defines how knowledge is stored, exchanged, and reasoned about at
the file level. The design is informed by the JSON Graph Format (JGF) standard
but intentionally exceeds it to support the philosophical layers that JGF has no
concept of.

### G1. Native Format: Philosophically-Typed Graph JSON

The native storage format is a single JSON file containing a `ConceptGraph` with
a `Nodes` array. Each node carries typed philosophical layers as first-class
fields, not generic metadata bags.

```
ConceptGraph
  +-- GraphId, Name, Description, CreatedAt, LastModifiedAt
  +-- Provenance (who created, when, method)
  +-- Extensions (arbitrary key-value)
  +-- Nodes[] (List<ConceptNode>)
        +-- Id, Label, Type, Description, Status
        +-- Epistemology (source, confidence, verified, verifiedBy)
        +-- Ontology (category, parentCategory, jsonLdType, tags)
        +-- Links[] (subject -> predicate -> target triples)
        +-- Mereology (parentId, relationType, isMandatory)
        +-- Teleology (purpose, goal, outcome)
        +-- Metaphysics (essential, accidental, modalStatus, identity)
        +-- Provenance (createdBy, createdAt, modifiedBy, version, method)
        +-- Details[], SystemReferences[], Extensions
```

**Design decisions and rationale:**

| Decision | Rationale |
|---|---|
| Nodes as array, not dictionary | Serialisation order is preserved. Newtonsoft.Json handles this natively. `FindNodeById()` is O(n) but graphs are typically < 10,000 nodes. |
| Links on the node (adjacency list), not flat edge array | Access pattern is always "from this node, what does it connect to?" Adjacency-list is O(1) for that query. |
| Philosophical layers as typed objects, not metadata bags | Type safety. `node.Epistemology.Confidence` compiles and autocompletes. `node.metadata["epistemology"]["confidence"]` does not. |
| `Extensions` dictionary at every level | Schema-agnostic extensibility without breaking parsers. Domain-specific data goes here. |
| Zasikizec alias (`Concepts` key deserialises into `Nodes`) | Cross-application interoperability without format conversion. |
| Status as string, not enum | Both MJS (`active`, `verified`, `hypothetical`, `deprecated`) and Zasikizec (`Seed`, `Growing`, `Blooming`, `Mature`) vocabularies coexist. Unknown values are preserved. |

### G2. JSON-LD Export

The graph can be exported as JSON-LD with Schema.org vocabulary for linked data
interoperability. This is a lossy export -- the full philosophical layers are
mapped to the closest Schema.org equivalents. Import from external JSON-LD
sources is supported with vocabulary alignment.

### G3. JGF Compatibility

The native format is a superset of the JSON Graph Format (JGF) standard. The
mapping is:

| JGF Concept | Native Equivalent |
|---|---|
| `graph.id` | `ConceptGraph.GraphId` |
| `graph.directed` | Always `true` (implicit) |
| `graph.nodes` (dictionary) | `ConceptGraph.Nodes` (array, keyed by `Id`) |
| `graph.edges` (flat array) | `ConceptNode.Links` (adjacency list on each node) |
| `edge.source` | Owning node's `Id` |
| `edge.target` | `ConceptLink.TargetId` |
| `edge.relation` | `ConceptLink.Predicate` |
| `edge.metadata.weight` | `ConceptLink.Weight` |
| `node.metadata` | `ConceptNode.Extensions` + typed philosophical layers |

JGF export/import can be added as an interchange format for external graph tools
(Gephi, Neo4j, D3.js, Cytoscape) without affecting the native format.

### G4. Extensions Namespacing Convention

The `Extensions` dictionary at graph, node, and link levels should use namespaced
keys to separate concerns:

| Namespace | Purpose | Examples |
|---|---|---|
| `viz.*` | Visualisation properties | `viz.color`, `viz.x`, `viz.y`, `viz.shape` |
| `data.*` | Domain-specific properties | `data.salary`, `data.formula`, `data.doi` |
| `stats.*` | Computed metrics | `stats.centrality`, `stats.pagerank`, `stats.degree` |

This convention is recommended, not enforced. Unknown keys are always preserved.

### G5. Edge Semantics

Edges are directed subject-predicate-object triples. The predicate vocabulary is
open (any string is valid) but two canonical vocabularies are recognised:

**MJS vocabulary**: `relatedTo`, `isPartOf`, `contains`, `causes`, `isA`,
`broader`, `narrower`, `sameAs`, `derivedFrom`

**Zasikizec vocabulary**: `RelatedTo`, `Requires`, `EnabledBy`, `Generalises`,
`Specialises`, `ComposedOf`, `InspiredBy`, `Contradicts`, `Extends`, `ProvedBy`,
`DisprovedBy`, `DualOf`, `Implements`, `Supports`, `Verifies`

Both vocabularies coexist. Cross-vocabulary links are valid. Predicate matching
is case-insensitive.

### G6. Cross-Graph References

Links can reference nodes in other graphs via `ConceptLink.TargetGraphId`. When
non-null, the full reference is `{TargetGraphId}#{TargetId}`. This enables
federated knowledge across multiple graph files and multiple applications.

### G7. Hyperedges (Future)

The current format supports only binary edges (one source, one target). N-ary
relationships (e.g., "A, B, and C all participate in reaction R") can be
modelled as a hub node with binary edges to each participant. Native hyperedge
support may be added if the use case demands it.

---

## Part 6: Code Style

### S1. No Emoji, No Unicode, No Em Dashes

Generated code and text must contain only ASCII characters. Em dashes become double
hyphens. Arrows become `->`. Bullets become `*` or `-`.

**Scope: code and generated text only.** S1 governs what the application *produces*
as source code, comments, UI labels, log messages, and reports. It does not govern
what the application *extracts* from external sources.

**Extracted data is sacrosanct.** When parsing documents, the pipeline encounters
unicode in entity labels (e.g., accented language names like "Aragones"), equation
symbols (integrals, summations, Greek letters), chemical notation, and non-Latin
scripts. This data must be preserved exactly as extracted. The JSON sanitisation
layer converts invalid escape syntax (e.g., JavaScript-style `\u{XXXX}`) to valid
JSON unicode escapes (`\uXXXX` or UTF-16 surrogate pairs) -- it does not destroy
the data. Unicode that arrives as valid JSON or as raw characters passes through
untouched.

**Raw LLM responses for equations and formulas should be cached.** When equation
or reaction extraction is active, the raw LLM response text for each chunk should
be preserved on the extraction result so that downstream processing can re-parse
or audit the original output. Parsed models (`HarvestedEquation`,
`HarvestedReaction`) are the structured view; the raw response is the provenance
record (P1 epistemology). Unicode in LaTeX, MathML, or symbol-heavy output is
especially fragile across parse layers -- the raw cache ensures nothing is lost.

### S2. Existing Libraries First

Use existing libraries whenever possible. Only add new libraries or update versions
if absolutely necessary. Do not reinvent what Newtonsoft.Json, HtmlAgilityPack, or
the .NET standard library already provide.

### S3. Comments Match the File

Do not add comments unless they match the style of other comments in the file or
are necessary to explain a genuinely complex decision. Code should be
self-documenting through naming. Assertions serve as machine-checkable documentation.

### S4. Service Categories

Services fall into two categories:

| Category | Pattern | Examples |
|---|---|---|
| **Stateful services** | Hold `_context = GlobalContext.Instance`. Created once in constructor. | GeneticAlgorithmService, PipelineExecutor, OllamaService |
| **Pure functional services** | No GlobalContext. Stateless. Input -> output. | EnsembleService, ChunkingService, GraphLayoutService |

Both are valid. Pure services are easier to test and reuse. Stateful services are
the integration layer.

### S5. No Magic Numbers in Loop Bounds

**Numeric literals in `while` loop guards are forbidden.** Every loop bound must
trace back to either a data-driven value (collection size, stream length) or a
named property on a configuration object (`EngineConfig`, `GeneticAlgorithmConfig`,
`block.Parameters`, etc.).

This is the code-style consequence of D9 (no hardcoded bounds). D9 says the value
must be configurable. S5 says the code must not contain the literal -- it must
read from the named source.

---

## Part 7: NASA/JPL Alignment Summary

| JPL Rule | My Principle | Status |
|---|---|---|
| 1. No recursion | D1 | Aligned. Already compliant. |
| 2. Bounded loops | D2 | Aligned. Now enforced with explicit guards. |
| 3. No heap after init | M5 (services once at init) | Aligned. .NET adaptation. |
| 4. Function length 60 lines | D3 | Aligned. Being incrementally enforced. |
| 5. 2+ assertions per function | D4 | Adapted from NASA. Focus on high-value invariant points (pipeline entry, service boundaries, post-computation ranges), not mechanical density on trivial methods. |
| 6. Smallest scope | M1 (GlobalContext is the deliberate exception) | Aligned. |
| 7. Check all return values | D6 | Aligned. Already substantially compliant. |
| 8. Minimal meta-programming | (not applicable to C#/WPF) | N/A. No reflection abuse. |
| 9. Limit indirection | M3 (full object notation) | Aligned. One level of reference. |
| 10. Compile clean | D7 | Aligned. Zero errors. Working toward zero warnings. |
| (no NASA equivalent) | D8 (cancellation support) | My own. User can always cancel. |
| (no NASA equivalent) | D9 (no hardcoded bounds) | My own. All loop bounds configurable via EngineConfig. |
| (no NASA equivalent) | D10 (descriptive naming) | My own. NASA mandates "meaningful names" but not this specifically. |

| NASA-HDBK-2203 Principle | My Principle | Status |
|---|---|---|
| Fault containment | D5 (no silent swallowing) | Adopted. Being retrofitted. |
| Deterministic init | M5 + M4 | Aligned. Services wired at startup. |
| Configuration management | M1 + M2 + D9 | Aligned. GlobalContext owns all config. EngineConfig owns all loop bounds. |
| Traceability | O2 + O3 + P1 (epistemology) | Exceeds NASA. Provenance is in the data model. |
| Observability | O1 + O2 | My own. NASA does not build desktop UIs. |

---

## Part 8: What I Bring That NASA Does Not

NASA builds flight software. I build knowledge systems. The overlap is in
engineering discipline. The divergence is in purpose.

| Principle | NASA Coverage | My Extension |
|---|---|---|
| Philosophy-of-language as data model | None | P1, P2 -- epistemology, ontology, semantics as concrete fields |
| Graph format as philosophy embodied | None | G1-G7 -- typed philosophical layers, not metadata bags |
| Evolutionary architecture | None | P4 -- GA, ecosystem, directed evolution as engineering tools |
| Synthesis as design principle | None | P3 -- the system discovers through combining, and its architecture reflects that |
| Fitness as a surface | None | P5 -- competence is a landscape across habitats, not a number |
| Coevolutionary pressure | None | P6 -- test material evolves alongside solutions, preventing overfitting |
| Hermeneutic circle | None | P7 -- bottom-up vs top-down self-consistency as a quality metric |
| Epistemic humility | None | P8 -- the system must know what it does not know |
| Abductive reasoning | None | P9 -- the system predicts what is missing and tests its predictions |
| Observability for humans | Telemetry for operators | O1, O2 -- every window is a mission control console |
| Cancellation support | N/A (no Cancel button in flight software) | D8 -- the user can always stop an operation |
| Non-monotonic reasoning | None | Status fields (active, verified, deprecated, hypothetical) allow knowledge revision |

---

## Part 9: Release & Version Management

These rules govern how MJS applications are versioned, copied, and pushed to
source control. They apply to all MJS projects.

### R1. Folder-Based Version Copies

**Every release version is a full, independent copy of the entire project folder
on disk.**

The canonical version archive is a named folder: `MJS Semantic Engineering 1.0.13`,
`Zasikizec 2.0.4`, etc. This is not a convenience -- it is the versioning system.
Each folder is a complete, self-contained, runnable snapshot.

Do not substitute Git tags, branches, or any other VCS feature for this workflow.
Tags and branches serve their own purposes but do not replace the folder copy.

### R2. One Folder, One Remote Repository

**Each versioned folder maps to its own Git remote repository.**

When a new version folder is created by copying the previous version:

1. Create a new empty repository on GitHub named to match the version
   (e.g., `MJS-Semantic-Engineering-1.0.13`).
2. Update the remote in the new folder:
   ```
   git remote set-url origin https://github.com/MatthewJStephens/<NEW-REPO-NAME>.git
   ```
3. Push:
   ```
   git push -u origin master
   ```

The copied `.git` folder retains the old remote URL. **This must be updated
before the first push.** Failure to do so will result in a push to the wrong
repository or a "repository not found" error.

### R3. No AI or Tool May Override R1

**No AI agent, migration tool, or automated process may replace, skip, or
suggest alternatives to R1.**

If an AI is asked how to handle versioning, it must respect the folder-copy
workflow and provide instructions consistent with R1 and R2. Suggesting
"use Git tags instead" as a replacement violates this rule.

---

## Versioning

This spec evolves as the projects evolve. Changes are documented here.

| Version | Date | Changes |
|---|---|---|
| 1.0 | 2025 | Initial synthesis of existing principles + NASA/JPL alignment |
| 1.1 | 2025 | Added D8 (cancellation support), P5-P9 (fitness surfaces, coevolution, hermeneutic circle, epistemic humility, abductive reasoning). Updated Part 7 table. |
| 1.2 | 2025 | Added Part 5 (Graph Format Architecture): G1-G7 documenting native format, JGF alignment, extensions namespacing, edge semantics, cross-graph references. Renumbered Parts 6-8. |
| 1.3 | 2025 | Added D9 (no hardcoded bounds -- all loop limits configurable via EngineConfig), D10 (descriptive self-identifying variable names), S5 (no magic numbers in loop bounds). Updated Part 7 tables. |
| 1.4 | 2025 | Rewrote D8 (cancellation support) to align with M1. CancellationToken is shared runtime state -- it lives on GlobalContext as OperationToken, read directly by services. Removed parameter-passing pattern that contradicted M1 and caused a real bug (services deep in the call chain never received the token, making operations uncancellable). |
| 1.5 | 2025 | Expanded S1 (no emoji/unicode) to clarify scope: applies to generated code and text only, not to data extracted from external sources. Unicode in entity labels, equation symbols, and non-Latin scripts must be preserved through the parsing pipeline. Added raw LLM response caching principle for equation/reaction extraction provenance. Updated copilot-instructions.md to match. |
| 1.6 | 2025 | Refined D4 (assertions). Replaced blanket "2 per method" density target with signal-over-noise principle: assert at high-value invariant points (pipeline entry, service boundaries, post-computation ranges, state transitions). Do not assert mechanically on trivial getters, delegation methods, or event wiring. JPL's intent is machine-checkable documentation; applied to a 400+ method WPF codebase, a density target produces noise. Updated copilot-instructions.md and PLAN.md to match. |
| 1.7 | 2025 | Added Part 9 (Release & Version Management): R1 (folder-based version copies), R2 (one folder, one remote repository), R3 (no AI may override R1). Codifies the existing folder-copy versioning workflow as spec-level policy across all MJS projects. |
