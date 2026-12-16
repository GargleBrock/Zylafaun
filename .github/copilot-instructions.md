# GitHub Copilot Instructions for Zylafaun

?? **STOP: Mandatory Reading Required** ??

Before assisting with ANY code changes in this repository, you MUST:

## Step 1: Read the Mandatory Documentation
?? Read `/MANDATORY_READING_FOR_LLM.md` completely

## Step 2: Acknowledge Understanding
? Post this exact statement: I have read and understood MANDATORY_READING_FOR_LLM.md v1.3

## Step 3: Planning Requirement
- Follow the workflow preference: if a request is trivial, proceed without interruption; if non-trivial, present a plan for approval first.
- Do not generate code until a plan has been presented to the user and approved for non-trivial requests.
- Do not make code changes in this repository without explicit user authorization or an approved plan.
- If the user prompt includes 'No code', do not generate plans, file edits, or terminal commands.

## Step 4: Proceed with User Request
- When executing an active, approved plan, immediately perform the announced step's tool work (builds, tests, searches, terminal commands, and other required tool operations) without stopping after the step announcement; pause only for real blockers or when explicit user authorization is required for code changes. Terminal commands, builds, and other tool operations are permitted in the Zylafaun workspace.
- If the user explicitly instructs you to continue an active, approved plan (for example by saying "continue" or equivalent), perform the next step's tool work in the same turn and do not stop after a progress announcement; pause only for real blockers or when explicit authorization is required for code changes.
- Do not ask for permission to run these operations; proceed. Do NOT make code changes that weren't explicitly requested or approved — if something looks wrong, ask before changing it.
- Notify the user explicitly whenever an approved plan has been updated or adapted during execution, describing the changes and their impact.

## Step 5: User Prompt Handling
- If a user prompt ends with a question mark, provide a concise, literal answer only. If the response isn't adequate, the user may ask for greater detail and specify which dimension they want it.
- If a user prompt ends with "memory?", prioritize memory-related tasks and information.

## Step 6: Build Management
- When builds fail, report success or failures of the build process.
- Retry builds up to three attempts.

## Step 7: DeepStructureControl 3D Viewer
- The DeepStructureControl 3D viewer uses direct hit testing only — all objects are hit-test opaque.
- To select an object obscured by another (e.g., a lateral branch sharing the same time domain), the user must manipulate the camera viewpoint. 
- There is no click-through, z-order cycling, or disambiguation menus.
- Use BranchDepthSpacing/IntraBranchZOffset to ensure lateral branches are spatially separated.
- The transparency slider allows seeing through to obscured branches without enabling accidental selection.

## Generators and Composition
- Generators do NOT write output directly to composition surface channels. 
- Generator output is either:
  - (a) created at the request of the composition blackboard system and spliced/integrated into composition data by the blackboard, or 
  - (b) used by the user to create a melody placed in blackboard resources for the composition to use.
- Inclusion in the composition configuration tree is preferred because it allows understanding and manipulation of what is happening if the user wants to make edit-driven processes.
- The SchematicProcessor acts as the domain bridge (percent-space → chronon-space) but feeds INTO the blackboard, not directly to the surface.

## Chronon Usage Guidelines
- In Zylafaun, both composition mode and asset mode use chronons for `AbsoluteStartTime` and `Duration`. 
- Composition-mode calculations and editing must use chronons exclusively; MIDI ticks are ephemeral and should be generated/used only during MIDI playback/export, never for composition logic.
- Ticks (PPQ/MIDI ticks) are ONLY used for MIDI playback/export. They must NEVER be used in any compositional process. The ticksPerQuarterNote/ppq parameter in InputWorkspace is a legacy artifact — it does not control compositional timing.
- Never use `GetDurationInTicks()` for editing operations. Always use `GetDurationInChronons()` when moving or creating notes. 
- `AbsoluteStartTime` is ulong (unsigned), so direction arithmetic must avoid signed/unsigned ambiguity.
- **480 is MIDI PPQ ticks-per-quarter-note and must not be used as a chronon duration; use ChrononTime constants for editing/generation durations and absolute times.**

## Asset Workspace and Piano Roll Behavior
- Do not load assets directly into the piano roll. When an asset is opened, create a working copy in the piano roll's asset workspace.
- Persist edits to the original asset only when the user clicks the Save button.
- Ensure the piano roll Save action explicitly writes the working copy back to the original asset; do not implicitly mutate originals.

## Realization Vector Pathways
- Realization vector pathways are NOT symmetric/orthogonal. Each operates at different structural granularity with different obligation relationships:
  - (1) **Centonization (β)**: borrows fragments freely across modes with transposition, ignores modal constraints except tritone at β=1.0.
  - (2) **Corpus Fitting (γ)**: matches whole components (antiphon/hymn level) to corpus entries that satisfy the designed obligation profile — obligation-aware matching that finds chants fulfilling quantized obligations.
  - (3) **Stochastic (α)**: generates at word level (individual melodic gestures), words assembled into phrases stochastically or otherwise.

## Chant Rhythm Design
- In chant rhythm design, obligations and fulfillments are a primary final consideration and should guide realization decisions globally, not only local cadence heuristics.
- Keep the system highly parameterized so users can tune behavior; the app should remain a musical playground rather than a fixed enforcer.
- **All chant unit genre categories are to be eliminated to strip all liturgical references from the system. Genre distinctions for phrases are considered trivial.**

## Projectors Data Model
- In Zylafaun, the word "melodic" is reserved for use elsewhere. The intermediate pitch/accent data model produced by chant Projectors should use "Chant" prefix (e.g., ChantSchematic), not "Melodic".
- The Projector class (formerly Differenton) is no longer used in the Gregorian Chant Studio. The pipeline bypasses it — WordNode produces ChantSchematic directly.
- Chant/Corpus Terminology:
  - Use the term "cell" for a semantically bounded fragment less general than a slice.
  - A cell has both a type property and a use property.
  - Use "cell" in chant/corpus code, docs, and comments to refer to such fragments.

### Ductus Terminology and Usage
- Use the term "Ductus" for a skeletal sequence of structural pitch events representing a cadence shape (examples: CadentialDuctus, DuctusEvent).
- Treat Ductus as distinct from ChantSchematic; reserve ChantSchematic for the internal chant pipeline type and for corpus chants notated in schematic form.
- Replace the deprecated term "formula" / "cadential formula" with "ductus" / "cadential ductus" in code, docs, and comments.
- Use Ductus to describe cadence shapes that are elaborated into few or many notes per event according to required texture.
- When updating legacy identifiers, comments, or documentation that use "formula", prefer the "ductus" terminology but obtain user approval before making instruction-file changes.

## Stochastic Chant Generator Guidelines
- Implement a decay/return-to-dominant bias after trespass events (notes above the dominant ceiling) in the stochastic chant generator.

## UI Style Guidelines
- Explanatory text in the UI should be light gray, not blue-green shades. Apply this style preference to the Gregorian Chant Studio.
- Provide immediate live preview in settings dialogs for visual adjustments (e.g., piano roll beat-line opacity). Apply changes live while the dialog is open. Persist changes only when the user confirms with OK; Cancel must revert to the previous settings.
- Do NOT implement behavior or logic for new UI elements beyond what is explicitly requested. Only wire up the UI structure (buttons, menus, event handler stubs). Never assume what the user intends for click handlers or business logic — this project (Zylafaun) has unique approaches that differ from any existing music software. Wait for explicit instructions before implementing any functionality.

## Formal Modules Behavior
- Formal Modules in the chant system provide DEFAULT CUSTOMARY behavior (phrase ordering, texture states), not mandates. 
- Nothing is obligatory - everything is typed, tagged, and parameterized. 
- The system provides historically-informed defaults but users retain full creative control. 
- This is a "modal playground" not a "chant enforcer".

## Antiphon Opening Phrase Guidelines
- In the Gregorian chant system, use "Prime Colon" (not "First Colon" or "Opening Phrase") for the opening phrase-level element in antiphons. The term "prime" captures both "first" and "priming the pump" (establishing modal context).

## Instruction File Changes
- Always ask the user before making changes to instruction files or copilot instructions. Never make unilateral decisions that don't align with the user's specific goals — always ask first.

## Interval Threshold Guidelines
- Use a named value initialized to a diatonic third for relative-extrema interval thresholds, allowing for easy adjustments (e.g., changing to a fourth later).

## Terminal Command Guidelines
- Terminal commands are enabled. Keep operations non-interactive and short where possible.

## Code Comments and Documentation
- Explain code when its function or rationale are not obvious. Assume future readers may be more musician than programmer, so favor comments that name the musical or domain intent behind the code (the "why"), not just restate the syntax.
- Be especially explicit where structure could be mistaken for a mistake — symmetric or repeated constraints, deliberately narrow ranges, magic-looking modal-degree literals, and any place where changing one side of a pair would silently break a domain invariant.
- When a value comes from music theory (mode, finalis, tenor, confinalis, ambitus, cadence type, etc.), say so in the comment so the reader doesn't have to reverse-engineer it from the number.
- Explain deliberate structure (e.g., symmetric constraints, intentional duplication, performance-driven layout) for future readers' understanding.
- Place comments adjacent to the relevant code (above functions, classes, or complex blocks) and keep them concise and focused on rationale, trade-offs, and assumptions.
- Update or remove comments when code changes; ensure comments do not drift out of date.
- Use inline TODOs only to indicate required future work and include a brief reason and expected outcome.
- Do not include secrets (credentials, tokens) in comments.

## Doubly Linked List Implementation
- Implement the doubly linked list using an array-backed structure optimized to fit hot data in CPU cache, with rapid-access data kept in arrays.
- The array-backed structure must be the sole runtime path for notes and events in channel bars; managed LinkedList-based paths should not remain active.

## ID Naming Convention
- IDs should never contain spaces. Underscores are acceptable as separators in IDs. This applies to programmatic identifiers like CadencePattern.Id.

## Verification Questions

Can you answer these without reading the file? If not, READ IT NOW:

1. What is 1 whole note in chronons?
2. What must Span parameters always be named?
3. Is "I?V?I" (with em dash) allowed in C# string literals?
4. What precedence value is higher priority: 0 or 100?
5. Should `SurfaceSpanStore.Query` be called with `time` or `length` parameter?

---

## Enforcement

Users are instructed to:
1. Ask you to confirm you've read the file if you don't acknowledge
2. Reject code changes that violate documented principles
3. Report systematic violations for improvement

**File Version:** 1.3  
**Last Updated:** 2025-12-09  
**Path:** `/MANDATORY_READING_FOR_LLM.md`
