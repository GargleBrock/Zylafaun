# Blackboard

**Kind:** Technical term (software architecture)

The name comes from artificial-intelligence architecture: a blackboard system holds a shared data store on which independent knowledge sources post and read partial results, with a control regime deciding which source acts next. The Hearsay-II speech-understanding system is the classic statement of the design.

**In Zylafaun:** The blackboard is the shared repository through which abstractions (knowledge sources) coordinate while the deep-structure composition tree is constructed: they publish typed resources, read constraints such as meter, tempo, and key, and record completion for specific time spans, while the goal stack holds the state of construction. It also holds the attributes placed on the composition, its idioms, and the divisions and sections of its Sketch; a process recognizes an attribute by its symbol and uses it or declines it, and the Inspector lists which. Unlike the classic design, execution here is synchronous and direct — there is no asynchronous scheduler. The Blackboard view (on the View menu) shows this activity, and the Navigator (on the View menu) displays the tree under construction.

**See also:** Abstraction, Sheaf, Deep structure / Surface

**Sources:** Erman, Hayes-Roth, Lesser, Reddy, "The Hearsay-II Speech-Understanding System", ACM Computing Surveys 1980
