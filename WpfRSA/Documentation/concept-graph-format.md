# Concept Graph JSON Format — Canonical Specification

**Version**: 3.3
**Supersedes**: v3.2, v3.1, v3.0, v2.3, v2.2, v2.1, v2.0, all prior tessera/harvester format docs
**Last verified against code**: 07/2025 (MJS-SE 1.0.13, Zasakizec post-string-migration)
**Applies to**: Zasakizec, MJS Semantic Engineering, Job Searcher, any future consumer
**Status**: Structure stable since v3.0. Vocabulary and conventions grow over time.
**Zas migration guide**: Section 11 (in this document)
**Stability audit**: Section 12 (in this document)

---

## Revision History

| Version | Change |
|---------|--------|
| 3.3 | **Version numbering fix.** Replaced dishonest `3.0 FINAL` + `3.0+ext` + `3.0+ext2` numbering with honest sequential versions. Calling something FINAL/COMPLETE and then extending it twice is contradictory -- the structure was stable, the spec was not. Rewritten section 12 heading and sections 12.1/12.8 to say what is actually true: the JSON structure is stable since 3.0; vocabulary, conventions, and documentation grow. |
| 3.2 | **URL, source code, and software engineering vocabulary extension.** Added section 14: conventions for storing URLs, source code, file references, media references, and version/commit tracking using Details and Extensions. Expanded section 4 vocabularies: new ConceptCategory values for software engineering (`Class`, `Interface`, `API`, `Service`, `Library`, `Repository`, `DesignPattern`, etc.), new DetailType values (`SourceCode`, `URL`, `ExternalLink`, `Configuration`, `Schema`, `APIEndpoint`, `Diagram`, `CommandLine`, etc.), new Relationship values (`ImplementedIn`, `DocumentedAt`, `InheritsFrom`, `DependsOnPackage`, `HasSourceCode`, etc.), new SystemElementType values (`Class`, `Method`, `Interface`, `API`, `Endpoint`, `Service`, `Database`, `Package`, `Repository`). Added section 8.5 (software engineering domain example). New Extensions namespace conventions: `code:*` for source code metadata, `url:*` for multi-URL references, `media:*` for diagrams/screenshots. No structural format change -- vocabulary and conventions only. |
| 3.1 | **Pipeline analysis extension.** Added section 13: `se:pipelineAnalyses` Extensions-based extension for embedding LLM knowledge distillation pipeline metrics (model, config, per-pass timing, token usage, success rates) into the graph JSON. Uses the Extensions dictionary mechanism from section 12.6 -- no structural format change. Optional, controlled by "Embed pipeline analysis" checkbox. C# model: `PipelineAnalysis.cs` with `PassSummary`. |
| 3.0 | **Structure stable.** Full spec alignment audit (section 12). All philosophical layers from MATTSTEPHENS-SPEC.md verified present in code models. Strings-over-enums confirmed as permanent design decision. Unlimited vocabulary principle documented. Mathematical/scientific content coverage verified (equations, variables, operators, units, reactions, measurements). Stability checklist added (section 12). Added section 0: terminology (tessera/tesserae defined), file identification (`FormatType: "MJS-ConceptGraph"`, `FormatVersion`), and knowledge distillation pipeline provenance (10-pass architecture, evolutionary optimisation, full provenance chain). |
| 2.3 | **Zas enum-to-string migration complete.** Zas has replaced all C# enums (`ConceptCategory`, `ConceptStatus`, `LinkType`, `SystemElementType`, `DetailType`) with plain strings. M2 (enum resilience) is now DONE -- resolved by full string migration rather than `TolerantEnumConverter`. Section 4 updated with strings-over-enums design rationale. Section 11 updated throughout: enum resilience gap resolved, data loss fixed, feature checklist updated. All three apps now use strings for extensible vocabularies. SE code audited (v1.0.12): `ConceptGraph.Merge` now uses domain-qualified identity; `ImportZasHarvest` now reads harvest `Relations` array. |
| 2.2 | **Live audit results.** Added section 11.5 (active data loss: 12 unknown categories, 79 relationship types, 3+ unknown detail types found in tesserae). Added section 11.6 (feature preservation checklist -- all Zas features preserved, broken data fixed by M2). Updated section 4 LinkType vocabulary with full 79-value list from disk audit. Audit signed off. |
| 2.1 | **Zas migration guide.** Added section 11 with gap audit, migration plan, and on-disk file status. Zas is 90% aligned: `Title`, `Relationship`, `Concepts` already canonical. 5 missing Concept fields, 2 missing ConceptLink fields, enum resilience needed. |
| 2.0 | **Breaking revision.** Unified canonical format. ONE format for graph interchange (sections 1-5). Harvester format separated into section 6. Domain examples (food, chemistry, resume) rewritten to use canonical field names. SE internal model moved to section 7 (reference only). |
| 1.2 | Tessera export bug fixed (Domain/ConfidenceScore/SourceUrl/SourceTitle now exported). ConceptLink includes Weight and TargetLabel. |
| 1.1 | Added SE internal model, field mapping, adjudication architecture, homonym handling, enrichment behaviour. |
| 1.0 | Original Zas-only format documentation. |

---

## 0. Terminology and File Identification

### 0.1 Terminology

| Term | Definition |
|------|-----------|
| **Concept Graph** | A JSON file conforming to this spec. Contains nodes (concepts) and edges (links/relationships). The universal data structure across all MJS ecosystem apps. |
| **Tessera** (plural: **Tesserae**) | The Zasakizec name for a concept graph file. Each tessera is a tile of knowledge -- a topic-focused subgraph (e.g., `epistemology.json`, `linguistic-physics.json`). The name comes from mosaic art: each tessera is a small piece that contributes to the whole picture. Tesserae are concept graphs. The terms are interchangeable. |
| **Imaginarium** | The Zasakizec name for the knowledge base folder that contains all tesserae. The Imaginarium IS the graph -- the collection of tessera files together form the full federated knowledge graph. Located at `C:\Zasakizec\Imaginarium\`. See section 0.4 for the federated architecture. |
| **Harvester output** | A raw LLM extraction result (section 6). NOT a concept graph. Uses different field names (`Name` not `Title`, `Relations` not `Links`). Must be promoted to a concept graph before use. |
| **Knowledge Distillation Pipeline** | The multi-pass LLM extraction system in MJS-SE that generates concept graphs from documents. See section 0.3 for the pipeline architecture. |

### 0.2 File Identification

Every concept graph file SHOULD include `FormatType` and `FormatVersion` at the
root level. These fields allow any consumer to identify the file as a concept
graph and know which spec version it was written against.

```json
{
  "FormatType": "MJS-ConceptGraph",
  "FormatVersion": "3.3",
  "GraphId": "core-architecture",
  ...
}
```

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `FormatType` | string | Recommended | Always `"MJS-ConceptGraph"`. Distinguishes from other JSON files. |
| `FormatVersion` | string | Recommended | Spec version (currently `"3.3"`). |

**Backward compatibility**: Old files without `FormatType`/`FormatVersion`
deserialise with defaults (`"MJS-ConceptGraph"`, `"3.3"`). Consumers should
not reject files that lack these fields -- they should treat them as legacy
concept graphs. Files with older `FormatVersion` values (`"3.0"`, `"3.1"`,
`"3.2"`) are structurally identical and load without issue.

**How to identify a concept graph file without these fields**: Look for the
presence of `GraphId` + (`Concepts` or `Nodes`) at the root level. If both
are present, it is almost certainly a concept graph. The `FormatType` field
makes this detection unambiguous.

**File extensions**: `.json` is the primary extension for all concept graph
files. Apps MAY also recognise `.tessera` as an alternative extension for
concept graph files. The `.tessera` extension makes file type unambiguous in
file explorers and OS-level file associations, while `.json` preserves
compatibility with JSON tooling (editors, formatters, validators, syntax
highlighting).

Both extensions contain identical JSON content conforming to this spec.
Apps should accept either extension on import. On export, the user chooses.

Recommended naming conventions:
- SE: `knowledge_graph.json`, `graphs/*.json`
- Zas Imaginarium: `*.json` or `*.tessera` (each file is one tessera)
- Exported for sharing: `{name}.tessera` or `{name}_graph.json`

### 0.3 Knowledge Distillation Pipeline (How Graphs Are Generated)

Concept graphs in MJS-SE are generated by a **multi-pass LLM knowledge
distillation pipeline**. This is the core technology. The pipeline:

1. **Scrapes** a document (web page, PDF, plain text)
2. **Chunks** the document using a configurable strategy (HeadingBased,
   SlidingWindow, or Hybrid)
3. **Extracts** entities and relationships from each chunk via LLM (Ollama)
   using structured JSON prompts
4. **Classifies** extracted entities into categories via LLM
5. **Scores** the extraction using 7+ teleological dimensions (no LLM needed
   for most dimensions)
6. **Ingests** the scored extraction into the concept graph, merging with
   existing nodes via domain-qualified identity

**The pipeline is evolvable.** MJS-SE includes a genetic algorithm that
evolves pipeline configurations (genomes) to optimise extraction quality.
Each genome encodes: chunking strategy, chunk size, temperature, number
of passes, scoring weights, prompt style, and more. Evolution discovers
optimal configurations for different content types.

**Multi-pass architecture** (up to 10 passes per document):

| Pass | Name | What it extracts |
|------|------|-----------------|
| 1 | Entity + Relationship | Core concepts and their connections |
| 2 | Classification | Category assignment for each entity |
| 3 | Confidence | Confidence scores (optional) |
| 4 | Equation | LaTeX equations, variables, operators |
| 5 | Reaction | Chemical/biological reactions |
| 6 | Temporal | Dated events, temporal ordering |
| 7 | Citation | Bibliographic references |
| 8 | Measurement | Values with units and uncertainty |
| 9 | Language | Multi-language labels, transliterations |
| 10 | Domain detection | Automatic domain classification (no LLM) |

Each pass adds richer data to the same extraction result. The result is then
promoted to concept graph nodes, links, details, and system references.

**Provenance tracking**: Every node records how it was generated:
- `Epistemology.SourceUrl` / `.SourceTitle` -- where the source document came from
- `Epistemology.ExtractionPassName` -- which pass extracted this node
- `Epistemology.ExtractionConfig` -- the pipeline config that generated it
- `Epistemology.SourceChunkText` -- the original chunk text (for re-extraction)
- `Epistemology.GatheredAt` -- when the extraction happened
- `Epistemology.ConfidenceScore` -- extraction confidence 0.0-1.0

This provenance chain means any node in the graph can be traced back to
its source document, the specific chunk of text, the LLM configuration
used, and the time of extraction. The graph is not a black box -- it is
a fully auditable knowledge artifact.

### 0.4 Federated Graph Architecture (Imaginarium)

The MJS ecosystem supports two graph architectures:

**Monolithic** (MJS-SE default): One graph file containing all concepts.
```
C:\MJS Semantic Engineering\graphs\
  knowledge_graph.json        <-- one file = one graph = all concepts
```

**Federated** (Zasakizec default): Many tessera files in a folder. The
folder IS the graph. Each file is a topic-focused subgraph.
```
C:\Zasakizec\Imaginarium\     <-- the Imaginarium folder = the full graph
  core-architecture.json       <-- tessera: architecture concepts
  epistemology.json            <-- tessera: epistemology concepts
  linguistic-physics.json      <-- tessera: linguistic physics concepts
  narrative-dynamics.json      <-- tessera: narrative dynamics concepts
  ...14 more tesserae...
```

The hierarchy:

| Level | Zas Term | SE Equivalent | What it is |
|-------|----------|---------------|-----------|
| **Folder** | **Imaginarium** | `graphs/` folder | The full knowledge base. The graph is the folder. |
| **File** | **Tessera** | `knowledge_graph.json` | One topic-focused subgraph. A `.json` or `.tessera` file. |
| **JSON object** | **Concept** | **Node** | One concept within a tessera. |
| **JSON object** | **Link** (with `Relationship`) | **Link** (with `Predicate`) | One directed edge between concepts. |

**Cross-tessera links**: In the federated model, concepts in one tessera can
link to concepts in another tessera using `TargetGraphId`:

```json
{
  "TargetId": "summation",
  "TargetGraphId": "core-architecture",
  "Relationship": "Implements"
}
```

The full reference is `{TargetGraphId}#{TargetId}` (section 1.3, spec G6).
The `ConceptWorkspace` resolver in Zas resolves these cross-file references
at runtime by loading the target tessera from the Imaginarium.

**Both architectures use the same format.** A monolithic SE graph can be
split into tesserae for Zas (one tessera per source document or per domain).
A Zas Imaginarium can be merged into a single SE graph via `ConceptGraph.Merge()`.
The format is the same; only the file organisation differs.

**Why federated?** In Zas, the Imaginarium grows organically. Each research
session, each agent conversation, each harvester run produces a new tessera.
Topics stay separated. The mosaic grows one tile at a time. Cross-tessera
links create the connective tissue.

**Why monolithic?** In SE, the evolutionary pipeline needs the full graph in
memory for scoring, merge, and analysis. One file is simpler to load, save,
and pass to services.

Both are valid. The format supports both without modification.

---

## 1. Canonical Concept Graph Format

This is the ONE format. All three apps (Zasakizec, MJS-SE, Job Searcher) MUST
read and write this format for concept graph interchange. No alternatives.

### 1.1 Root Object

```json
{
  "FormatType": "MJS-ConceptGraph",
  "FormatVersion": "3.3",
  "GraphId": "core-architecture",
  "Name": "System Architecture Concepts",
  "Description": "Concepts extracted from architecture documentation",
  "CreatedAt": "2025-01-15T10:00:00Z",
  "LastModifiedAt": "2025-01-15T12:30:00Z",
  "LastSaved": "2025-01-15T12:30:00Z",
  "Concepts": []
}
```

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `FormatType` | string | Recommended | Always `"MJS-ConceptGraph"`. See section 0.2. |
| `FormatVersion` | string | Recommended | Spec version. Currently `"3.3"`. See section 0.2. |
| `GraphId` | string | Yes | Unique identifier (slug or GUID) |
| `Name` | string | Yes | Human-readable graph name |
| `Description` | string | No | Free-form description |
| `CreatedAt` | datetime | No | ISO 8601 UTC |
| `LastModifiedAt` | datetime | No | ISO 8601 UTC |
| `LastSaved` | datetime | No | ISO 8601 UTC |
| `Concepts` | array | Yes | Array of Concept objects (section 1.2) |

**`Concepts` is the canonical array key.** SE also accepts `Nodes` on import
(backward compatible) but always writes `Concepts` on export.

### 1.2 Concept Object

```json
{
  "Id": "arch-001",
  "Title": "User-Defined Types Principle",
  "Description": "All operand types are user-defined, enabling extensibility.",
  "Category": "Architecture",
  "Status": "Mature",
  "Tags": ["type system", "extensibility"],
  "Domain": "SoftwareEngineering",
  "DisambiguationContext": "Zasakizec type system design principle",
  "ConfidenceScore": 0.92,
  "SourceUrl": "https://example.com/docs/types",
  "SourceTitle": "Architecture Notes",
  "Priority": 1,
  "CreatedDate": "2024-06-10T12:00:00Z",
  "ModifiedDate": "2024-06-10T12:30:00Z",
  "Links": [],
  "Details": [],
  "SystemReferences": []
}
```

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `Id` | string | Yes | Unique within graph |
| `Title` | string | Yes | **Canonical name field.** SE maps to internal `Label`. |
| `Description` | string | No | Full notes |
| `Category` | string | No | Extensible string (see section 4). Default: `"Concept"` |
| `Status` | string | No | Extensible string (see section 4). Default: `"Seed"` |
| `Tags` | string[] | No | Search/grouping tags |
| `Domain` | string | No | Scientific/knowledge domain. Used for homonym keying (see section 3). Nullable. |
| `DisambiguationContext` | string | No | Clarifying text for homonyms. Nullable. |
| `ConfidenceScore` | double | No | Extraction confidence 0.0–1.0. Nullable. |
| `SourceUrl` | string | No | Where this concept was extracted from. Nullable. |
| `SourceTitle` | string | No | Human-readable source name. Nullable. |
| `Priority` | int | No | 1 = highest. Default: 3 |
| `CreatedDate` | datetime | No | ISO 8601 UTC |
| `ModifiedDate` | datetime | No | ISO 8601 UTC |
| `Links` | array | No | Array of ConceptLink objects (section 1.3) |
| `Details` | array | No | Array of ConceptDetail objects (section 1.4) |
| `SystemReferences` | array | No | Array of SystemReference objects (section 1.5) |

### 1.3 ConceptLink Object

```json
{
  "TargetId": "arch-002",
  "TargetLabel": "Operator Dispatch",
  "Relationship": "RelatedTo",
  "Weight": 1.0,
  "TargetGraphId": null,
  "Note": "Expands on the type system principle."
}
```

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `TargetId` | string | Yes | Target concept Id |
| `TargetLabel` | string | No | Target concept name (denormalised for display) |
| `Relationship` | string | Yes | **Canonical edge verb field.** SE maps to internal `Predicate`. Extensible string (see section 4). |
| `Weight` | double | No | Edge weight. Default: 1.0. Absent JSON deserialises to 1.0 (field initialiser). |
| `TargetGraphId` | string | No | Cross-graph reference. Null for local links. Format: `{TargetGraphId}#{TargetId}`. |
| `Note` | string | No | Free-form annotation |

### 1.4 ConceptDetail Object

```json
{
  "Heading": "Implementation",
  "Content": "Types are registered via OperandTypeManager.",
  "Type": "Notes"
}
```

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `Heading` | string | Yes | Section title |
| `Content` | string | Yes | Free-form text |
| `Type` | string | No | Extensible string (see section 4). Default: `"Notes"` |

### 1.5 SystemReference Object

```json
{
  "ElementType": "Operator",
  "ElementName": "Addition",
  "Note": "Used in type dispatch rules."
}
```

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `ElementType` | string | Yes | Extensible string (see section 4) |
| `ElementName` | string | Yes | Name of referenced system element |
| `Note` | string | No | Free-form annotation |

---

## 2. Import Tolerance

All apps MUST export the canonical format above. All apps SHOULD accept these
alternative field names on import for backward compatibility:

| Canonical field | Also accept on import | Notes |
|----------------|----------------------|-------|
| `Title` | `Label`, `Name`, `name`, `title` | SE harvest files used `Name` |
| `Relationship` | `Predicate`, `predicate` | SE internal field name |
| `Concepts` | `Nodes` | SE internal collection name |
| `Category` | `category`, `type` | Case-insensitive |
| `Domain` | `domain` | Case-insensitive |
| `DisambiguationContext` | `disambiguationContext` | Case-insensitive |

**On export, always use the canonical field names.** No exceptions.

---

## 3. Homonym Handling (Domain-Qualified Identity)

When `Domain` is present, concept identity is `Domain:Title`. Two concepts with
the same Title but different domains are **distinct concepts**, not duplicates:

| Title | Domain | Identity Key | Meaning |
|-------|--------|-------------|---------|
| Stress | Mechanics | `Mechanics:Stress` | Force per unit area |
| Stress | Psychology | `Psychology:Stress` | Mental/emotional strain |
| Ring | Abstract Algebra | `Abstract Algebra:Ring` | Algebraic structure |
| Ring | Jewelry | `Jewelry:Ring` | Circular band |

When `Domain` is absent, identity falls back to `Title` only (backward compatible).

**Import rule**: When matching incoming concepts against existing graph nodes,
use `Domain:Title` as the match key when domain is present. Two concepts with
matching Title but different Domain are NOT duplicates.

**Export rule**: Always include `Domain` on export when the concept has one.

---

## 4. Extensible String Vocabularies

All type/status/category fields are **strings**, not enums. Unknown values MUST
be preserved, never rejected. This allows any app to extend vocabularies without
code changes in the other apps.

**Why strings, not enums (design rationale):**

All three apps (Zasakizec, MJS-SE, Job Searcher) now use plain strings for
category, status, relationship, detail type, and system element type fields.
Zas originally used C# enums with `StringEnumConverter`, which serialised
correctly but threw `JsonSerializationException` on any value not in the enum
(see section 11.5 for the data loss this caused). The ecosystem has converged
on strings for these reasons:

1. **Cross-app extensibility.** SE extracts categories like `Compound`,
   `Catalyst`, `MeasurableQuantity`. Job Searcher uses `Skill`, `Employer`,
   `Cuisine`. Zas agent sessions create `LinguisticAtom`, `NarrativeDynamics`.
   No single enum can anticipate every app's vocabulary. Strings accept all.
2. **Zero-deployment vocabulary growth.** New relationship types (79 on disk
   and counting) or categories appear from LLM extraction and agent sessions
   without any code change, recompile, or redeployment.
3. **Round-trip safety.** A string value written by SE is read back identically
   by Zas. No mapping, no fallback, no `Other` bucket, no information loss.
4. **Simpler code.** No `TolerantEnumConverter`, no `[OnDeserialized]` fixups,
   no `Extensions["zas:originalCategory"]` stashing. Just `string` properties
   with direct comparison.
5. **UI still works.** Zas UI features that depended on enums (category filters,
   colour coding, `GetStatusIcon()`, `GetCategoryLabel()`) work on strings via
   dictionary lookups or switch-on-string. No loss of functionality.

**This is the canonical design decision for all MJS ecosystem apps.** Do not
introduce enums for extensible vocabulary fields. Use strings.

### ConceptCategory

Zas vocabulary: `PureMath`, `AppliedMath`, `Physics`, `AlgebraicStructure`,
`Operator`, `OperandType`, `Identity`, `Algorithm`, `Visualisation`, `Conjecture`,
`Axiom`, `Meta`, `UI`, `Architecture`, `Process`, `Phase`, `Goal`, `Test`,
`Analysis`, `Proposal`.

SE also uses: `Concept`, `MeasurableQuantity`, `Method`, `Criterion`, `Person`,
`MathematicalStructure`, `Compound`, `Element`, `Reaction`, `Catalyst`.

Job Searcher also uses: `Skill`, `Employer`, `Project`, `Education`,
`Certification`, `Award`, `Ingredient`, `Recipe`, `Utensil`, `Cuisine`.

Software engineering (cross-app): `Class`, `Method`, `Function`, `Interface`,
`API`, `Service`, `Library`, `Framework`, `Package`, `Repository`, `Module`,
`Namespace`, `DesignPattern`, `Configuration`, `Endpoint`, `Schema`, `Database`,
`Table`, `Column`, `ErrorType`, `Exception`, `Protocol`, `Standard`,
`Specification`, `Tool`, `Platform`, `Language`, `Runtime`, `Middleware`,
`Component`, `Microservice`, `Pipeline`, `Workflow`, `Script`, `Template`,
`Snippet`, `Bookmark`.

### ConceptStatus

Zas: `Seed`, `Growing`, `Blooming`, `Mature`, `Implemented`, `Archived`.
SE: `active`, `verified`, `hypothetical`, `deprecated`.
Both vocabularies accepted by all apps.

### LinkType (Relationship)

Zas original 15 (still valid, now just strings among many): `RelatedTo`,
`Requires`, `EnabledBy`, `Generalises`, `Specialises`, `ComposedOf`,
`InspiredBy`, `Contradicts`, `Extends`, `ProvedBy`, `DisprovedBy`, `DualOf`,
`Implements`, `Supports`, `Verifies`.

Zas tesserae on disk use **79 distinct relationship strings** (audit 2025). This
is the canonical vocabulary across all apps. Unknown values MUST be preserved:

`RelatedTo`, `Requires`, `EnabledBy`, `Generalises`, `Specialises`, `ComposedOf`,
`InspiredBy`, `Contradicts`, `Extends`, `ProvedBy`, `DisprovedBy`, `DualOf`,
`Implements`, `Supports`, `Verifies`, `IsA`, `PartOf`, `Causes`, `DependsOn`,
`Constrains`, `AnalogousTo`, `ApproximationOf`, `MeasuredBy`, `DefinedAs`,
`Produces`, `NamedAfter`, `HasVariable`, `HasReactant`, `HasProduct`,
`HasCatalyst`, `ParticipatedIn`, `ConsequenceOf`, `SameAs`, `UsedIn`,
`CompletedAt`, `UsedSkill`, `IngredientIn`, `HasIngredient`, `UsesMethod`,
`RequiresUtensil`, `ReactantIn`, `ProductOf`, `HasSubatomicPart`,
`HasForceCarrier`, `ExhibitsSymmetry`, `HasVirtualParticle`, `ComposesMolecule`,
`ComposesCompound`, `ComposesStory`, `ComposesMeme`, `ComposesMyth`,
`ComposesParadigm`, `HasNarrativeStructure`, `HasAffectDimension`,
`HasMaslowDimension`, `HasPhenomenon`, `HasAtomicDimension`, `Mediates`,
`Breaks`, `Conserves`, `Carries`, `Binds`, `Generates`, `Decays`, `Fuses`,
`Inhibits`, `Catalyses`, `Transforms`, `Encodes`, `Decodes`, `Translates`,
`Defines`, `References`, `Contains`, `Precedes`, `Follows`, `ParallelTo`,
`OrthogonalTo`, `DualTo`, `InverseOf`, `Approximates`, `Measures`,
`HasProperty`, `HasDimension`, `HasUnit`, `HasScale`.

SE also uses: `relatesTo`, `isPartOf`, `causes`, `hasVariable`, `hasReactant`,
`hasProduct`, `hasCatalyst`, `participatedIn`, `consequenceOf`, `sameAs`, `supports`.

Software engineering (cross-app): `ImplementedIn`, `DocumentedAt`, `HostedAt`,
`ForkedFrom`, `HasAPI`, `HasEndpoint`, `ImportedBy`, `ExportsTo`, `CallsMethod`,
`InheritsFrom`, `ImplementsInterface`, `DependsOnPackage`, `ConfiguredBy`,
`DeployedTo`, `TestedBy`, `VersionOf`, `TaggedAs`, `WrittenIn`, `WrapsLibrary`,
`HasSchema`, `MigratedFrom`, `HasSourceCode`, `HasDocumentation`, `LinksTo`,
`ReferencesUrl`, `HasDiagram`, `HasScreenshot`, `HasRepository`, `HasLicense`,
`InstantiatedBy`, `OverriddenBy`, `ThrowsException`, `CatchesException`,
`ReturnsType`, `AcceptsParameter`.

### SystemElementType

`Operator`, `OperandType`, `Expression`, `Equation`, `Reaction`, `Event`,
`Window`, `UI`, `Helper`.

Software engineering: `Class`, `Method`, `Interface`, `API`, `Endpoint`,
`Service`, `Database`, `Table`, `Package`, `Repository`, `Pipeline`, `Script`,
`ConfigFile`, `Schema`, `Queue`, `Cache`.

### DetailType

`Notes`, `Formula`, `Pseudocode`, `Example`, `Question`, `Reference`, `Harvest`,
`Derivation`, `Proof`, `Observation`, `Temporal`, `Measurement`, `Transliteration`.

URL and source code: `SourceCode`, `URL`, `ExternalLink`, `Bookmark`,
`Configuration`, `Schema`, `APIEndpoint`, `ErrorMessage`, `StackTrace`,
`LogEntry`, `Diagram`, `Screenshot`, `CommandLine`, `SQLQuery`, `RegexPattern`,
`VersionHistory`, `Changelog`, `LicenseInfo`, `Readme`, `MediaReference`.

---

## 5. Graph Enrichment and Adjudication

### 5.1 Re-Encounter Enrichment

When the same concept is extracted again, the graph upgrades rather than duplicates:

| Scenario | Behaviour |
|----------|-----------|
| Higher confidence | `ConfidenceScore` upgraded |
| Richer description | `Description` appended with ` \| ` separator |
| More specific type | Category upgraded from `"Concept"` to specific |
| New tags | `Tags` merged (additive only) |
| Category now known | `Category` filled in |
| Domain now known | `Domain` set |
| Disambiguation now known | `DisambiguationContext` set |
| No new information | Skipped |

Enrichment is non-destructive. Graph-level merge applies the same union semantics:
status upgrade only, confidence max, details/tags/links/references all additive.

### 5.2 Adjudication (Deciding New vs Old)

Three tiers, defined in SEMIOTIC-COMPARISON-CONTRACT v1.7:

| Tier | Mechanism | LLM Required? | Where |
|------|-----------|--------------|-------|
| 1 | Weighted dimension scoring: `score = Σ(dimension × weight)` | No | Both Zas + SE |
| 2 | LLM judge (semantic comparison for ambiguous cases) | Yes | Zas only |
| 3 | Evolved weights (SE evolves, Zas imports `comparison-scoring-profile.json`) | No | SE → Zas |

**Decision zones** (Tier 1):
- `diff > ReplaceMargin` → higher score wins outright
- `diff ≤ MergeMargin` AND both have unique data → merge
- Otherwise → higher score wins

**20 scoring dimensions**: 10 equation + 7 concept + 3 provenance.
See SEMIOTIC-COMPARISON-CONTRACT.md for the full dimension table.

---

## 6. Research Harvester Format (Separate)

The harvester format is a **raw extraction** format, NOT a concept graph. It is
what LLM extraction produces before promotion into a graph. It uses different
field names (`Name` not `Title`, `Relations` not `Links`).

**Do NOT mix harvester fields into concept graphs.** Convert via
`ImportZasHarvest()` → `ExtractionResult` → `IngestExtraction()` → graph nodes.

### 6.1 Harvester Root Object

```json
{
  "Topic": "Abel's Test",
  "HarvestedAt": "2025-02-17T10:08:36Z",
  "Equations": [],
  "HarvestedEquations": [],
  "Concepts": []
}
```

| Field | Type | Notes |
|-------|------|-------|
| `Topic` | string | Main subject |
| `HarvestedAt` | datetime | Timestamp |
| `Equations` | string[] | Legacy flat LaTeX list (backward compat) |
| `HarvestedEquations` | array | Rich equation objects (section 6.2) |
| `Concepts` | array | Harvested concept objects (section 6.3) |

### 6.2 HarvestedEquation Object

```json
{
  "Latex": "\\sum_{i=0}^\\infty a_i",
  "Name": "Infinite Series",
  "Kind": "Definition",
  "Variables": [
    { "Symbol": "a", "Name": "Term", "Unit": "unitless", "Type": "Scalar" }
  ],
  "Operators": [
    { "Name": "Summation", "Latex": "\\sum", "Arity": 1 }
  ]
}
```

- **Kind**: `Definition`, `Law`, `Identity`, `Approximation`, `DerivedRelation`, `Reaction`
- **Variables**: Symbol, Name, Unit (SI), Type (`Scalar`, `Integer`, `Vector`, `Matrix`, `Tensor`, `Complex`)
- **Operators**: domain-specific, optional

### 6.3 Harvested Concept Object (v4)

```json
{
  "Name": "Abel's Test",
  "Description": "A convergence test for infinite series",
  "Category": "Method",
  "Domain": "Analysis",
  "DisambiguationContext": "Abel's test for convergence of series",
  "Relations": [
    { "Relation": "IsA", "Target": "Convergence Test" },
    { "Relation": "NamedAfter", "Target": "Niels Henrik Abel" }
  ]
}
```

**`Name`** (not `Title`) and **`Relations`** (not `Links`) — this is the harvester
format. These are converted to `Title` and `Links` when promoted to a graph.

### 6.4 Parser Guidance

1. Iterate `HarvestedEquations`. For each: parse `Latex` to expression tree, map
   `Variables` to operand types and units, create/reference `Operators`.
2. If `HarvestedEquations` is missing, fall back to `Equations` (flat LaTeX, no metadata).
3. Convert harvested `Concepts` to graph nodes: `Name` → `Title`, `Relations` → `Links`.
4. Always treat new fields as optional for backward compatibility.

---

## 7. SE Internal Model (Reference)

SE stores a richer model internally. Zas does not need to know about most of these
fields, but they round-trip through JSON without loss.

### 7.1 SE ↔ Canonical Mapping

| Canonical (this spec) | SE Internal | Notes |
|-----------------------|-------------|-------|
| `Title` | `Label` | `ZasInteropService` maps on import/export |
| `Relationship` | `Predicate` | Same |
| `Category` | `Ontology.Category` | SE nests under OntologyInfo sub-object |
| `Tags` | `Ontology.Tags` | Same |
| `ConfidenceScore` | `Epistemology.ConfidenceScore` | SE has full EpistemologyMetadata |
| `SourceUrl` | `Epistemology.SourceUrl` | Same |
| `SourceTitle` | `Epistemology.SourceTitle` | Same |
| `Domain` | `Extensions["zas:domain"]` | SE stores in Extensions dict |
| `DisambiguationContext` | `Extensions["zas:disambiguationContext"]` | Same |
| `Concepts` | `Nodes` | SE reads both keys via `[JsonProperty]` alias |

### 7.2 SE-Only Sub-Objects

These exist on SE's `ConceptNode` and round-trip through JSON. Zas and Job Searcher
can ignore them. They are never required for import.

- **Epistemology**: SourceUrl, SourceTitle, SourceType, ConfidenceScore, GatheredAt,
  IsVerified, VerifiedBy, VerificationMethod, SourceChunkText, ExtractionPassName,
  ExtractionConfig.
- **Ontology**: Category, ParentCategory, JsonLdContext, JsonLdType, Tags, SchemaMapping.
- **Mereology**: ParentId, ParentLabel, ComponentIds, RelationType, IsMandatoryPart.
- **Teleology**: Purpose, GoalDescription, SuccessCriteria, IsGoalOriented, IntendedOutcome.
- **Metaphysics**: EssentialProperties, AccidentalProperties, ModalStatus, IdentityCriteria.
- **Provenance**: CreatedBy, CreatedAt, LastModifiedBy, LastModifiedAt, CreationMethod,
  LinkLogic, Version.
- **Extensions**: `Dictionary<string, object>` for app-specific metadata.
- **CustomProperties**: `Dictionary<string, string>` (legacy, backward compat).
- **JsonLdId**, **JsonLdContext**: JSON-LD compatibility fields.

### 7.3 Round-Trip Guarantee

`ExportAsZasTessera()` writes all canonical fields from section 1.
`ImportZasTessera()` reads all canonical fields and the tolerance alternatives
from section 2. Domain-qualified identity, confidence, and source provenance
survive the full round-trip: SE → Zas tessera JSON → SE.

---

## 8. Domain Examples (Using Canonical Format)

All examples below use the canonical format from section 1: `Title` (not `Name`),
`Links` with `Relationship` (not `Relations` with `Relation`), `Concepts` array.

### 8.1 Food Recipe Graph

```json
{
  "FormatType": "MJS-ConceptGraph",
  "FormatVersion": "3.3",
  "GraphId": "recipe-collection",
  "Name": "Recipe Knowledge Graph",
  "Concepts": [
    {
      "Id": "egg", "Title": "Egg", "Category": "Ingredient",
      "Links": [
        { "TargetId": "pancakes", "Relationship": "IngredientIn" }
      ]
    },
    {
      "Id": "flour", "Title": "Flour", "Category": "Ingredient",
      "Links": [
        { "TargetId": "pancakes", "Relationship": "IngredientIn" }
      ]
    },
    {
      "Id": "milk", "Title": "Milk", "Category": "Ingredient",
      "Links": [
        { "TargetId": "pancakes", "Relationship": "IngredientIn" }
      ]
    },
    {
      "Id": "pancakes", "Title": "Pancakes", "Category": "Recipe",
      "Domain": "French",
      "Links": [
        { "TargetId": "egg", "Relationship": "HasIngredient" },
        { "TargetId": "flour", "Relationship": "HasIngredient" },
        { "TargetId": "milk", "Relationship": "HasIngredient" },
        { "TargetId": "frying", "Relationship": "UsesMethod" },
        { "TargetId": "pan", "Relationship": "RequiresUtensil" }
      ],
      "Details": [
        { "Heading": "Step 1", "Content": "Mix flour, milk, and eggs.", "Type": "Notes" },
        { "Heading": "Step 2", "Content": "Heat pan and pour batter.", "Type": "Notes" },
        { "Heading": "Step 3", "Content": "Fry until golden brown.", "Type": "Notes" }
      ]
    },
    { "Id": "frying", "Title": "Frying", "Category": "Method" },
    { "Id": "pan", "Title": "Pan", "Category": "Utensil" }
  ]
}
```

### 8.2 Resume Graph

```json
{
  "GraphId": "resume-matt",
  "Name": "Professional Resume",
  "Concepts": [
    {
      "Id": "csharp", "Title": "C# Programming", "Category": "Skill",
      "Links": [
        { "TargetId": "inventory", "Relationship": "UsedIn" }
      ]
    },
    {
      "Id": "contoso", "Title": "Contoso Ltd.", "Category": "Employer",
      "Details": [
        { "Heading": "Period", "Content": "2020-01 to 2023-06", "Type": "Temporal" },
        { "Heading": "Location", "Content": "Melbourne, AU", "Type": "Notes" }
      ]
    },
    {
      "Id": "inventory", "Title": "Inventory System", "Category": "Project",
      "Links": [
        { "TargetId": "contoso", "Relationship": "CompletedAt" },
        { "TargetId": "csharp", "Relationship": "UsedSkill" }
      ]
    }
  ]
}
```

### 8.3 Chemical Reaction Graph

```json
{
  "GraphId": "chemistry-reactions",
  "Name": "Chemical Reactions",
  "Concepts": [
    {
      "Id": "h2", "Title": "H₂", "Category": "Compound",
      "Links": [{ "TargetId": "combustion", "Relationship": "ReactantIn" }]
    },
    {
      "Id": "o2", "Title": "O₂", "Category": "Element",
      "Links": [{ "TargetId": "combustion", "Relationship": "ReactantIn" }]
    },
    {
      "Id": "h2o", "Title": "H₂O", "Category": "Compound",
      "Links": [{ "TargetId": "combustion", "Relationship": "ProductOf" }]
    },
    {
      "Id": "combustion", "Title": "Combustion of Hydrogen", "Category": "Reaction",
      "Links": [
        { "TargetId": "h2", "Relationship": "HasReactant" },
        { "TargetId": "o2", "Relationship": "HasReactant" },
        { "TargetId": "h2o", "Relationship": "HasProduct" }
      ],
      "Details": [
        { "Heading": "Equation", "Content": "2H₂ + O₂ → 2H₂O", "Type": "Formula" }
      ]
    }
  ]
}
```

### 8.4 Mathematical Concept Graph

```json
{
  "GraphId": "math-analysis",
  "Name": "Mathematical Analysis Concepts",
  "Concepts": [
    {
      "Id": "abels-test", "Title": "Abel's Test", "Category": "Method",
      "Domain": "Analysis",
      "DisambiguationContext": "Abel's test for convergence of infinite series",
      "ConfidenceScore": 0.95,
      "Links": [
        { "TargetId": "convergence", "Relationship": "Specialises" },
        { "TargetId": "abel", "Relationship": "InspiredBy" }
      ],
      "Details": [
        { "Heading": "Definition", "Content": "If Σbₙ converges and {aₙ} is monotone bounded, then Σaₙbₙ converges.", "Type": "Notes" },
        { "Heading": "LaTeX", "Content": "\\sum_{n=1}^{\\infty} a_n b_n", "Type": "Formula" }
      ],
      "SystemReferences": [
        { "ElementType": "Equation", "ElementName": "Abel Summation", "Note": "Core identity" }
      ]
    },
    {
      "Id": "convergence", "Title": "Convergence Test", "Category": "PureMath"
    },
    {
      "Id": "abel", "Title": "Niels Henrik Abel", "Category": "Person"
    }
  ]
}
```

### 8.5 Software Engineering Graph (URLs, Source Code, File References)

```json
{
  "FormatType": "MJS-ConceptGraph",
  "FormatVersion": "3.3",
  "GraphId": "se-architecture",
  "Name": "Software Architecture Knowledge Graph",
  "Concepts": [
    {
      "Id": "concept-graph", "Title": "ConceptGraph", "Category": "Class",
      "Domain": "MJSSemantic",
      "Description": "The root object representing a knowledge graph. Contains nodes (concepts) and edges (links).",
      "SourceUrl": "https://github.com/MatthewJStephens/MJS-Semantic-Engineering-1.0.8",
      "Tags": ["core", "graph", "data model"],
      "Links": [
        { "TargetId": "concept-node", "Relationship": "Contains", "Note": "Nodes collection" },
        { "TargetId": "json-format", "Relationship": "HasDocumentation" },
        { "TargetId": "dotnet-fw", "Relationship": "WrittenIn" },
        { "TargetId": "newtonsoft", "Relationship": "DependsOnPackage" }
      ],
      "Details": [
        {
          "Heading": "SaveToJson",
          "Content": "public void SaveToJson(string filePath)\n{\n    var json = JsonConvert.SerializeObject(this, Formatting.Indented,\n        new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore });\n    File.WriteAllText(filePath, json);\n}",
          "Type": "SourceCode"
        },
        {
          "Heading": "GitHub Repository",
          "Content": "https://github.com/MatthewJStephens/MJS-Semantic-Engineering-1.0.8",
          "Type": "URL"
        },
        {
          "Heading": "NuGet Package Reference",
          "Content": "https://www.nuget.org/packages/Newtonsoft.Json/13.0.3",
          "Type": "ExternalLink"
        },
        {
          "Heading": "Class Diagram",
          "Content": "docs/diagrams/concept-graph-class-diagram.png",
          "Type": "Diagram"
        }
      ],
      "SystemReferences": [
        { "ElementType": "Class", "ElementName": "ConceptGraph", "Note": "Models/ConceptGraph.cs" },
        { "ElementType": "Method", "ElementName": "SaveToJson", "Note": "Serialises graph to disk" },
        { "ElementType": "Method", "ElementName": "LoadFromJson", "Note": "Deserialises graph from disk" }
      ],
      "Extensions": {
        "code:language": "C#",
        "code:framework": ".NET Framework 4.7.2",
        "code:filePath": "MJS Semantic Engineering/Models/ConceptGraph.cs",
        "code:repository": "https://github.com/MatthewJStephens/MJS-Semantic-Engineering-1.0.8",
        "code:branch": "master",
        "code:namespace": "MJS_Semantic_Engineering.Models"
      }
    },
    {
      "Id": "concept-node", "Title": "ConceptNode", "Category": "Class",
      "Domain": "MJSSemantic",
      "Links": [
        { "TargetId": "concept-graph", "Relationship": "PartOf" },
        { "TargetId": "epistemology-metadata", "Relationship": "ComposedOf" },
        { "TargetId": "concept-link", "Relationship": "Contains" }
      ],
      "Extensions": {
        "code:language": "C#",
        "code:filePath": "MJS Semantic Engineering/Models/ConceptNode.cs"
      }
    },
    {
      "Id": "concept-link", "Title": "ConceptLink", "Category": "Class",
      "Domain": "MJSSemantic",
      "Links": [
        { "TargetId": "concept-node", "Relationship": "PartOf" }
      ]
    },
    {
      "Id": "epistemology-metadata", "Title": "EpistemologyMetadata", "Category": "Class",
      "Domain": "MJSSemantic",
      "Description": "Tracks how a concept was discovered: source URL, confidence, extraction pass, chunk text."
    },
    {
      "Id": "ollama-service", "Title": "OllamaService", "Category": "Service",
      "Domain": "MJSSemantic",
      "Description": "HTTP client for local Ollama LLM API. Handles streaming, timeouts, and token counting.",
      "Links": [
        { "TargetId": "ollama-api", "Relationship": "HasAPI" },
        { "TargetId": "concept-graph", "Relationship": "Produces" }
      ],
      "Details": [
        {
          "Heading": "Ollama API",
          "Content": "http://localhost:11434/api/generate",
          "Type": "APIEndpoint"
        },
        {
          "Heading": "Timeout Configuration",
          "Content": "PerChunkTimeoutSeconds: 120 (default). Configurable via ParsingConfig.",
          "Type": "Configuration"
        }
      ],
      "Extensions": {
        "code:language": "C#",
        "code:filePath": "MJS Semantic Engineering/Services/OllamaService.cs",
        "url:api": "http://localhost:11434",
        "url:documentation": "https://github.com/ollama/ollama/blob/main/docs/api.md"
      }
    },
    {
      "Id": "ollama-api", "Title": "Ollama REST API", "Category": "API",
      "Domain": "LLM",
      "Details": [
        { "Heading": "Generate Endpoint", "Content": "POST /api/generate", "Type": "APIEndpoint" },
        { "Heading": "Models Endpoint", "Content": "GET /api/tags", "Type": "APIEndpoint" },
        { "Heading": "API Documentation", "Content": "https://github.com/ollama/ollama/blob/main/docs/api.md", "Type": "URL" }
      ]
    },
    {
      "Id": "json-format", "Title": "Concept Graph JSON Format", "Category": "Specification",
      "Domain": "MJSSemantic",
      "Details": [
        { "Heading": "Specification", "Content": "https://github.com/MatthewJStephens/MJS-Semantic-Engineering-1.0.8/blob/master/Documentation/concept-graph-format.md", "Type": "URL" },
        { "Heading": "Version", "Content": "v3.3 (07/2025)", "Type": "VersionHistory" }
      ]
    },
    {
      "Id": "dotnet-fw", "Title": ".NET Framework 4.7.2", "Category": "Runtime",
      "Domain": "Microsoft"
    },
    {
      "Id": "newtonsoft", "Title": "Newtonsoft.Json", "Category": "Library",
      "Domain": "NuGet",
      "Details": [
        { "Heading": "NuGet URL", "Content": "https://www.nuget.org/packages/Newtonsoft.Json", "Type": "URL" },
        { "Heading": "License", "Content": "MIT License", "Type": "LicenseInfo" }
      ],
      "Extensions": {
        "code:version": "13.0.3",
        "url:repository": "https://github.com/JamesNK/Newtonsoft.Json",
        "url:nuget": "https://www.nuget.org/packages/Newtonsoft.Json/13.0.3"
      }
    },
    {
      "Id": "design-pattern-observer", "Title": "Observer Pattern", "Category": "DesignPattern",
      "Domain": "SoftwareEngineering",
      "Description": "Used for GlobalContext event notifications across windows.",
      "Links": [
        { "TargetId": "concept-graph", "Relationship": "UsedIn" }
      ],
      "Details": [
        { "Heading": "Wikipedia", "Content": "https://en.wikipedia.org/wiki/Observer_pattern", "Type": "ExternalLink" }
      ]
    }
  ]
}
```

This example demonstrates:
- **Source code** in Details (Type=`"SourceCode"`) with method implementations
- **URLs** in Details (Type=`"URL"` for own-domain, `"ExternalLink"` for third-party)
- **API endpoints** in Details (Type=`"APIEndpoint"`)
- **Software categories**: `Class`, `Service`, `API`, `Specification`, `Runtime`,
  `Library`, `DesignPattern`
- **Code metadata** in Extensions: `code:language`, `code:filePath`, `code:repository`,
  `code:branch`, `code:namespace`, `code:version`, `code:framework`
- **URL metadata** in Extensions: `url:documentation`, `url:api`, `url:repository`,
  `url:nuget`
- **Software relationships**: `WrittenIn`, `DependsOnPackage`, `HasAPI`,
  `HasDocumentation`, `Produces`
- **System references** pointing to classes, methods, and files

---

## 9. Expanding the Format

- **New fields**: Add as optional. Never rename or remove existing fields. Old JSON
  remains valid; new features available for richer data.
- **New categories/relationships**: Just use new strings. No code changes needed.
- **Cross-graph links**: Set `TargetGraphId` on a `ConceptLink`. Format: `graphId#conceptId`.
- **Status tracking**: `Seed` → `Growing` → `Blooming` → `Mature` → `Implemented` → `Archived`.
- **Hierarchies**: Use `Generalises`, `Specialises`, `ComposedOf` relationships.
- **Details for anything**: Add `ConceptDetail` sections for worked examples,
  pseudocode, formulae, references, step-by-step instructions. Create new `Type`
  strings as needed.
- **URLs**: Store as `ConceptDetail` with Type `"URL"`, `"ExternalLink"`, or
  `"Bookmark"`. Machine-readable URL metadata via `url:*` Extensions. See section 14.2.
- **Source code**: Store as `ConceptDetail` with Type `"SourceCode"`. Language and
  file metadata via `code:*` Extensions. See section 14.3.
- **Media references**: Store as `ConceptDetail` with Type `"Diagram"`, `"Screenshot"`,
  or `"MediaReference"`. Media metadata via `media:*` Extensions. See section 14.6.
- **Software engineering concepts**: Use categories like `Class`, `API`, `Service`,
  `Library`, `DesignPattern` and relationships like `InheritsFrom`, `DependsOnPackage`,
  `HasAPI`. See section 14.8.

---

## 10. Quick Reference

**File identification** (section 0.2):
- `FormatType`: `"MJS-ConceptGraph"`
- `FormatVersion`: `"3.3"`
- Extensions: `.json` (primary) or `.tessera` (optional)
- Zas name: **tessera** (plural: **tesserae**)

**Federated graph** (section 0.4):
- Zas: **Imaginarium** folder = the full graph, each file = one tessera
- SE: one `knowledge_graph.json` = the full graph (monolithic)
- Cross-tessera links via `TargetGraphId` (format: `graphId#conceptId`)
- Same format, different file organisation

**Graph interchange** (sections 1-5):
- Array key: `Concepts`
- Name field: `Title`
- Edge field: `Relationship`
- Identity key: `Domain:Title` (or `Title` when no domain)

**Pipeline provenance** (section 0.3):
- 10-pass LLM extraction pipeline, evolutionarily optimised
- Full provenance chain: SourceUrl -> SourceChunkText -> ExtractionPassName -> ExtractionConfig -> ConfidenceScore

**Harvester format** (section 6):
- Name field: `Name`
- Edge format: `Relations` array with `{Relation, Target}` pairs
- Promoted to graph via `ImportZasHarvest()` -> `IngestExtraction()`

**SE internal** (section 7):
- Name field: `Label`
- Edge field: `Predicate`
- Array key: `Nodes`
- Mapped on import/export by `ZasInteropService`

**URLs, source code, software engineering** (section 14):
- URLs: ConceptDetail with Type `"URL"`, `"ExternalLink"`, or `"Bookmark"`
- Source code: ConceptDetail with Type `"SourceCode"`, language in `code:language` Extension
- Code metadata: `code:*` Extensions namespace (`code:language`, `code:filePath`, `code:repository`, `code:commitHash`)
- URL metadata: `url:*` Extensions namespace (`url:repository`, `url:documentation`, `url:api`)
- Media references: ConceptDetail with Type `"Diagram"`, `"Screenshot"`, `"MediaReference"`
- Software categories: `Class`, `Interface`, `API`, `Service`, `Library`, `Repository`, `DesignPattern`, etc.
- Software relationships: `InheritsFrom`, `ImplementsInterface`, `DependsOnPackage`, `HasAPI`, `WrittenIn`, etc.

---

## 11. Zasakizec Migration Guide

### 11.1 Current State (v1.0.58 audit)

Zas is **90% aligned** with the canonical format. The serialised JSON already uses
string-based field names thanks to `StringEnumConverter`. The gaps are additive
(missing fields), not structural (wrong shape).

**What already matches:**

| Canonical Requirement | Zas Status |
|-----------------------|------------|
| Array key `Concepts` | MATCH |
| Name field `Title` | MATCH |
| Edge verb `Relationship` | MATCH |
| `Id`, `Description`, `Tags`, `Priority` | MATCH |
| `CreatedDate`, `ModifiedDate` | MATCH |
| `Links`, `Details`, `SystemReferences` | MATCH |
| `TargetId`, `TargetGraphId`, `Note` on links | MATCH |
| `Extensions` on Concept | MATCH |
| `GraphId`, `Name`, `Description`, `LastSaved` on graph | MATCH |

**What is missing from `Concept` (5 fields):**

| Canonical Field | Type | Default | Notes |
|----------------|------|---------|-------|
| `Domain` | string | null | Scientific/knowledge domain for homonym keying |
| `DisambiguationContext` | string | null | Clarifying text for homonyms |
| `ConfidenceScore` | double? | null | Extraction confidence 0.0-1.0 |
| `SourceUrl` | string | null | Where this concept was extracted from |
| `SourceTitle` | string | null | Human-readable source name |

**What is missing from `ConceptLink` (2 fields):**

| Canonical Field | Type | Default | Notes |
|----------------|------|---------|-------|
| `Weight` | double | 1.0 | Edge weight. Field initialiser = 1.0 so old JSON without it deserialises correctly. |
| `TargetLabel` | string | null | Denormalised target name for display |

**What is missing from `ConceptGraph` (2 fields):**

| Canonical Field | Type | Default | Notes |
|----------------|------|---------|-------|
| `CreatedAt` | DateTime? | null | ISO 8601 UTC. Different from `CreatedDate` on Concept. |
| `LastModifiedAt` | DateTime? | null | ISO 8601 UTC |

**Enum resilience gap: ~~RESOLVED~~ (v2.3)**

Zas previously used C# enums for `ConceptCategory`, `ConceptStatus`, `LinkType`,
`SystemElementType`, and `DetailType`. Newtonsoft's `StringEnumConverter`
serialised them as strings but threw `JsonSerializationException` on any value
not in the enum, causing data loss (section 11.5).

**Resolution**: Zas migrated all five fields from enums to plain strings. This
is simpler and more robust than the originally planned `TolerantEnumConverter`
approach. See section 4 for the full design rationale (strings over enums).

The `TolerantEnumConverter` approach (documented in v2.2) was never implemented
and is no longer needed. It is retained below for historical reference only.

<details>
<summary>Historical: TolerantEnumConverter plan (superseded)</summary>

1. Add a `[JsonConverter(typeof(TolerantEnumConverter<ConceptCategory>))]`
   attribute to each enum property.
2. `TolerantEnumConverter<T>` parses known values normally and maps unknown
   values to a designated fallback (`ConceptCategory.Other`,
   `ConceptStatus.Seed`, `LinkType.RelatedTo`, etc.).
3. Add `Other` value to `ConceptCategory` and `DetailType` for unknown imports.
4. Store the original string in `Extensions["zas:originalCategory"]` so
   round-trip preserves the SE value even though Zas displayed it as `Other`.

This approach was superseded by the full string migration, which eliminates the
need for fallback values, Extensions stashing, and custom converters entirely.
</details>

### 11.2 On-Disk File Status (15 tesserae)

| File | `Title` field? | `Category` field? | Migration needed? |
|------|---------------|-------------------|-------------------|
| `agent-vision.json` | NO (`Name`) | NO | YES -- rewrite with canonical fields |
| All other 14 files | YES | YES | NO -- already canonical shape |

Only `agent-vision.json` needs structural fixes. It was created via PowerShell
before Zas had the graph serialiser. All other tesserae were written by
`ConceptGraph.SaveToJson()` and are already in the canonical shape.

No existing file has `Domain`, `DisambiguationContext`, `ConfidenceScore`,
`SourceUrl`, `SourceTitle`, `Weight`, or `TargetLabel`. These are all nullable/
optional fields that default correctly when absent.

### 11.3 Migration Plan (Phased)

**Phase M1: Add missing fields to C# models** (no on-disk changes)

- Add 5 fields to `Concept`: `Domain`, `DisambiguationContext`, `ConfidenceScore`,
  `SourceUrl`, `SourceTitle`. All nullable, all optional, all with `[JsonProperty]`.
- Add 2 fields to `ConceptLink`: `Weight` (field initialiser = 1.0), `TargetLabel`.
- Add 2 fields to `ConceptGraph`: `CreatedAt`, `LastModifiedAt`.
- Old JSON files load without error (missing fields get default values).
- New saves include the fields (null values omitted by `NullValueHandling.Ignore`).

**Phase M2: Enum resilience** — **DONE** (resolved by string migration)

- ~~Create `TolerantEnumConverter<T>` that handles unknown string values.~~
- ~~Add `Other` to `ConceptCategory` and `DetailType`.~~
- ~~Apply `[JsonConverter]` to all enum properties.~~
- ~~Store original string in `Extensions["zas:originalCategory"]` etc.~~
- Zas replaced all five enum types (`ConceptCategory`, `ConceptStatus`,
  `LinkType`, `SystemElementType`, `DetailType`) with plain `string` properties.
- All 79 relationship types, 12 unknown categories, and 3+ unknown detail types
  now load without error. No data loss. No fallback values needed.
- See section 4 for the design rationale.

**Phase M3: Fix agent-vision.json** (one file)

- Load with current code (it uses `Name` not `Title`, so Concept.Title will be null).
- Map `Name` to `Title` for each concept.
- Re-save via `ConceptGraph.SaveToJson()` which writes canonical format.
- Or: run a one-time PowerShell migration script.

**Phase M4: Populate denormalised fields** (optional, improves display)

- After load, populate `TargetLabel` on each ConceptLink by looking up the
  target concept's Title.
- After load, populate graph-level `CreatedAt` and `LastModifiedAt` from the
  earliest/latest concept dates.
- Only on save, not on every load (avoid mutation during read).

**Phase M5: Tessera backup utility** (recommended before M1-M3)

- Add "Backup Imaginarium" button to TesseraeEvolverWindow or ImaginariumWindow.
- Copies all `*.json` from Imaginarium folder to `Imaginarium_backup_{timestamp}/`.
- Logs count of files backed up.
- Simple, safe, run before any migration.

### 11.4 What Does NOT Change

- ~~**Enums stay as enums** in C# code.~~ **UPDATE (v2.3)**: Enums have been
  replaced with strings. UI category filters, colour coding, switch statements
  now use string comparison or dictionary lookups. No loss of functionality.
- **On-disk format stays backward compatible.** New fields are optional. Old files
  load fine. New files written by updated code load fine in older Zas versions
  (Newtonsoft ignores unknown fields).
- **No window needed for migration.** Phases M1-M3 are code changes + one file fix.
  Phase M5 (backup) is a button, not a window.
- **HarvestedConcept already has Domain/DisambiguationContext.** The harvest model
  (`HarvestModels.cs`) already supports these fields. The gap is only on the graph
  model (`Concept.cs`).

### 11.5 Live Audit Results (2025) — ~~ACTIVE DATA LOSS~~ RESOLVED (v2.3)

A full audit of all 15 tesserae in `C:\Zasakizec\Imaginarium\` found that the
enum resilience problem was **not theoretical — it was actively causing data loss**.
Multiple tesserae contained category, relationship, and detail type strings that
the C# `StringEnumConverter` could not parse, causing either silent concept drops
or entire file load failures.

**This is now fixed.** Zas has replaced all enum types with plain strings.
All tesserae load without error. The audit data below is retained as reference
for the vocabulary values that exist on disk.

**12 categories NOT in the ConceptCategory enum:**

`Epistemology`, `LinguisticAtom`, `LinguisticForceCarrier`,
`LinguisticPhenomenon`, `LinguisticPhysics`, `LinguisticSubatomic`,
`LinguisticSymmetry`, `LinguisticVirtualParticle`, `NarrativeDynamics`,
`Plan`, `Principle`, `Sub-goal`.

**79 relationship types on disk** (vs 15 in the C# `LinkType` enum):

See section 4 for the full list. The tesserae `linguistic-phenomena.json`,
`linguistic-physics.json`, `narrative-dynamics.json`, and `epistemology.json`
are the primary sources of novel relationship types. These were created by
agent sessions via PowerShell and use domain-specific verbs like
`HasSubatomicPart`, `HasForceCarrier`, `ExhibitsSymmetry`, `ComposesMolecule`,
`ComposesStory`, `HasAffectDimension`, etc.

**3+ detail types NOT in the DetailType enum:**

`Harvest`, `Derivation`, `Proof`, `Observation`, `Temporal`, `Measurement`,
`Transliteration` — several of these appear in tesserae but are not in the
C# enum. The canonical spec (section 4) already documents them as valid strings.

**Impact (pre-fix)**: Any Zas code path that called `ConceptGraph.LoadFromJson()`
on a tessera containing these unknown values would either:
- Throw a `JsonSerializationException` and return null (entire file lost), or
- Silently drop concepts/links/details that contained unknown enum values.

**Status**: RESOLVED. Zas replaced all enum types with strings. M2 is complete.
All 15 tesserae now load without error.

### 11.6 Feature Preservation Checklist

Verified: the canonical format preserves every Zas feature. The migration
adds capabilities (resilience, new fields) without losing anything.

| Zas Feature | Canonical Format | Status |
|-------------|-----------------|--------|
| Id, Title, Description | section 1.2 | PRESERVED |
| Category (enum to string) | section 1.2, section 4 | PRESERVED (upgrade to string) |
| Status (enum to string) | section 1.2, section 4 | PRESERVED (upgrade to string) |
| Tags | section 1.2 | PRESERVED |
| Priority | section 1.2 | PRESERVED |
| CreatedDate, ModifiedDate | section 1.2 | PRESERVED |
| Extensions | section 1.2 | PRESERVED |
| Links array | section 1.3 | PRESERVED |
| TargetId, TargetGraphId, Note | section 1.3 | PRESERVED |
| Relationship (enum to string) | section 1.3, section 4 | PRESERVED (79 values!) |
| IsCrossFile, QualifiedTarget | computed [JsonIgnore] | PRESERVED |
| ParseReference() | code only | PRESERVED (not serialised) |
| SystemReferences | section 1.5 | PRESERVED |
| Details | section 1.4 | PRESERVED |
| GetStatusIcon(), GetCategoryLabel() | code only | PRESERVED |
| GraphId, Name, Description, LastSaved | section 1.1 | PRESERVED |
| SaveToJson(), LoadFromJson() | code only | PRESERVED |
| Cross-file link format graphId#conceptId | section 1.3 | PRESERVED |
| ConceptWorkspace resolution | code only | PRESERVED |
| ResearchConceptGraph wrapper | code only | PRESERVED (uses ConceptGraph) |
| SynthesisMethod on disk | orphaned data | NOT LOST (was never read by C#) |
| 79 relationship types on disk | section 1.3, section 4 | **FIXED** (string migration) |
| 12 unknown categories on disk | section 1.2, section 4 | **FIXED** (string migration) |
| 3+ unknown detail types on disk | section 1.4, section 4 | **FIXED** (string migration) |

**SE-only fields** (Epistemology, Ontology, Mereology, Teleology, Metaphysics,
Provenance, Extensions, CustomProperties) round-trip through Newtonsoft's
flexible deserialisation per section 7. Zas ignores them. SE preserves them.
This is the correct design.

**Audit signed off**: 2025. M2 complete (string migration). All 79 relationship
types, 12 unknown categories, and 3+ unknown detail types now load without error
across all three apps.

---

## 12. Stability Audit

### 12.1 Why the Structure Is Stable

The JSON structure (sections 1-5) has been audited against MATTSTEPHENS-SPEC.md
(v1.6), the SE C# code models (v1.0.13), the Zas C# code models
(post-string-migration), and the on-disk tesserae (15 files, 79+ relationship
types, 12+ categories, 30+ detail types).

Every philosophical layer, every extensibility point, every cross-app interop
requirement, and every content type identified so far is covered by the
existing structure. New vocabulary, new conventions, and new documentation
continue to be added (sections 13, 14, and future sections) — that is normal
and expected. The structure accommodates this without modification:

- New category, relationship, detail type, or system element type → new string
- Arbitrary metadata → `Extensions` dictionary
- Cross-graph references → `TargetGraphId`
- New content conventions → new section in this spec, no JSON shape change

### 12.2 Strings Over Enums -- Permanent Design Decision

All type/status/category/relationship fields across all three apps (Zasakizec,
MJS Semantic Engineering, Job Searcher) use **plain strings, not C# enums**.
This is not a migration compromise -- it is the correct and permanent design.

**The problem with enums:**

| Issue | Impact |
|---|---|
| Enum throws `JsonSerializationException` on unknown values | Entire file fails to load, or concepts silently dropped |
| Every new vocabulary value requires code change + recompile | Blocks extensibility across apps |
| No single enum can hold vocabularies from 3+ apps | SE has `Compound`, Zas has `LinguisticAtom`, Job Searcher has `Cuisine` |
| `TolerantEnumConverter` workaround adds complexity | Custom converter, `Other` fallback, `Extensions` stashing, round-trip fragility |

**The solution with strings:**

| Benefit | Detail |
|---|---|
| Any value accepted without code changes | `"HasSubatomicPart"` just works -- no enum member needed |
| Zero-deployment vocabulary growth | LLM extraction produces new categories and relationships automatically |
| Round-trip safety | Value written by SE is read back identically by Zas -- no mapping, no loss |
| Simpler code | No converters, no fallbacks, no stashing. Just `string` properties. |
| UI still works | Category filters, colour coding, icons all use dictionary lookups or switch-on-string |

**This is documented in copilot-instructions.md as a binding rule:**
> Use strings instead of C# enums for ConceptCategory, ConceptStatus, LinkType,
> SystemElementType, and DetailType.

### 12.3 Unlimited Vocabulary Principle

Relationship types, categories, detail types, and system element types are
**open vocabularies**. There is no limit on the number of distinct values.
The documented lists in section 4 are the *known* vocabulary as of the last
audit. They grow every time:

- An LLM extraction produces a new relationship (`HasForceCarrier`, `ComposesMeme`)
- A Zas agent session creates a new category (`LinguisticPhysics`, `NarrativeDynamics`)
- A new app domain adds its terms (`Cuisine`, `Utensil`, `Certification`)
- A user manually creates concepts with custom types

The format does not constrain these vocabularies. Section 4 documents what
exists on disk for reference, not for enforcement. Unknown values are always
preserved, never rejected, never mapped to fallbacks.

### 12.4 MATTSTEPHENS-SPEC.md Alignment Audit

Every requirement from the engineering spec has a concrete implementation in
the format and code models.

| Spec Principle | Spec Section | Format Coverage | Code Model |
|---|---|---|---|
| **Epistemology** (how do we know this?) | P1 | Section 1.2 (ConfidenceScore, SourceUrl, SourceTitle) | `EpistemologyMetadata`: SourceUrl, SourceTitle, SourceType, ConfidenceScore, GatheredAt, IsVerified, VerifiedBy, VerificationMethod, SourceChunkText, ExtractionPassName, ExtractionConfig |
| **Ontology** (how do we categorise?) | P1 | Section 1.2 (Category, Tags) | `OntologyInfo`: Category, ParentCategory, JsonLdContext, JsonLdType, Tags, SchemaMapping |
| **Semantics** (how does it relate?) | P1 | Section 1.3 (Links array, unlimited) | `ConceptLink`: Predicate, TargetId, TargetLabel, Weight, TargetGraphId, Note, LinkType, Description, Extensions |
| **Mereology** (part of what?) | P2 | Via relationships (ComposedOf, isPartOf) + node fields | `MereologyInfo`: ParentId, ParentLabel, ComponentIds, RelationType, IsMandatoryPart |
| **Teleology** (what is the purpose?) | P2 | Via Details (Type="Notes") + node fields | `TeleologyInfo`: Purpose, GoalDescription, SuccessCriteria, IsGoalOriented, IntendedOutcome |
| **Metaphysics** (essential vs accidental?) | P2 | Via node fields | `MetaphysicsInfo`: EssentialProperties, AccidentalProperties, ModalStatus, IdentityCriteria |
| **Provenance** (who/when/how?) | P2 | Section 1.2 (CreatedDate, ModifiedDate) | `ProvenanceInfo`: CreatedBy, CreatedAt, LastModifiedBy, LastModifiedAt, CreationMethod, LinkLogic, Version |
| **Extensions** (arbitrary metadata) | G1, G4 | Extensions dict at graph, node, and link levels | `Dictionary<string, object>` on ConceptGraph, ConceptNode, ConceptLink |
| **Cross-graph references** | G6 | Section 1.3 (TargetGraphId) | `ConceptLink.TargetGraphId`, format `{GraphId}#{ConceptId}` |
| **Open predicate vocabulary** | G5 | Section 4 (unlimited string values) | `ConceptLink.Predicate` (string, any value accepted) |
| **JSON-LD compatibility** | G2 | Section 7.2 (JsonLdId, JsonLdContext) | `ConceptNode.JsonLdId`, `ConceptNode.JsonLdContext` |
| **Non-monotonic reasoning** | P8 | Section 4 (Status strings) | `ConceptNode.Status`: active, verified, hypothetical, deprecated, Seed, Growing, etc. |
| **Abductive reasoning** | P9 | Status = "hypothetical" for generated hypotheses | `ConceptNode.Status = "hypothetical"` with Epistemology recording the reasoning |
| **Epistemic humility** | P8 | ConfidenceScore 0.0-1.0, IsVerified flag | `EpistemologyMetadata.ConfidenceScore`, `.IsVerified`, `.VerificationMethod` |
| **Homonym handling** | G1 | Section 3 (Domain:Title identity) | `Extensions["zas:domain"]` + `Label` used by `ConceptGraph.FindMergeCandidate()` |
| **Namespaced extensions** | G4 | Section 4 convention: viz.*, data.*, stats.* | `Extensions` dictionary with string keys |

### 12.5 Mathematical and Scientific Content Coverage

The format was originally designed for mathematical content (Zasakizec is a
mathematical software system). This heritage is fully preserved.

| Content Type | Harvester Model | Graph Representation |
|---|---|---|
| **Equations** (LaTeX, variables, operators) | `HarvestedEquation`: Name, Latex, Kind, Variables, Operators | ConceptNode (Category="Equation") + ConceptDetail (Type="Formula", Content=LaTeX) + SystemReference (ElementType="Equation") |
| **Variables** (symbol, name, unit, type) | `HarvestedVariable`: Symbol, Name, Unit, Type (Real/Vector/Matrix/Complex/Tensor) | ConceptNode (Category="MeasurableQuantity") + relationships (HasVariable) |
| **Operators** (symbol, name, arity) | `HarvestedOperator`: Symbol, Name, Arity (1=unary, 2=binary) | ConceptNode (Category="Operator") + SystemReference (ElementType="Operator") |
| **Reactions** (equation, reactants, products, catalysts) | `HarvestedReaction`: Name, Equation, Reactants, Products, Catalysts, Conditions, Type | ConceptNode (Category="Reaction") + relationships (HasReactant, HasProduct, HasCatalyst) |
| **Measurements** (value, unit, uncertainty) | `HarvestedMeasurement`: EntityLabel, Value, Unit, Uncertainty, Context | ConceptNode + ConceptDetail (Type="Measurement") + relationships (MeasuredBy) |
| **Temporal events** (dates, ordering) | Temporal extraction pass | ConceptDetail (Type="Temporal") + relationships (Precedes, Follows) |
| **Citations** (references, sources) | Citation extraction pass | ConceptDetail (Type="Reference") + Epistemology fields |
| **Operand types** (user-defined types) | SystemReference | SystemReference (ElementType="OperandType") |
| **Expressions** (compound formulae) | SystemReference | SystemReference (ElementType="Expression") |
| **URLs** (links, references, bookmarks) | N/A (manual or LLM-extracted) | ConceptDetail (Type="URL", "ExternalLink", or "Bookmark") + Extensions (`url:*` namespace). See section 14.2. |
| **Source code** (methods, classes, snippets) | N/A (manual or code analysis) | ConceptDetail (Type="SourceCode") + Extensions (`code:language`, `code:filePath`, etc.). See section 14.3. |
| **API endpoints** (REST, GraphQL, gRPC) | N/A (manual or extraction) | ConceptDetail (Type="APIEndpoint") + ConceptNode (Category="API" or "Endpoint"). See section 14.2. |
| **Media references** (diagrams, screenshots) | N/A (manual) | ConceptDetail (Type="Diagram", "Screenshot", or "MediaReference") + Extensions (`media:*` namespace). See section 14.6. |
| **Software structure** (classes, interfaces) | N/A (code analysis) | ConceptNode (Category="Class", "Interface", "Service", etc.) + SystemReference (ElementType="Class", "Method", etc.) + Extensions (`code:*`). See section 14.8. |
| **Version/release tracking** | N/A (manual) | ConceptDetail (Type="VersionHistory", "Changelog", "LicenseInfo") + Extensions (`code:version`, `code:tag`). See section 14.7. |

The two-layer architecture is intentional:
1. **Harvester layer** (`HarvestedEquation`, `HarvestedVariable`, etc.) captures
   raw LLM extraction output with full mathematical structure.
2. **Graph layer** (`ConceptNode`, `ConceptLink`, `ConceptDetail`, `SystemReference`)
   stores the promoted, linked knowledge.

Promotion from harvester to graph is handled by `ExtractionToGraphService`.
The harvester models are never stored in the graph directly -- they are
converted to nodes, links, details, and system references.

### 12.6 Extensibility Mechanisms (How to Add New Things)

This table documents how to extend the format WITHOUT changing the structure.

| Want to add... | Mechanism | Example |
|---|---|---|
| New concept category | Use a new string in Category | `"Cuisine"`, `"LinguisticAtom"`, `"Catalyst"` |
| New relationship type | Use a new string in Predicate/Relationship | `"HasForceCarrier"`, `"ComposesMolecule"`, `"IngredientIn"` |
| New detail type | Use a new string in Detail.Type | `"Derivation"`, `"Proof"`, `"Transliteration"` |
| New system element type | Use a new string in SystemReference.ElementType | `"Reaction"`, `"Event"`, `"Window"` |
| New status value | Use a new string in Status | `"Implemented"`, `"Archived"`, `"disputed"` |
| Arbitrary metadata on a node | Add to `Extensions` dict | `"viz:color": "#FF0000"`, `"data:doi": "10.1234/..."` |
| Arbitrary metadata on a link | Add to link's `Extensions` dict | `"stats:centrality": 0.85` |
| Cross-graph reference | Set `TargetGraphId` on a link | `"chemistry-reactions#h2o"` |
| App-specific data | Use namespaced Extensions key | `"zas:domain"`, `"js:salary"`, `"se:extractionConfig"` |
| Rich content (formula, proof, etc.) | Add a `ConceptDetail` with appropriate Type | `{Heading: "LaTeX", Content: "\\sum a_n", Type: "Formula"}` |
| New philosophical layer | Add to Extensions (no code change needed) | `"se:pragmatics": {"speechAct": "assertion"}` |
| URLs on a concept | Add `ConceptDetail` with Type `"URL"`, `"ExternalLink"`, or `"Bookmark"` | `{Heading: "GitHub", Content: "https://...", Type: "URL"}` |
| Source code on a concept | Add `ConceptDetail` with Type `"SourceCode"` | `{Heading: "Main method", Content: "public static void Main()...", Type: "SourceCode"}` |
| Code metadata (language, file, repo) | Use `code:*` Extensions namespace | `"code:language": "C#"`, `"code:filePath": "Models/Foo.cs"` |
| URL metadata for tooling | Use `url:*` Extensions namespace | `"url:repository": "https://github.com/..."`, `"url:api": "https://..."` |
| Media references (diagrams, images) | Add `ConceptDetail` with Type `"Diagram"` / `"Screenshot"` / `"MediaReference"` | `{Heading: "Class Diagram", Content: "docs/diagram.png", Type: "Diagram"}` |
| Media metadata for tooling | Use `media:*` Extensions namespace | `"media:diagram": "docs/arch.png"`, `"media:mimeType": "image/png"` |
| File/directory references | Add `SystemReference` with ElementType `"File"` / `"Directory"` | `{ElementType: "File", ElementName: "Foo.cs", Note: "Models/Foo.cs"}` |
| Version/release info | Add `ConceptDetail` with Type `"VersionHistory"` / `"Changelog"` + `code:version` Extension | `{Heading: "v1.0.13", Content: "Added telemetry...", Type: "Changelog"}` |

**The key insight**: because every vocabulary field is a string and every level
has an Extensions dictionary, the format can absorb any new domain, any new
app, and any new concept type without structural changes. The structure is
the skeleton. The strings and extensions are the flesh -- they grow freely.

### 12.7 What Would Require a v4.0 (Unlikely)

For completeness, these are the only scenarios that would require a structural
revision. None are currently anticipated.

| Scenario | Would require | Likelihood |
|---|---|---|
| Native hyperedge support (N-ary relationships) | New edge format | Low -- hub nodes work (section G7) |
| Binary/blob embedding (actual image bytes in JSON) | New field type or Base64 convention | Low -- URL/path references work (section 14.6) |
| Real-time collaborative editing | Conflict resolution metadata | Low -- not in scope for any MJS app |
| Graph partitioning/sharding for >100K nodes | Structural changes to root | Low -- current apps are <10K nodes |

None of these are needed now. The format handles everything the three apps do
today and everything foreseeable.

### 12.8 Stability Statement

The JSON structure (root object, Concept, ConceptLink, ConceptDetail,
SystemReference) has been stable since v3.0 and has not required modification
through three subsequent spec revisions (3.1, 3.2, 3.3). It has been verified
against:
- MATTSTEPHENS-SPEC.md v1.6 (all philosophical layers: P1-P9, G1-G7)
- SE C# code models (ConceptGraph, ConceptNode, ConceptLink, ConceptDetail,
  SystemReference, EpistemologyMetadata, OntologyInfo, MereologyInfo,
  TeleologyInfo, MetaphysicsInfo, ProvenanceInfo, HarvestedEquation,
  HarvestedVariable, HarvestedOperator, HarvestedReaction, HarvestedMeasurement)
- Zas C# code models (post-string-migration)
- 15 on-disk tesserae (79+ relationship types, 12+ categories, 30+ detail types)

All three apps (Zasakizec, MJS Semantic Engineering, Job Searcher) should use
this format. New apps should adopt it without modification.

**The structure does not need to change.** Extend it by:
1. Using new string values in vocabulary fields (section 12.6)
2. Adding data to Extensions dictionaries (section 12.6)
3. Adding new conventions to this spec (sections 13, 14, etc.)
4. Updating the known vocabulary lists in section 4

The structure stays fixed. Vocabulary, conventions, and documentation grow.

---

## 13. Pipeline Analysis Extension (`se:pipelineAnalyses`)

### 13.1 Purpose

Every concept graph is the OUTPUT of a knowledge distillation pipeline. The graph
tells you WHAT was extracted, but not HOW it was extracted — which model, what
configuration, how fast, how reliable, how many tokens were spent.

The `se:pipelineAnalyses` extension fills this gap. It embeds a detailed record
of the pipeline run into the graph file itself, so that the extraction provenance
travels with the data. This enables:

1. **Distillation analysis** — Compare pipeline configurations across graphs
   without separate log files. The data is machine-readable JSON.
2. **Evolution correlation** — When the GA evolves pipeline genomes, the metrics
   embedded in each graph can be retrospectively correlated with genome fitness.
3. **Reproducibility** — Full config snapshot + source info means the extraction
   can theoretically be re-run with the same parameters.
4. **Trust assessment** — Any consumer (Zas, Job Searcher, or external tool) can
   inspect the extraction quality metrics: JSON parse success rate, timeout count,
   per-pass timing, tokens per second.

### 13.2 Format

The extension is stored at the graph root level in `Extensions["se:pipelineAnalyses"]`
as an **array**. Each element is one extraction session. Graphs that accumulate data
from multiple extractions will have multiple entries.

```json
{
  "FormatType": "MJS-ConceptGraph",
  "FormatVersion": "3.3",
  "GraphId": "science-001",
  "Name": "Science Knowledge Graph",
  "Extensions": {
    "se:pipelineAnalyses": [
      {
        "GeneratedAtUtc": "2025-07-15T14:30:00Z",
        "SourceUrl": "https://en.wikipedia.org/wiki/Science",
        "SourceTitle": "Science",
        "SourceWordCount": 12500,
        "ChunkStrategy": "Hybrid (heading + window fallback)",
        "ChunkCount": 15,
        "Model": "llama3.2:1b",
        "Machine": "MJS_RYZEN9",
        "TotalDurationMs": 45200,
        "TotalLlmCalls": 42,
        "TotalPromptTokens": 8500,
        "TotalCompletionTokens": 3200,
        "JsonParseSuccessRate": 0.952,
        "TimeoutCount": 0,
        "FailureCount": 1,
        "EntitiesExtracted": 28,
        "RelationshipsExtracted": 35,
        "EquationsExtracted": 0,
        "ReactionsExtracted": 0,
        "EventsExtracted": 4,
        "CitationsExtracted": 7,
        "MeasurementsExtracted": 2,
        "LanguageVariantsExtracted": 0,
        "PassSummaries": [
          {
            "PassName": "EntityRelationship",
            "CallCount": 15,
            "TotalDurationMs": 18000,
            "PromptTokens": 3500,
            "CompletionTokens": 1200,
            "SuccessCount": 14,
            "FailureCount": 1,
            "TimeoutCount": 0,
            "ItemsExtracted": 28,
            "JsonParseSuccessCount": 14,
            "AvgTokensPerSecond": 12.5
          },
          {
            "PassName": "Classification",
            "CallCount": 3,
            "TotalDurationMs": 5400,
            "PromptTokens": 1800,
            "CompletionTokens": 600,
            "SuccessCount": 3,
            "FailureCount": 0,
            "TimeoutCount": 0,
            "ItemsExtracted": 28,
            "JsonParseSuccessCount": 3,
            "AvgTokensPerSecond": 11.1
          }
        ],
        "PipelineConfig": {
          "MaxChunks": 20,
          "ChunkCharLimit": 1500,
          "MaxOutputTokens": 512,
          "Temperature": 0.2,
          "PerChunkTimeoutSeconds": 120,
          "SkipClassification": false,
          "SkipConfidence": true,
          "EnableEquationExtraction": false,
          "EnableReactionExtraction": false,
          "EnableTemporalExtraction": true,
          "EnableCitationExtraction": true,
          "EnableMeasurementExtraction": true,
          "EnableLanguageExtraction": false,
          "DomainHint": "",
          "PromptVerbosity": 0.5,
          "PromptStyle": "structured",
          "SystemPromptLength": 1,
          "CategoryConfidenceThreshold": 0.5,
          "MinEntityCount": 1,
          "TagAggressiveness": 0.5,
          "ClassificationBatchSize": 20,
          "ConfidenceBatchSize": 20,
          "EntityTypes": "",
          "RelationshipPredicates": ""
        }
      }
    ]
  },
  "Concepts": [...]
}
```

### 13.3 Field Reference

#### Pipeline Analysis Object

| Field | Type | Notes |
|-------|------|-------|
| `GeneratedAtUtc` | datetime | When the extraction was performed (ISO 8601 UTC) |
| `SourceUrl` | string | URL of the scraped source document |
| `SourceTitle` | string | Human-readable source document title |
| `SourceWordCount` | int | Word count of the scraped source text |
| `ChunkStrategy` | string | Chunking strategy display name (e.g. "Heading-based") |
| `ChunkCount` | int | Number of chunks produced and sent to the pipeline |
| `Model` | string | Ollama model name (e.g. "llama3.2:1b") |
| `Machine` | string | Machine name where the extraction ran |
| `TotalDurationMs` | long | Total wall-clock milliseconds for all LLM calls combined |
| `TotalLlmCalls` | int | Total number of LLM API calls across all passes |
| `TotalPromptTokens` | int | Total prompt tokens consumed |
| `TotalCompletionTokens` | int | Total completion tokens generated |
| `JsonParseSuccessRate` | double | Fraction of calls where JSON parsed successfully (0.0-1.0) |
| `TimeoutCount` | int | Number of calls that timed out |
| `FailureCount` | int | Number of calls that failed (non-timeout errors) |
| `EntitiesExtracted` | int | Total entities in the extraction result |
| `RelationshipsExtracted` | int | Total relationships |
| `EquationsExtracted` | int | Total equations |
| `ReactionsExtracted` | int | Total reactions |
| `EventsExtracted` | int | Total temporal events |
| `CitationsExtracted` | int | Total citations |
| `MeasurementsExtracted` | int | Total measurements |
| `LanguageVariantsExtracted` | int | Total language variants |
| `PassSummaries` | array | Per-pass breakdown (see below) |
| `PipelineConfig` | object | Snapshot of the ParsingConfig active during extraction |

#### PassSummary Object

| Field | Type | Notes |
|-------|------|-------|
| `PassName` | string | Pipeline pass name (e.g. "EntityRelationship", "Equation") |
| `CallCount` | int | Number of LLM calls in this pass |
| `TotalDurationMs` | long | Total milliseconds for this pass |
| `PromptTokens` | int | Total prompt tokens for this pass |
| `CompletionTokens` | int | Total completion tokens for this pass |
| `SuccessCount` | int | Calls that succeeded |
| `FailureCount` | int | Calls that failed (non-timeout) |
| `TimeoutCount` | int | Calls that timed out |
| `ItemsExtracted` | int | Total items extracted in this pass |
| `JsonParseSuccessCount` | int | Calls where JSON parsed successfully |
| `AvgTokensPerSecond` | double | Average generation rate across calls in this pass |

#### PipelineConfig Object

A flat dictionary snapshot of all `ParsingConfig` fields active during extraction.
See `ParsingConfig.cs` for field descriptions. Key fields for distillation analysis:

| Field | Type | Impact |
|-------|------|--------|
| `MaxChunks` | int | 0 = all chunks. Lower = faster but less coverage. |
| `ChunkCharLimit` | int | Max characters per chunk sent to LLM. |
| `MaxOutputTokens` | int | Biggest speed lever — caps LLM generation length. |
| `Temperature` | double | Lower = more deterministic JSON output. |
| `PerChunkTimeoutSeconds` | int | Wall-clock timeout per streaming call. |
| `SkipClassification` | bool | Saves N LLM calls when true. |
| `SkipConfidence` | bool | Saves N LLM calls when true. |
| `Enable*Extraction` | bool | Each specialist pass adds N LLM calls. |
| `PromptStyle` | string | "structured", "freeform", or "fewshot". |
| `SystemPromptLength` | int | 0-3, how much system context. |

### 13.4 Design Decisions

**Why graph-level, not node-level?** The pipeline analysis describes the
extraction session that produced the graph. It applies to the whole extraction,
not to individual nodes. Individual node provenance is already covered by
`Epistemology.ExtractionPassName`, `Epistemology.ConfidenceScore`, etc.

**Why an array?** Monolithic SE graphs accumulate data from multiple extraction
sessions (Scrape Science → Add to Graph → Scrape Physics → Add to Graph).
Each session appends its analysis. The array preserves the full extraction history.

**Why `se:` namespace?** This is SE-specific metadata per the Extensions
namespacing convention (section 12.6). Zas and Job Searcher can read it for
display but don't generate it. The `se:` prefix makes this clear.

**Why optional?** The checkbox "Embed pipeline analysis" (default: checked) lets
users control whether this data is included. Some users may want smaller graph
files or may not need the telemetry. Omitting it loses nothing — the graph
itself is complete without it.

**No structural change.** This uses the Extensions dictionary mechanism
documented in section 12.6. The format structure is unchanged. This is exactly
the kind of extension the format was designed to accommodate.

### 13.5 Consumer Guidance

**Zas** (Zasakizec): If `se:pipelineAnalyses` is present in a loaded tessera,
it can be displayed in the tessera info panel ("Generated by llama3.2:1b on
MJS_RYZEN9, 42 LLM calls, 95% JSON parse success"). Otherwise, ignore it.

**Job Searcher**: Ignore. Job Searcher graphs are typically manually curated.

**External tools**: The extension is self-describing JSON. Parse it to extract
model name, timing, token usage, and quality metrics for benchmarking or
pipeline comparison dashboards.

### 13.6 Relationship to LlmCallRecord Telemetry

`PipelineAnalysis` is the **serialised aggregate** of the in-memory
`LlmCallRecord` telemetry system. The relationship:

| Layer | Scope | Storage | Purpose |
|-------|-------|---------|---------|
| `LlmCallRecord` | Per LLM call (granular) | In-memory `GlobalContext.Instance.LlmCallLog` | Real-time debug logging, verbose call blocks |
| `PipelineAnalysis` | Per extraction session (aggregate) | Graph JSON `Extensions["se:pipelineAnalyses"]` | Persistent provenance, cross-session comparison |

The verbose call log (checkbox in Document Pipeline) writes per-call details
to the debug log TextBox for copy-paste distillation analysis. The pipeline
analysis extension writes session-level aggregates to the graph file for
machine-readable, persistent provenance. Both use the same underlying
`LlmCallRecord` data — one is transient UI, the other is persistent JSON.

---

## 14. URLs, Source Code, and Software Engineering Conventions

### 14.1 Purpose

The concept graph was originally designed for mathematical and scientific
knowledge. As the ecosystem grows to cover software engineering, API
documentation, code repositories, and curated link collections, the format
needs documented conventions for storing these content types. This section
provides those conventions using existing structural mechanisms (Details,
Extensions, SystemReferences) — no format changes required.

### 14.2 Storing URLs

URLs appear in concept graphs in three roles:

| Role | Mechanism | Example |
|------|-----------|---------|
| **Provenance** (where was this extracted from?) | `SourceUrl` field on Concept (section 1.2) | `"SourceUrl": "https://en.wikipedia.org/wiki/Graph_theory"` |
| **Content** (a URL that IS the information) | ConceptDetail with Type `"URL"` or `"ExternalLink"` | `{ "Heading": "API Docs", "Content": "https://...", "Type": "URL" }` |
| **Metadata** (associated URLs for tooling) | Extensions with `url:*` namespace | `"url:repository": "https://github.com/..."` |

**DetailType conventions for URLs:**

| DetailType | Use for | Example Content |
|------------|---------|-----------------|
| `URL` | Primary/canonical URL owned by or closely associated with the concept | Repository URL, project homepage, spec URL |
| `ExternalLink` | Third-party reference URL, not owned by the concept | Wikipedia page, Stack Overflow answer, external tutorial |
| `Bookmark` | User-curated link with commentary (Heading = user's annotation) | `{ "Heading": "Good explanation of monads", "Content": "https://...", "Type": "Bookmark" }` |
| `APIEndpoint` | API endpoint URL with method/path | `POST /api/generate`, `GET /api/tags` |

**Multiple URLs**: A concept can have multiple Details of type `URL`,
`ExternalLink`, or `Bookmark`. Each gets its own Detail entry with a
descriptive Heading:

```json
{
  "Details": [
    { "Heading": "GitHub Repository", "Content": "https://github.com/org/repo", "Type": "URL" },
    { "Heading": "API Documentation", "Content": "https://docs.example.com/api", "Type": "URL" },
    { "Heading": "NuGet Package", "Content": "https://www.nuget.org/packages/Example", "Type": "ExternalLink" },
    { "Heading": "Helpful blog post on usage", "Content": "https://blog.example.com/post", "Type": "Bookmark" }
  ]
}
```

**Extensions conventions for URL metadata** (`url:*` namespace):

| Key | Type | Notes |
|-----|------|-------|
| `url:homepage` | string | Project/product homepage |
| `url:repository` | string | Source code repository URL |
| `url:documentation` | string | Documentation site URL |
| `url:api` | string | API base URL or reference page |
| `url:nuget` | string | NuGet package URL |
| `url:npm` | string | npm package URL |
| `url:pypi` | string | PyPI package URL |
| `url:issues` | string | Issue tracker URL |
| `url:ci` | string | CI/CD pipeline URL |
| `url:download` | string | Download/release page URL |

These are convenience keys for machine-readable tooling. For human-readable
URL collections, prefer Details with descriptive Headings.

### 14.3 Storing Source Code

Source code is stored as ConceptDetail entries with Type `"SourceCode"`.
The Heading identifies the code fragment (method name, class name, or
description). The Content is the literal source code text.

```json
{
  "Heading": "SaveToJson method",
  "Content": "public void SaveToJson(string filePath)\n{\n    var json = JsonConvert.SerializeObject(this, Formatting.Indented);\n    File.WriteAllText(filePath, json);\n}",
  "Type": "SourceCode"
}
```

**Language metadata**: Store the programming language in Extensions on the
concept (not on the Detail, since Details have no Extensions field):

```json
{
  "Extensions": {
    "code:language": "C#"
  },
  "Details": [
    { "Heading": "Main method", "Content": "public static void Main() { ... }", "Type": "SourceCode" }
  ]
}
```

**Related DetailTypes for code-adjacent content:**

| DetailType | Use for | Example |
|------------|---------|---------|
| `SourceCode` | Actual compilable/runnable source code | Method implementations, class definitions, config files |
| `Pseudocode` | Language-agnostic algorithmic description (already existed) | `for each node in graph: visit(node)` |
| `CommandLine` | CLI commands, terminal invocations, shell scripts | `dotnet build --configuration Release` |
| `SQLQuery` | SQL statements | `SELECT * FROM Concepts WHERE Category = 'Class'` |
| `RegexPattern` | Regular expressions with description | `^[A-Z][a-zA-Z0-9]*$` (PascalCase identifier) |
| `Configuration` | Config file content (JSON, XML, YAML, .env) | App settings, docker-compose fragments, .csproj snippets |
| `Schema` | Data schema definitions (JSON Schema, XSD, Protobuf) | API request/response shapes |
| `ErrorMessage` | Error messages, exception text | `JsonSerializationException: Could not convert string...` |
| `StackTrace` | Stack traces for debugging knowledge | `.NET stack trace from production issue` |
| `LogEntry` | Log output relevant to the concept | Timestamped log lines showing behaviour |

### 14.4 Source Code Metadata (`code:*` Extensions Namespace)

When a concept represents or is associated with source code, use the `code:*`
Extensions namespace for machine-readable metadata:

| Key | Type | Notes |
|-----|------|-------|
| `code:language` | string | Programming language (`"C#"`, `"Python"`, `"TypeScript"`, `"Rust"`, etc.) |
| `code:framework` | string | Framework or runtime (`".NET Framework 4.7.2"`, `"React 18"`, `"Django 5"`) |
| `code:filePath` | string | Relative file path within the repository |
| `code:repository` | string | Repository URL (same as `url:repository`, duplicated for code-specific queries) |
| `code:branch` | string | Git branch name |
| `code:commitHash` | string | Full or short git commit SHA |
| `code:tag` | string | Git tag or release name (`"v1.0.13"`, `"release/2025.1"`) |
| `code:version` | string | Semantic version or package version |
| `code:namespace` | string | Code namespace or module path |
| `code:assembly` | string | Compiled assembly name |
| `code:lineRange` | string | Line range in source file (`"42-68"`) |
| `code:accessibility` | string | Access modifier (`"public"`, `"internal"`, `"private"`) |

Example — a concept representing a C# class with full code provenance:

```json
{
  "Id": "concept-graph",
  "Title": "ConceptGraph",
  "Category": "Class",
  "Domain": "MJSSemantic",
  "Extensions": {
    "code:language": "C#",
    "code:framework": ".NET Framework 4.7.2",
    "code:filePath": "MJS Semantic Engineering/Models/ConceptGraph.cs",
    "code:repository": "https://github.com/MatthewJStephens/MJS-Semantic-Engineering-1.0.8",
    "code:branch": "master",
    "code:commitHash": "a1b2c3d",
    "code:namespace": "MJS_Semantic_Engineering.Models",
    "code:accessibility": "public"
  }
}
```

### 14.5 File and Directory References

For concepts that reference files, directories, or artifacts on disk, use
SystemReferences with `ElementType` = `"File"`, `"Directory"`, or `"Artifact"`:

```json
{
  "SystemReferences": [
    { "ElementType": "File", "ElementName": "ConceptGraph.cs", "Note": "Models/ConceptGraph.cs" },
    { "ElementType": "File", "ElementName": "concept-graph-format.md", "Note": "Documentation/concept-graph-format.md" },
    { "ElementType": "Directory", "ElementName": "Models", "Note": "Core data model classes" },
    { "ElementType": "ConfigFile", "ElementName": "App.config", "Note": "Application configuration" },
    { "ElementType": "Schema", "ElementName": "concept-graph.schema.json", "Note": "JSON Schema for validation" }
  ]
}
```

### 14.6 Media References (Diagrams, Screenshots, Images)

Media files cannot be embedded in JSON, but references to them can. Use
Details with appropriate types and Extensions for structured metadata.

**Via Details:**

```json
{
  "Details": [
    { "Heading": "Architecture Diagram", "Content": "docs/diagrams/architecture.png", "Type": "Diagram" },
    { "Heading": "UI Screenshot", "Content": "docs/screenshots/main-window.png", "Type": "Screenshot" },
    { "Heading": "Demo Video", "Content": "https://youtube.com/watch?v=...", "Type": "MediaReference" }
  ]
}
```

**Via Extensions** (`media:*` namespace) for machine-readable references:

| Key | Type | Notes |
|-----|------|-------|
| `media:diagram` | string | Path or URL to primary diagram |
| `media:screenshot` | string | Path or URL to screenshot |
| `media:icon` | string | Path or URL to icon/thumbnail |
| `media:video` | string | URL to video |
| `media:mimeType` | string | MIME type of referenced media (`"image/png"`, `"video/mp4"`) |

The Content field in a Detail can be a relative file path (for local media)
or an absolute URL (for hosted media). Consumers resolve relative paths
against the graph file's directory.

### 14.7 Version and Release Tracking

For concepts that track software versions, releases, or changelogs:

**Via Details:**

```json
{
  "Details": [
    { "Heading": "Current Version", "Content": "1.0.13", "Type": "VersionHistory" },
    { "Heading": "v1.0.12 → v1.0.13", "Content": "Added pipeline analysis embedding, LlmCallRecord telemetry, verbose call logging.", "Type": "Changelog" },
    { "Heading": "License", "Content": "MIT License. See LICENSE file.", "Type": "LicenseInfo" },
    { "Heading": "README", "Content": "# MJS Semantic Engineering\n\nKnowledge distillation pipeline...", "Type": "Readme" }
  ]
}
```

**Via Extensions:**

| Key | Type | Notes |
|-----|------|-------|
| `code:version` | string | Current semantic version |
| `code:tag` | string | Git tag for this version |
| `code:commitHash` | string | Git commit SHA |
| `release:date` | string | Release date (ISO 8601) |
| `release:notes` | string | Brief release notes |

### 14.8 Software Engineering Categories and Relationships

The vocabulary additions in section 4 enable rich software engineering graphs.
Here is a summary of the intended semantics:

**Category semantics:**

| Category | Represents |
|----------|-----------|
| `Class` | A class, struct, or record type |
| `Interface` | An interface or protocol |
| `Method` / `Function` | A callable unit of code |
| `API` | An API surface (REST, GraphQL, gRPC, library API) |
| `Service` | A running service, microservice, or daemon |
| `Library` | A reusable code library or SDK |
| `Framework` | An application framework |
| `Package` | A distributable package (NuGet, npm, pip, etc.) |
| `Repository` | A source code repository |
| `Module` / `Namespace` | A code organisation unit |
| `DesignPattern` | A recognised software design pattern |
| `Configuration` | A configuration concept or config file |
| `Endpoint` | A specific API endpoint |
| `Schema` | A data schema or contract |
| `Database` / `Table` / `Column` | Database-level concepts |
| `ErrorType` / `Exception` | Error classification |
| `Protocol` / `Standard` / `Specification` | Technical standards |
| `Tool` / `Platform` / `Runtime` | Infrastructure and tooling |
| `Pipeline` / `Workflow` | Automated process definitions |
| `Script` / `Template` / `Snippet` | Reusable code fragments |
| `Bookmark` | A curated URL with user commentary |

**Relationship semantics:**

| Relationship | Meaning | Example |
|-------------|---------|---------|
| `InheritsFrom` | Class/interface inheritance | `ConceptNode` InheritsFrom `BaseEntity` |
| `ImplementsInterface` | Interface implementation | `OllamaService` ImplementsInterface `ILlmService` |
| `DependsOnPackage` | Package/library dependency | `ConceptGraph` DependsOnPackage `Newtonsoft.Json` |
| `WrittenIn` | Implementation language | `ConceptGraph` WrittenIn `.NET Framework 4.7.2` |
| `HasAPI` | Exposes an API | `OllamaService` HasAPI `Ollama REST API` |
| `HasEndpoint` | Has a specific endpoint | `Ollama REST API` HasEndpoint `/api/generate` |
| `DocumentedAt` | Has documentation at URL | `ConceptGraph` DocumentedAt `concept-graph-format.md` |
| `HostedAt` | Hosted/deployed at location | `API` HostedAt `https://api.example.com` |
| `HasSourceCode` | Has associated source code | `ConceptGraph` HasSourceCode `ConceptGraph.cs` |
| `HasDocumentation` | Has associated documentation | `Pipeline` HasDocumentation `pipeline-guide.md` |
| `DeployedTo` | Deployed to environment | `Service` DeployedTo `production` |
| `TestedBy` | Has associated tests | `ConceptGraph` TestedBy `ConceptGraphTests` |
| `CallsMethod` | Calls/invokes a method | `SaveToJson` CallsMethod `SerializeObject` |
| `ReturnsType` | Returns a type | `LoadFromJson` ReturnsType `ConceptGraph` |
| `ThrowsException` | Can throw an exception | `LoadFromJson` ThrowsException `JsonSerializationException` |
| `ConfiguredBy` | Configured by a config source | `OllamaService` ConfiguredBy `ParsingConfig` |
| `ReferencesUrl` | References a URL as related info | `ConceptGraph` ReferencesUrl `https://...` |
| `LinksTo` | Generic URL association | General-purpose URL linking |
| `HasRepository` | Has a source code repository | `Project` HasRepository `https://github.com/...` |
| `HasDiagram` | Has an associated diagram | `Architecture` HasDiagram `architecture.png` |
| `VersionOf` | Is a version of another concept | `v1.0.13` VersionOf `MJS-SE` |
| `MigratedFrom` | Migrated from an older system | `ConceptGraph v3` MigratedFrom `TesseraFormat v1` |

### 14.9 Design Decisions

**Why Details for URLs and source code, not new top-level fields?**
Adding `Urls: string[]` or `SourceCode: string` to the Concept object would
be a structural change requiring v4.0. ConceptDetail already has the right
shape: Heading (label), Content (the data), Type (what kind of data). A
concept can have zero, one, or many URLs — the Details array handles all
cases. This is exactly what section 12.6 prescribes.

**Why three URL DetailTypes (`URL`, `ExternalLink`, `Bookmark`)?**
Different consumers need different filtering:
- `URL`: machine-actionable, closely tied to the concept (open in browser, clone repo)
- `ExternalLink`: reference material, third-party (show in "See Also" panel)
- `Bookmark`: user-curated, has editorial commentary in Heading (show in reading list)

**Why `code:*` in Extensions, not in Details?**
Code metadata (language, file path, commit hash) is structured key-value data
for tooling. Details are human-readable content blocks. Extensions are
machine-readable metadata. The split follows existing conventions
(`se:pipelineAnalyses` in Extensions, human-readable notes in Details).

**No structural change.** This section documents vocabulary extensions
and conventions only. All mechanisms used here (Details with new Type
strings, Extensions with namespaced keys, SystemReferences with new
ElementType strings) are explicitly supported by section 12.6.
