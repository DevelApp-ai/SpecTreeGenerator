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
    /// The type of a typed reference edge between two spec nodes. The type is
    /// what makes the hierarchy machine-checkable: inherits points upward only,
    /// references points laterally and must be acyclic, composes is a has-a edge.
    /// </summary>
    public enum SpecEdgeType
    {
        /// <summary>Child reuses a parent's contract. Upward-only.</summary>
        Inherits,

        /// <summary>Lateral pointer to a sibling subtree. Cycle-checked.</summary>
        References,

        /// <summary>Has-a relationship between a whole and its part.</summary>
        Composes
    }

    /// <summary>
    /// A typed, directed edge between two specification nodes.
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