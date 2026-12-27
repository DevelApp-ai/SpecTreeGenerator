namespace SpecTreeGenerator.Common.Models
{
    /// <summary>
    /// Per-project guardrails for the spec tree, serialized as the
    /// <c>hierarchy_policy</c> block in spectree.json. Every value defaults to
    /// null (unset): depth is unbounded unless <see cref="MaxDepth"/> is set, and
    /// prompt budgets are the practical bound on tree size when configured.
    /// </summary>
    public class HierarchyPolicy
    {
        /// <summary>
        /// Maximum hierarchy depth to allow, or null for unbounded (the default).
        /// </summary>
        public int? MaxDepth { get; set; }

        /// <summary>
        /// Per-node prompt budget in characters, or null for no per-node cap.
        /// </summary>
        public int? NodeBudgetChars { get; set; }

        /// <summary>
        /// Budget in characters for the whole root-to-node prompt chain, or null
        /// for no total cap.
        /// </summary>
        public int? TotalPromptBudgetChars { get; set; }

        /// <summary>
        /// Maximum nesting depth of business-conditional splits (one child intent
        /// per branch of an if/else/switch over a business discriminator), or
        /// null for no cap.
        /// </summary>
        public int? MaxConditionalDepth { get; set; }
    }

    /// <summary>
    /// The type of a typed reference edge between two spec nodes. The type
    /// supports structural direction and cycle checks. H6 proof obligations,
    /// dependency blocking and consumer trust are separate evidence concerns
    /// and are not discharged by this enum or by structural validation.
    /// </summary>
    public enum SpecEdgeType
    {
        /// <summary>
        /// Child reuses a parent's contract. <c>FromId</c> is the inheriting
        /// child and <c>ToId</c> is an ancestor. Inherited obligations and
        /// refinement evidence require separate H6 verification.
        /// </summary>
        Inherits,

        /// <summary>
        /// Lateral pointer from the referencing node to the referenced node.
        /// Cycle-checked. Exact version binding and informational, dependency
        /// and trusted-input semantics require separate H6 evidence records.
        /// </summary>
        References,

        /// <summary>
        /// Has-a relationship: <c>FromId</c> is the composed parent and
        /// <c>ToId</c> is the composed child. Cycle-checked. Parent, interface,
        /// interaction and integration obligations, and non-transitive trust,
        /// require separate H6 evidence records.
        /// </summary>
        Composes
    }

    /// <summary>
    /// A typed, directed edge between two specification nodes. Endpoint meaning
    /// depends on <see cref="Type"/>; the edge itself is not proof or trust
    /// evidence.
    /// </summary>
    public class SpecEdge
    {
        /// <summary>Id of the node the edge starts from.</summary>
        public string FromId { get; set; } = string.Empty;

        /// <summary>Id of the node the edge points to.</summary>
        public string ToId { get; set; } = string.Empty;

        /// <summary>The edge type.</summary>
        public SpecEdgeType Type { get; set; }
    }
}