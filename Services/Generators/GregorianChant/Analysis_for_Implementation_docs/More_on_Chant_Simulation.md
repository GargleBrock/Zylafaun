# Specification v1.4: More on Chant Simulation

> **⚠️ PLAYGROUND PRINCIPLE:** This is a *modal playground*, not a *chant enforcer*.
> All thresholds, constants, and behavioral parameters described herein are **defaults derived from corpus analysis**.
> Users retain full creative control — nothing is obligatory. Everything is typed, tagged, and parameterized.

---

## 1. Structural Hierarchy
* **L1 (Composition):** Global context; defines `TargetMode`.
* **L2 (Component):** The "Antiphon" instance; tracks `ConfidenceVariable` (CV) and `AbsoluteAmbitus` (A_abs).
* **L3 (Phrase):** The temporal execution unit; manages melodic unfolding.
* **L4 (Machinery):** Functional Particulars: `Intonatio`, `DirectStart`, `Tenor`, `Terminatio`.

---

## 2. The Incipit: Gestalt & Stochastic Realization
The **Incipit** is a state of "raised expectation" rather than a fixed structural length.
* **Indeterminate Length:** Persists as long as `CV < StabilizationThreshold` (default: 0.90, **configurable**).
* **Bayesian Realization:** Each neume ($n$) updates the `CV` based on its modal weight.
* **Fuzzy Boundary Resolution:** When `CV >= StabilizationThreshold`, the L2 state transitions from `Incipient` to `Stabilized`.



[Image of Bayesian probability density function]


---

## 3. Gravity (G) and Pitch Density
* **Formula:** $G = A\_abs \times K\_mode$
* **Equilibrium Requirement:** A wide $A\_abs$ in the initial phrases triggers a high Gravity Coefficient.
* **Compensation:** High $G$ forces the L4 Machinery to increase **Pitch Density** around structural anchors (Final/Dominant).
* **Weighted Ambitus (Aw):** While $A\_abs$ remains technically wide, the standard deviation of pitch over time ($A\_w$) must contract in medial phrases to stabilize the component.



---

## 4. Modal Constants (K) for G-Calculation

**Note:** These are **corpus-derived defaults**. Users may override K values per mode via `ModeProfile` configuration.

| Mode | Species | Final (f) | Dominant (t) | K (Gravity) | Source |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **1** | Protus Auth. | D | A | 1.0 | Default |
| **2** | Protus Plag. | D | F | 1.2 | Default |
| **3** | Deuterus Auth. | E | C | 1.1 | Default |
| **4** | Deuterus Plag. | E | A | 1.3 | Default |
| **7** | Tetrardus Auth. | G | D | 1.0 | Default |
| **8** | Tetrardus Plag. | G | C | 1.2 | Default |

---

## 5. Execution Logic for Visual Studio Implementation
1.  **Initialize L2**: Set `TargetMode` and the corresponding `K` (from config or default).
2.  **Process L3[0]**: Trigger `Intonatio` ($L_4$). Record the resulting `A_abs`.
3.  **Update State**: Calculate $G$. Perform Bayesian update on `CV`.
4.  **Loop Medial Phrases**:
    * **If CV < StabilizationThreshold**: Execute `Intonatio`.
    * **If CV >= StabilizationThreshold**: Execute `DirectStart`.
    * **Bias**: Use $G$ to cluster `Tenor` neumes around the reciting tone ($t$), weighted by `DominantBiasStrength` (**configurable**).
5.  **Closure**: Execute `Terminatio` targeting the final ($f$).

---

## 6. Corpus Application: Deriving Parameters from CantusMelodyCorpus

### 6.1 Source Data Structure
The analysis draws from `GeneratedCantusMelodyCorpus`, which contains pre-compiled entries:

```csharp
record CantusMelodyEntry(
    string MelodyId,      // e.g., "002311m1" (Cantus ID + mode suffix)
    string Genre,         // e.g., "A" (Antiphon), "R" (Responsory), "" (unknown)
    int Mode,             // 1-8, or 0 if unknown
    string Raw,           // Volpiano string (melodic notation)
    ImmutableArray<int> RelativeSteps  // Pitch degrees relative to modal final
);
```

**Critical Filtering:**
* **Include:** Full melodies only (`IsFullMelody() == true`)
* **Exclude:** Schematics (psalm tone differentiae, cadence formulae with IDs like `mbos001`, `mtha001`)
* **Exclude:** Entries with `Mode == 0` (unknown mode)

### 6.2 Analysis Pipeline

For each mode (1–8), extract from filtered corpus:

| Derived Parameter | Corpus Computation | Purpose |
| :--- | :--- | :--- |
| **IncipitDegreeFrequency** | First pitch of each melody → frequency distribution | Bayesian prior for `CV` calculation |
| **DegreeFrequency** | All pitches → normalized histogram | Modal weight for `CV` updates |
| **AmbitusLow/High** | Min/max of `RelativeSteps` across melodies | Bounds for `A_abs` calculation |
| **DominantDensity** | Frequency of reciting tone (t) in medial positions | `G` coefficient validation |
| **PhraseContourPatterns** | Segmented `RelativeSteps` → contour archetypes | `Intonatio`/`Terminatio` templates |

### 6.3 Confidence Variable (CV) Bayesian Update

For each neume pitch $p$ in the incipit region:

$$CV_{n+1} = CV_n + (1 - CV_n) \times W(p, mode)$$

Where $W(p, mode)$ is derived from `DegreeFrequency[p]` normalized against mode-specific priors.

### 6.4 Gravity Coefficient Derivation

From corpus statistics:
1. Compute `A_abs` variance per mode from `AmbitusLow`/`AmbitusHigh` distributions
2. Derive empirical `K_mode` by analyzing pitch clustering around dominant in medial phrases
3. Validate against theoretical K values in Section 4

---

## 7. Output Data Format

### 7.1 Generated Statistics Record

```csharp
public sealed record ModeGravityStatistics(
    int Mode,
    double K,                          // Gravity constant (empirical or theoretical)
    double MeanAbsoluteAmbitus,        // Average A_abs across corpus
    double AmbitusVariance,            // Variance for normalization
    IReadOnlyDictionary<int, double> IncipitPriors,      // P(first_pitch | mode)
    IReadOnlyDictionary<int, double> ModalWeights,       // W(p, mode) for CV updates
    double DominantClusteringFactor    // Empirical pitch density around t
);
```

### 7.2 Runtime State Record

```csharp
public sealed record ComponentSimulationState(
    int TargetMode,
    double CV,                         // Current confidence variable [0.0, 1.0]
    int AbsoluteAmbitus,              // Current A_abs (expands during incipit)
    double G,                          // Current gravity coefficient
    ComponentPhase Phase              // Incipient | Stabilized | Terminal
);

public enum ComponentPhase { Incipient, Stabilized, Terminal }
```

### 7.3 Integration with Existing Infrastructure

The output integrates with existing corpus-derived infrastructure:

| Existing Class | Extension Point |
| :--- | :--- |
| `CantusModeStatistics` | Add `IncipitDegreeFrequency` (✓ already exists) |
| `ModeProfileDefaults` | Add `GravityConstant`, `AmbitusVariance` |
| `CorpusDerivedEmbeddedModeDefaults` | Expose `ModeGravityStatistics` per mode |
| `StochasticChantConfig` | Add `ComponentSimulationState` tracking |

### 7.4 Codegen Output Location

Generated statistics should be placed in:
```
Generated\Cantus\GeneratedModeGravityStatistics.cs
```

Following the pattern established by `GeneratedCantusMelodyCorpus.cs`:
* Static lazy-loaded cache
* Immutable data structures
* No runtime corpus parsing required

---

## 8. Parameterization & Configuration

### 8.1 Design Principle
> **NO HARDCODING.** All thresholds, weights, and behavioral constants must be:
> 1. Exposed as named parameters
> 2. Initialized from corpus-derived defaults
> 3. Overridable by user configuration

### 8.2 Configurable Parameters

| Parameter | Type | Default | Purpose |
| :--- | :--- | :--- | :--- |
| `StabilizationThreshold` | `double` | 0.90 | CV value triggering `Incipient → Stabilized` transition |
| `GravityConstant` | `double` | Mode-specific K | Multiplier for ambitus → gravity calculation |
| `DominantBiasStrength` | `double` | 1.0 | Weight for clustering around reciting tone |
| `AmbitusContractionRate` | `double` | 0.15 | Rate at which $A_w$ contracts in medial phrases |
| `BayesianUpdateFactor` | `double` | 1.0 | Scaling factor for CV updates |
| `MinimumIncipitLength` | `int` | 3 | Minimum neumes before CV can trigger stabilization |
| `MaximumIncipitLength` | `int` | 12 | Hard cap on incipit region (safety valve) |
| `TerminalDecayFactor` | `double` | 1.2 | Rhythmic lengthening multiplier for cadences |

### 8.3 Configuration Record

```csharp
public sealed record ComponentSimulationConfig
{
    // Thresholds
    public double StabilizationThreshold { get; init; } = 0.90;
    public int MinimumIncipitLength { get; init; } = 3;
    public int MaximumIncipitLength { get; init; } = 12;

    // Gravity & Density
    public double? GravityConstantOverride { get; init; } = null;  // null = use corpus-derived K
    public double DominantBiasStrength { get; init; } = 1.0;
    public double AmbitusContractionRate { get; init; } = 0.15;

    // Bayesian Updates
    public double BayesianUpdateFactor { get; init; } = 1.0;

    // Cadential Behavior
    public double TerminalDecayFactor { get; init; } = 1.2;

    // Feature Flags (enable/disable behaviors)
    public bool EnableGravityCompensation { get; init; } = true;
    public bool EnableBayesianIncipit { get; init; } = true;
    public bool EnableCadentialDecay { get; init; } = true;
}
```

### 8.4 Integration with StochasticChantConfig

The `ComponentSimulationConfig` should be nested within or referenced by `StochasticChantConfig`:

```csharp
public class StochasticChantConfig
{
    // ... existing properties ...

    /// <summary>
    /// Configuration for L2 Component simulation (CV, Gravity, Phase transitions).
    /// All parameters are defaults; user may override any value.
    /// </summary>
    public ComponentSimulationConfig SimulationConfig { get; set; } = new();
}
```

### 8.5 Runtime Override Example

```csharp
// User wants faster stabilization and weaker gravity:
var config = new ComponentSimulationConfig
{
    StabilizationThreshold = 0.75,      // Faster modal "lock-in"
    GravityConstantOverride = 0.8,      // Weaker pull toward anchors
    DominantBiasStrength = 0.5,         // More melodic freedom
    EnableCadentialDecay = false        // No rhythmic lengthening at cadences
};
```

### 8.6 UI Exposure

Parameters should be exposed in the Gregorian Chant Studio via:
* **ModeProfileEditorControl** — per-mode K values, ambitus constraints
* **StochasticChantGenerator.xaml** — simulation thresholds, feature toggles
* **Future: ComponentSimulationPanel** — real-time CV/G visualization with sliders
