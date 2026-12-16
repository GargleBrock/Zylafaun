# Abstraction

**Kind:** Zylafaun's own term

An Abstraction is Zylafaun's base type for a knowledge source in the deep-structure composition system: a component that constructs one aspect of the composition — a rhythm layer, a tempo function, a pitch structure — over declared time spans, publishes its results as resources, and declares the resources it depends on. Construction runs from the root of the composition tree toward the surface: an abstraction completes only after its immediate children complete, publishes only coherent spans, records localized overrides with their span bounds and provenance, and may backtrack internally without changing the surface.

**In Zylafaun:** Machinery vocabulary of the deep-structure system: abstractions coordinate through the blackboard, their construction goals form the goal stack, and the tree they build is what the Navigator (on the View menu) displays. The word appears on no surface itself.

**See also:** Blackboard, Sheaf, Deep structure / Surface

**Sources:** Zylafaun's own vocabulary
