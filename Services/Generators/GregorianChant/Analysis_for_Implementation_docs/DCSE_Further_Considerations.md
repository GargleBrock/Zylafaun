# Technical Specification: Deterministic Chant Simulation Further Considerations (DCSE)

## 1. Taxonomic Framework
* **Component:** The primary functional unit (e.g., Antiphon, Hymn, or Tract). It is an assembly of functional elements rather than a static musical "work."
* **First Colon:** The first entire phrase of a Component. It is the initial "unfolding" that establishes all subsequent system parameters.
* **Incipit:** The melodic "seed" (opening fragment) of the First Colon.
* **Mediatio:** The structural midpoint cadence (logical suspension point) within a colon or psalm verse.
* **Differentia:** The variable terminal formula of a psalm tone. It is a **Dependent Variable** forced into melodic compliance by the starting pitch of the subsequent Component's First Colon.

---

## 2. Generative Hierarchy (Causal Order)
1.  **Pitch Contour (Formal Cause):** Generated according to Modal logic (Finalis, Tenor, and Ambitus).
2.  **Rhythmic Envelope (Efficient Cause):** A temporal "speech-pattern" calculated based on the generated pitch contour.
3.  **Constraint Satisfaction (Material Cause):** The intersection of melodic gravity, modal ethos, and terminal bridge requirements (Differentia).

---

## 3. Rhythmic Generation: The Pitch-Dictates-Time Model
**Rhythm is an attribute of the Melodic Shape.** The temporal duration ($d$) of any given pitch ($p_n$) is a calculated expression of its position and motion within the contour: $d(p_n) = f(Density, Mode, Gravity)$.

### Functional Parameters
| Parameter | Melodic Trigger | Rhythmic Effect |
| :--- | :--- | :--- |
| **Intervalic Gravity** | Large leaps (e.g., $> 3rd$, 4th, 5th). | **Mora Vocis:** Rhythmic lengthening to stabilize high-tension movement. |
| **Modal Tenor** | Sustained reciting pitches (Plateaus). | **Isometric Flow:** Stable, constant temporal values providing the "spine." |
| **Cadential Decay** | Approach to a **Mediatio** or terminal cadence. | **Deceleration:** Calculated lengthening to signal structural closure/rest. |
| **Contour Density** | High frequency of notes per segment. | **Compression:** Acceleration of rhythmic units to fit the melodic cluster. |
| **Arsis/Thesis** | Rising vs. Falling energy states. | **Momentum Shift:** Arsis (ascent) triggers urgency; Thesis (descent) triggers broadening. |

---

## 4. Operational Logic of the First Colon
* **Initialization of Mode:** Sets the Finalis and Tenor as global constants.
* **Differentia Targeting:** The starting pitch creates a **Target Value** for the system's look-ahead function.
* **Prosodic Template:** Establishes the temporal template for all subsequent Cola.

---

## 5. The Closed-Loop Constraint System
1.  **Mediatio Neutrality:** Fixed checkpoint to preserve Modal integrity.
2.  **Terminal Compliance (Force-Fit):** The engine scans the "Incipit" of the next First Colon to select/adjust the Differentia.
3.  **Taxigenetic Unfolding:** Every subsequent event is an inevitable result of the initial parameters.

---

## 6. Implementation Summary
* **Primary Independent Variable:** Pitch Contour (The a priori structure).
* **Primary Dependent Variable:** Rhythmic Duration (The a posteriori realization).
* **Mechanic:** Prosodic Mapping of melodic density and gravity.
