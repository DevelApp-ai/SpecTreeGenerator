using System.Globalization;

namespace SpecTreeGenerator.Evidence;

/// <summary>Deterministic manifest validation and evidence evaluation per TDS-0002 sections 5, 7, 8 and 10.2.
/// The validator never calls an LLM, never executes a prover and never reads the clock or the network.</summary>
public static class EvidenceValidator
{
    private static readonly string[] Limitations =
    {
        "M1 hierarchy discharge proxy: Intent-Seat-approved refinement records are not modeled yet.",
        "M1 freshness tracks configuration drift through the receipt verifier binding only.",
    };

    /// <summary>Structural validation: schema shape, unique IDs, cross references, list duplicates,
    /// typed-edge rules, the dependsOn discharge proxy and dependency cycles.</summary>
    public static ManifestValidationResult ValidateManifest(EvidenceManifest manifest)
    {
        List<string> errors = new();
        Dictionary<string, Obligation> obligations = new(StringComparer.Ordinal);
        ValidateGlobal(manifest, errors);
        ValidateObligations(manifest, obligations, errors);
        ValidateHierarchy(manifest, obligations, errors);
        ValidateAssumptions(manifest, errors);
        ValidateTrustDecisions(manifest, obligations, errors);
        ValidateDependencyCycles(manifest, obligations, errors);
        return new ManifestValidationResult(errors);
    }

    /// <summary>Evaluates the five evidence facets and the derived current proof claim for every obligation.</summary>
    public static EvidenceEvaluationResult Evaluate(EvidenceManifest manifest, EvidenceValidatorOptions? options = null)
    {
        EvidenceValidatorOptions evaluatedOptions = options ?? new EvidenceValidatorOptions();
        ManifestValidationResult structural = ValidateManifest(manifest);
        List<EvidenceProjection> projections = new();
        if (!structural.IsValid)
        {
            foreach (Obligation obligation in manifest.Obligations)
            {
                projections.Add(FailClosedProjection(manifest, obligation, evaluatedOptions, structural));
            }

            return new EvidenceEvaluationResult(structural, projections);
        }

        Dictionary<string, ObligationState> states = new(StringComparer.Ordinal);
        foreach (Obligation obligation in manifest.Obligations)
        {
            ObligationState state = new(obligation);
            EvaluateObligation(manifest, obligation, evaluatedOptions, state);
            states[obligation.Id] = state;
        }

        PropagateDependencyBlocking(states);
        foreach (ObligationState state in states.Values)
        {
            EvaluateTrust(manifest, state.Obligation, evaluatedOptions, state);
        }

        foreach (Obligation obligation in manifest.Obligations)
        {
            projections.Add(BuildProjection(manifest, states[obligation.Id], evaluatedOptions));
        }

        return new EvidenceEvaluationResult(structural, projections);
    }

    private static void ValidateGlobal(EvidenceManifest manifest, List<string> errors)
    {
        if (manifest.Repository.Length == 0)
        {
            errors.Add("manifest.repository must not be empty.");
        }

        if (!IsCommitSha(manifest.Commit))
        {
            errors.Add($"manifest.commit '{manifest.Commit}' is not a full commit SHA.");
        }

        if (!IsCommitSha(manifest.SpecTree.Commit))
        {
            errors.Add($"manifest.specTree.commit '{manifest.SpecTree.Commit}' is not a full commit SHA.");
        }

        if (!EvidenceHashing.IsSha256Hex(manifest.SpecTree.RootHash))
        {
            errors.Add("manifest.specTree.rootHash is not a valid sha-256 hash.");
        }
    }

    private static void ValidateObligations(EvidenceManifest manifest, Dictionary<string, Obligation> obligations, List<string> errors)
    {
        foreach (Obligation obligation in manifest.Obligations)
        {
            if (!obligations.TryAdd(obligation.Id, obligation))
            {
                errors.Add($"duplicate obligation id '{obligation.Id}'.");
                continue;
            }

            ValidateApprovalReference(obligation.Id, "intent", obligation.Intent.Approval, errors);
            ValidateApprovalReference(obligation.Id, "contract", obligation.Contract.Approval, errors);
            if (!EvidenceHashing.IsSha256Hex(obligation.Intent.Sha256))
            {
                errors.Add($"obligation '{obligation.Id}' intent.sha256 is not a valid sha-256 hash.");
            }

            if (!EvidenceHashing.IsSha256Hex(obligation.Contract.Sha256))
            {
                errors.Add($"obligation '{obligation.Id}' contract.sha256 is not a valid sha-256 hash.");
            }

            foreach (TestBinding test in obligation.Tests)
            {
                if (!EvidenceHashing.IsSha256Hex(test.Sha256))
                {
                    errors.Add($"obligation '{obligation.Id}' tests '{test.Path}' sha256 is not a valid sha-256 hash.");
                }
            }

            foreach (ImplementationBinding implementation in obligation.Implementation)
            {
                if (!IsCommitSha(implementation.Commit))
                {
                    errors.Add($"obligation '{obligation.Id}' implementation '{implementation.Path}' commit is not a full commit SHA.");
                }

                if (!EvidenceHashing.IsSha256Hex(implementation.Sha256))
                {
                    errors.Add($"obligation '{obligation.Id}' implementation '{implementation.Path}' sha256 is not a valid sha-256 hash.");
                }
            }

            if (!EvidenceHashing.IsSha256Hex(obligation.Backend.ImageDigest)
                && !string.Equals(obligation.Backend.ImageDigest, "not-applicable", StringComparison.Ordinal))
            {
                errors.Add($"obligation '{obligation.Id}' backend.imageDigest must be a sha-256 digest or 'not-applicable'.");
            }

            if (obligation.Receipt is not null && !EvidenceHashing.IsSha256Hex(obligation.Receipt.Sha256))
            {
                errors.Add($"obligation '{obligation.Id}' receipt.sha256 is not a valid sha-256 hash.");
            }

            ValidateIdList(obligation.Id, "assumptionIds", obligation.AssumptionIds, errors);
            ValidateIdList(obligation.Id, "dependsOnObligationIds", obligation.DependsOnObligationIds, errors);
            foreach (string assumptionId in obligation.AssumptionIds)
            {
                if (!ContainsId(manifest.Assumptions, assumptionId))
                {
                    errors.Add($"obligation '{obligation.Id}' references unknown assumption '{assumptionId}'.");
                }
            }

            foreach (string dependencyId in obligation.DependsOnObligationIds)
            {
                if (!obligations.ContainsKey(dependencyId) && !ContainsObligationId(manifest.Obligations, dependencyId))
                {
                    errors.Add($"obligation '{obligation.Id}' references unknown dependency obligation '{dependencyId}'.");
                }
            }
        }
    }

    private static void ValidateApprovalReference(string obligationId, string context, ApprovalReference approval, List<string> errors)
    {
        if (approval.Pr.Length == 0)
        {
            errors.Add($"obligation '{obligationId}' {context} approval PR must not be empty.");
        }
    }

    private static void ValidateHierarchy(EvidenceManifest manifest, Dictionary<string, Obligation> obligations, List<string> errors)
    {
        HashSet<string> edgeIds = new(StringComparer.Ordinal);
        foreach (HierarchyEdge edge in manifest.HierarchyObligations)
        {
            if (!edgeIds.Add(edge.Id))
            {
                errors.Add($"duplicate hierarchy obligation id '{edge.Id}'.");
                continue;
            }

            if (edge.ObligationId.Length > 0 && !obligations.TryGetValue(edge.ObligationId, out _))
            {
                errors.Add($"hierarchy obligation '{edge.Id}' references unknown obligation '{edge.ObligationId}'.");
            }

            ValidateIdList(edge.Id, "requiredObligationIds", edge.RequiredObligationIds, errors);
            ValidateIdList(edge.Id, "interactionObligationIds", edge.InteractionObligationIds, errors);
            foreach (string requiredId in edge.RequiredObligationIds)
            {
                if (!obligations.ContainsKey(requiredId))
                {
                    errors.Add($"hierarchy obligation '{edge.Id}' references unknown required obligation '{requiredId}'.");
                }
            }

            foreach (string interactionId in edge.InteractionObligationIds)
            {
                if (!obligations.ContainsKey(interactionId))
                {
                    errors.Add($"hierarchy obligation '{edge.Id}' references unknown interaction obligation '{interactionId}'.");
                }
            }

            ValidateEdgeSemantics(manifest, edge, obligations, errors);
        }
    }

    private static void ValidateEdgeSemantics(EvidenceManifest manifest, HierarchyEdge edge, Dictionary<string, Obligation> obligations, List<string> errors)
    {
        if (edge.Type == EdgeType.References)
        {
            if (edge.ReferenceKind is null)
            {
                errors.Add($"hierarchy obligation '{edge.Id}' of type 'references' must declare referenceKind.");
                return;
            }

            if (edge.ReferenceKind == ReferenceKind.Dependency)
            {
                ValidateDischarge(manifest, edge, obligations, errors);
            }

            return;
        }

        if (edge.ReferenceKind is not null)
        {
            errors.Add($"hierarchy obligation '{edge.Id}' of type '{EdgeTypeText(edge.Type)}' must not declare referenceKind.");
            return;
        }

        ValidateDischarge(manifest, edge, obligations, errors);
    }

    private static void ValidateDischarge(EvidenceManifest manifest, HierarchyEdge edge, Dictionary<string, Obligation> obligations, List<string> errors)
    {
        if (!obligations.TryGetValue(edge.ObligationId, out Obligation? obligation))
        {
            return;
        }

        foreach (string requiredId in edge.RequiredObligationIds)
        {
            if (!ContainsObligationId(manifest.Obligations, requiredId))
            {
                continue;
            }

            if (!obligation.DependsOnObligationIds.Contains(requiredId, StringComparer.Ordinal))
            {
                errors.Add($"hierarchy obligation '{edge.Id}' requires '{requiredId}' but obligation '{edge.ObligationId}' does not list it in dependsOnObligationIds.");
            }
        }
    }

    private static void ValidateAssumptions(EvidenceManifest manifest, List<string> errors)
    {
        HashSet<string> assumptionIds = new(StringComparer.Ordinal);
        foreach (AssumptionRecord assumption in manifest.Assumptions)
        {
            if (!assumptionIds.Add(assumption.Id))
            {
                errors.Add($"duplicate assumption id '{assumption.Id}'.");
                continue;
            }

            if (assumption.Source.ArtifactPath.Length == 0)
            {
                errors.Add($"assumption '{assumption.Id}' source artifactPath must not be empty.");
            }

            if (!EvidenceHashing.IsSha256Hex(assumption.Source.Sha256))
            {
                errors.Add($"assumption '{assumption.Id}' source sha256 is not a valid sha-256 hash.");
            }
        }
    }

    private static void ValidateTrustDecisions(EvidenceManifest manifest, Dictionary<string, Obligation> obligations, List<string> errors)
    {
        HashSet<string> trustIds = new(StringComparer.Ordinal);
        foreach (TrustDecision decision in manifest.TrustDecisions)
        {
            if (!trustIds.Add(decision.Id))
            {
                errors.Add($"duplicate trust decision id '{decision.Id}'.");
                continue;
            }

            if (decision.Consumer.Length == 0)
            {
                errors.Add($"trust decision '{decision.Id}' consumer must not be empty.");
            }

            if (decision.ApprovedBy.Length == 0)
            {
                errors.Add($"trust decision '{decision.Id}' approvedBy must not be empty.");
            }

            ValidateIdList(decision.Id, "assumptionIds", decision.AssumptionIds, errors);
            ValidateIdList(decision.Id, "obligationIds", decision.ObligationIds, errors);
            ValidateIdList(decision.Id, "boundArtifactHashes", decision.BoundArtifactHashes, errors);
            foreach (string assumptionId in decision.AssumptionIds)
            {
                if (!ContainsId(manifest.Assumptions, assumptionId))
                {
                    errors.Add($"trust decision '{decision.Id}' references unknown assumption '{assumptionId}'.");
                }
            }

            foreach (string obligationId in decision.ObligationIds)
            {
                if (!obligations.ContainsKey(obligationId))
                {
                    errors.Add($"trust decision '{decision.Id}' references unknown obligation '{obligationId}'.");
                }
            }

            foreach (string boundHash in decision.BoundArtifactHashes)
            {
                if (!EvidenceHashing.IsSha256Hex(boundHash))
                {
                    errors.Add($"trust decision '{decision.Id}' bound artifact hash is not a valid sha-256 hash.");
                }
            }
        }
    }

    private static void ValidateDependencyCycles(EvidenceManifest manifest, Dictionary<string, Obligation> obligations, List<string> errors)
    {
        foreach (Obligation obligation in manifest.Obligations)
        {
            if (ReachesSelf(obligations, obligation))
            {
                errors.Add($"dependency cycle detected involving '{obligation.Id}'.");
            }
        }
    }

    private static bool ReachesSelf(Dictionary<string, Obligation> obligations, Obligation start)
    {
        HashSet<string> visited = new(StringComparer.Ordinal);
        Queue<string> pending = new();
        foreach (string dependencyId in start.DependsOnObligationIds)
        {
            pending.Enqueue(dependencyId);
        }

        while (pending.Count > 0)
        {
            string currentId = pending.Dequeue();
            if (string.Equals(currentId, start.Id, StringComparison.Ordinal))
            {
                return true;
            }

            if (!visited.Add(currentId))
            {
                continue;
            }

            if (obligations.TryGetValue(currentId, out Obligation? current))
            {
                foreach (string dependencyId in current.DependsOnObligationIds)
                {
                    pending.Enqueue(dependencyId);
                }
            }
        }

        return false;
    }

    private static void ValidateIdList(string ownerId, string listName, IReadOnlyList<string> values, List<string> errors)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string value in values)
        {
            if (!seen.Add(value))
            {
                errors.Add($"{ownerId} {listName} contains duplicate entries.");
                return;
            }

            if (value.Length == 0)
            {
                errors.Add($"{ownerId} {listName} must not contain empty entries.");
                return;
            }
        }
    }

    private static void EvaluateObligation(EvidenceManifest manifest, Obligation obligation, EvidenceValidatorOptions options, ObligationState state)
    {
        bool intentApproved = IsApprovedBy(obligation.Intent.Approval, options.Approvals, obligation.Intent.Sha256, state.SemanticReasons, $"obligation '{obligation.Id}' intent");
        bool contractApproved = IsApprovedBy(obligation.Contract.Approval, options.Approvals, obligation.Contract.Sha256, state.SemanticReasons, $"obligation '{obligation.Id}' contract");
        state.Semantic = intentApproved && contractApproved ? SemanticState.Approved : SemanticState.Candidate;

        CheckArtifact(options.Artifacts, obligation.Intent.Path, obligation.Intent.Sha256, $"obligation '{obligation.Id}' intent", state.ValidationReasons, state.StaleReasons);
        CheckArtifact(options.Artifacts, obligation.Contract.Path, obligation.Contract.Sha256, $"obligation '{obligation.Id}' contract", state.ValidationReasons, state.StaleReasons);
        foreach (TestBinding test in obligation.Tests)
        {
            CheckArtifact(options.Artifacts, test.Path, test.Sha256, $"obligation '{obligation.Id}' test '{test.Path}'", state.ValidationReasons, state.StaleReasons);
        }

        foreach (ImplementationBinding implementation in obligation.Implementation)
        {
            CheckArtifact(options.Artifacts, implementation.Path, implementation.Sha256, $"obligation '{obligation.Id}' implementation '{implementation.Path}'", state.ValidationReasons, state.StaleReasons);
            if (!string.Equals(implementation.Commit, manifest.Commit, StringComparison.Ordinal))
            {
                state.ValidationReasons.Add($"obligation '{obligation.Id}' implementation '{implementation.Path}' commit '{implementation.Commit}' does not match manifest commit '{manifest.Commit}'.");
            }
        }

        if (options.RequestedCommit is not null && !string.Equals(options.RequestedCommit, manifest.Commit, StringComparison.Ordinal))
        {
            state.StaleReasons.Add($"requested commit '{options.RequestedCommit}' differs from manifest commit '{manifest.Commit}'.");
        }

        if (obligation.Receipt is not null)
        {
            EvaluateReceipt(manifest, obligation, obligation.Receipt, options, state);
        }

        state.Validation = state.ValidationReasons.Count == 0 ? ValidationFacet.Validated : ValidationFacet.Invalid;
        state.Freshness = state.StaleReasons.Count == 0 ? FreshnessFacet.Current : FreshnessFacet.Stale;
    }

    private static bool IsApprovedBy(ApprovalReference reference, IApprovalAuthority authority, string artifactHash, List<string> reasons, string context)
    {
        ApprovalDecision decision = authority.GetApproval(reference.Pr);
        if (!decision.Exists)
        {
            reasons.Add($"{context} approval PR '{reference.Pr}' is unknown to the approval authority.");
            return false;
        }

        if (!decision.Merged)
        {
            reasons.Add($"{context} approval PR '{reference.Pr}' is not merged.");
            return false;
        }

        if (decision.Approvers.Count > 0 && !decision.Approvers.Contains(reference.Actor, StringComparer.Ordinal))
        {
            reasons.Add($"{context} approval PR '{reference.Pr}' was not approved by actor '{reference.Actor}'.");
            return false;
        }

        string normalized = EvidenceHashing.NormalizeHash(artifactHash);
        if (decision.BoundArtifactHashes.Count > 0
            && !decision.BoundArtifactHashes.Select(EvidenceHashing.NormalizeHash).Contains(normalized, StringComparer.Ordinal))
        {
            reasons.Add($"{context} approval PR '{reference.Pr}' does not bind artifact hash '{normalized}'.");
            return false;
        }

        return true;
    }

    private static void CheckArtifact(IArtifactSource artifacts, string path, string boundHash, string context, List<string> validationReasons, List<string> staleReasons)
    {
        string? text = artifacts.GetArtifactText(path);
        if (text is null)
        {
            validationReasons.Add($"{context} artifact '{path}' is missing.");
            return;
        }

        string actual = EvidenceHashing.Sha256Hex(text);
        if (!string.Equals(EvidenceHashing.NormalizeHash(actual), EvidenceHashing.NormalizeHash(boundHash), StringComparison.Ordinal))
        {
            staleReasons.Add($"{context} artifact '{path}' changed since binding.");
        }
    }

    private static void EvaluateReceipt(EvidenceManifest manifest, Obligation obligation, ReceiptReference reference, EvidenceValidatorOptions options, ObligationState state)
    {
        string? text = options.Artifacts.GetArtifactText(reference.Path);
        if (text is null)
        {
            state.ValidationReasons.Add($"obligation '{obligation.Id}' receipt artifact '{reference.Path}' is missing.");
            state.Verification = VerificationFacet.Error;
            return;
        }

        string actualHash = EvidenceHashing.Sha256Hex(text);
        if (!string.Equals(EvidenceHashing.NormalizeHash(actualHash), EvidenceHashing.NormalizeHash(reference.Sha256), StringComparison.Ordinal))
        {
            state.StaleReasons.Add($"obligation '{obligation.Id}' receipt bytes at '{reference.Path}' changed since binding.");
            state.ValidationReasons.Add($"obligation '{obligation.Id}' receipt binding no longer matches the receipt bytes.");
            state.Verification = VerificationFacet.Error;
            return;
        }

        ReceiptParseResult parsed = ReceiptParser.Parse(text);
        if (parsed.Receipt is null)
        {
            foreach (string error in parsed.Errors)
            {
                state.ValidationReasons.Add($"obligation '{obligation.Id}' receipt parse failed: {error}");
            }

            state.Verification = VerificationFacet.Error;
            return;
        }

        VerificationReceipt receipt = parsed.Receipt;
        string expectedHash = "sha256:" + ReceiptParser.ComputeIntegrityHash(receipt);
        if (!string.Equals(receipt.ReceiptHash, expectedHash, StringComparison.OrdinalIgnoreCase))
        {
            state.ValidationReasons.Add($"obligation '{obligation.Id}' receipt integrity hash mismatch.");
            state.Verification = VerificationFacet.Error;
            return;
        }

        List<string> bindingReasons = new();
        if (!string.Equals(receipt.ObligationId, obligation.Id, StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt names obligation '{receipt.ObligationId}'.");
        }

        if (!string.Equals(receipt.Repository, manifest.Repository, StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt repository '{receipt.Repository}' does not match '{manifest.Repository}'.");
        }

        if (!string.Equals(receipt.Commit, manifest.Commit, StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt commit '{receipt.Commit}' does not match manifest commit '{manifest.Commit}'.");
        }

        if (!string.Equals(receipt.CiProvider, obligation.Ci.Provider, StringComparison.Ordinal)
            || !string.Equals(receipt.CiRunId, obligation.Ci.RunId, StringComparison.Ordinal)
            || !string.Equals(receipt.CiRunAttempt, obligation.Ci.RunAttempt, StringComparison.Ordinal)
            || !string.Equals(receipt.CiCheckRunId, obligation.Ci.CheckRunId, StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt CI identity does not match the manifest CI reference.");
        }

        if (!string.Equals(EvidenceHashing.NormalizeHash(receipt.IntentSha256), EvidenceHashing.NormalizeHash(obligation.Intent.Sha256), StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt intent hash does not match the manifest binding.");
        }

        if (!string.Equals(EvidenceHashing.NormalizeHash(receipt.ContractSha256), EvidenceHashing.NormalizeHash(obligation.Contract.Sha256), StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt contract hash does not match the manifest binding.");
        }

        string testsAggregate = AggregateArtifactHashes(obligation.Tests, static test => test.Sha256);
        if (!string.Equals(EvidenceHashing.NormalizeHash(receipt.TestsSha256), testsAggregate, StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt tests hash does not match the aggregate of the manifest test bindings.");
        }

        string implementationAggregate = AggregateArtifactHashes(obligation.Implementation, static implementation => implementation.Sha256);
        if (!string.Equals(EvidenceHashing.NormalizeHash(receipt.ImplementationSha256), implementationAggregate, StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt implementation hash does not match the aggregate of the manifest implementation bindings.");
        }

        string dependencyAggregate = AggregateDependencyHashes(manifest, obligation);
        if (!string.Equals(EvidenceHashing.NormalizeHash(receipt.DependencySha256), dependencyAggregate, StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt dependency hash does not match the aggregate of the depended-on contracts.");
        }

        if (!string.Equals(EvidenceHashing.NormalizeHash(receipt.SpecTreeRootSha256), EvidenceHashing.NormalizeHash(manifest.SpecTree.RootHash), StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt SpecTree root hash does not match the manifest binding.");
        }

        if (!SameSet(receipt.AssumptionIds, obligation.AssumptionIds))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt assumption set does not match the manifest binding.");
        }

        if (!string.Equals(receipt.ManifestPath, EvidenceManifestPaths.DefaultManifestPath, StringComparison.Ordinal))
        {
            bindingReasons.Add($"obligation '{obligation.Id}' receipt manifestPath '{receipt.ManifestPath}' does not match the pilot manifest path.");
        }

        if (bindingReasons.Count > 0)
        {
            state.ValidationReasons.AddRange(bindingReasons);
            state.Verification = VerificationFacet.Error;
            return;
        }

        if (!string.Equals(receipt.BackendId, obligation.Backend.Id, StringComparison.Ordinal)
            || !string.Equals(receipt.BackendVersion, obligation.Backend.Version, StringComparison.Ordinal)
            || !string.Equals(EvidenceHashing.NormalizeHash(receipt.BackendImageDigest), EvidenceHashing.NormalizeHash(obligation.Backend.ImageDigest), StringComparison.Ordinal))
        {
            state.StaleReasons.Add($"obligation '{obligation.Id}' verifier changed since receipt binding.");
        }

        List<string> ciReasons = new();
        CiRunDecision run = options.CiRuns.GetRun(obligation.Ci.Provider, obligation.Ci.RunId);
        if (!run.Exists)
        {
            ciReasons.Add($"obligation '{obligation.Id}' CI run '{obligation.Ci.Provider}/{obligation.Ci.RunId}' is unknown to the CI run authority.");
        }
        else if (!run.Success)
        {
            ciReasons.Add($"obligation '{obligation.Id}' CI run '{obligation.Ci.RunId}' did not complete successfully.");
        }
        else if (!string.Equals(run.RunAttempt, obligation.Ci.RunAttempt, StringComparison.Ordinal))
        {
            ciReasons.Add($"obligation '{obligation.Id}' CI run attempt mismatch: the manifest binds '{obligation.Ci.RunAttempt}' but the run authority reports '{run.RunAttempt}'.");
        }
        else if (run.HeadCommit.Length > 0 && !string.Equals(run.HeadCommit, manifest.Commit, StringComparison.Ordinal))
        {
            ciReasons.Add($"obligation '{obligation.Id}' CI run head commit '{run.HeadCommit}' does not match manifest commit '{manifest.Commit}'.");
        }

        if (ciReasons.Count > 0)
        {
            state.ValidationReasons.AddRange(ciReasons);
            state.Verification = VerificationFacet.Error;
            return;
        }

        ReceiptVerdict? verdict = ReceiptParser.TryGetVerdict(receipt.Verdict);
        if (verdict == ReceiptVerdict.Proved)
        {
            state.Verification = VerificationFacet.Proved;
        }
        else if (verdict == ReceiptVerdict.Refuted)
        {
            state.Verification = VerificationFacet.Refuted;
        }
        else if (verdict == ReceiptVerdict.Inconclusive)
        {
            state.Verification = VerificationFacet.Inconclusive;
        }
        else
        {
            state.Verification = VerificationFacet.Error;
        }
    }

    private static string AggregateArtifactHashes<T>(IReadOnlyList<T> bindings, Func<T, string> hashSelector)
    {
        List<string> hashes = new();
        foreach (T binding in bindings)
        {
            hashes.Add(hashSelector(binding));
        }

        return EvidenceHashing.AggregateHash(hashes);
    }

    private static string AggregateDependencyHashes(EvidenceManifest manifest, Obligation obligation)
    {
        List<string> hashes = new();
        foreach (string dependencyId in obligation.DependsOnObligationIds)
        {
            foreach (Obligation candidate in manifest.Obligations)
            {
                if (string.Equals(candidate.Id, dependencyId, StringComparison.Ordinal))
                {
                    hashes.Add(candidate.Contract.Sha256);
                    break;
                }
            }
        }

        return EvidenceHashing.AggregateHash(hashes);
    }

    private static bool SameSet(IReadOnlyList<string> left, IReadOnlyList<string> right)
    {
        if (left.Count != right.Count)
        {
            return false;
        }

        List<string> sortedLeft = new(left);
        List<string> sortedRight = new(right);
        sortedLeft.Sort(StringComparer.Ordinal);
        sortedRight.Sort(StringComparer.Ordinal);
        return sortedLeft.SequenceEqual(sortedRight, StringComparer.Ordinal);
    }

    private static void PropagateDependencyBlocking(Dictionary<string, ObligationState> states)
    {
        bool changed = true;
        while (changed)
        {
            changed = false;
            foreach (ObligationState state in states.Values)
            {
                foreach (string dependencyId in state.Obligation.DependsOnObligationIds)
                {
                    if (!states.TryGetValue(dependencyId, out ObligationState? dependency))
                    {
                        continue;
                    }

                    string? directReason = ComputeDirectDependencyReason(dependency);
                    if (directReason is not null && !state.DependencyReasons.Contains(directReason, StringComparer.Ordinal))
                    {
                        state.DependencyReasons.Add(directReason);
                        changed = true;
                    }

                    if (dependency.DependencyReasons.Count > 0)
                    {
                        string indirectReason = $"required dependency '{dependency.Obligation.Id}' is transitively blocked";
                        if (!state.DependencyReasons.Contains(indirectReason, StringComparer.Ordinal))
                        {
                            state.DependencyReasons.Add(indirectReason);
                            changed = true;
                        }
                    }
                }
            }
        }
    }

    private static string? ComputeDirectDependencyReason(ObligationState dependency)
    {
        if (dependency.Verification == VerificationFacet.Refuted)
        {
            return $"required dependency '{dependency.Obligation.Id}' evidence is refuted";
        }

        if (dependency.Verification == VerificationFacet.Inconclusive)
        {
            return $"required dependency '{dependency.Obligation.Id}' evidence is inconclusive";
        }

        if (dependency.Verification == VerificationFacet.Error)
        {
            return $"required dependency '{dependency.Obligation.Id}' evidence is error";
        }

        if (dependency.Validation == ValidationFacet.Invalid)
        {
            return $"required dependency '{dependency.Obligation.Id}' record is invalid";
        }

        if (dependency.Freshness == FreshnessFacet.Stale)
        {
            return $"required dependency '{dependency.Obligation.Id}' proof is stale";
        }

        return null;
    }

    private static void EvaluateTrust(EvidenceManifest manifest, Obligation obligation, EvidenceValidatorOptions options, ObligationState state)
    {
        if (options.Consumer is null)
        {
            state.Trust = TrustFacet.NotEvaluated;
            return;
        }

        if (options.EvaluationDate is null)
        {
            state.Trust = TrustFacet.Untrusted;
            state.TrustGapReasons.Add($"consumer '{options.Consumer}': evaluation date missing; trust currency cannot be established.");
            return;
        }

        foreach (string assumptionId in obligation.AssumptionIds)
        {
            AssumptionRecord? assumption = null;
            foreach (AssumptionRecord candidate in manifest.Assumptions)
            {
                if (string.Equals(candidate.Id, assumptionId, StringComparison.Ordinal))
                {
                    assumption = candidate;
                    break;
                }
            }

            if (assumption is null)
            {
                state.TrustGapReasons.Add($"consumer '{options.Consumer}': assumption '{assumptionId}' is not defined.");
                continue;
            }

            if (IsAssumptionCovered(manifest, obligation, assumption, options, state.TrustGapReasons))
            {
                state.TrustedAssumptions.Add(assumptionId);
            }
            else
            {
                state.TrustGapReasons.Add($"consumer '{options.Consumer}': assumption '{assumptionId}' has no current trusted decision covering obligation '{obligation.Id}'.");
            }
        }

        state.Trust = state.TrustGapReasons.Count == 0 ? TrustFacet.Trusted : TrustFacet.Untrusted;
    }

    private static bool IsAssumptionCovered(EvidenceManifest manifest, Obligation obligation, AssumptionRecord assumption, EvidenceValidatorOptions options, List<string> trustGapReasons)
    {
        string? firstGapReason = null;
        foreach (TrustDecision decision in manifest.TrustDecisions)
        {
            if (!string.Equals(decision.Consumer, options.Consumer, StringComparison.Ordinal))
            {
                continue;
            }

            if (!decision.ObligationIds.Contains(obligation.Id, StringComparer.Ordinal))
            {
                continue;
            }

            if (!decision.AssumptionIds.Contains(assumption.Id, StringComparer.Ordinal))
            {
                continue;
            }

            if (IsDecisionCurrent(decision, assumption, options, out string gapReason))
            {
                return true;
            }

            firstGapReason ??= gapReason;
        }

        if (firstGapReason is not null)
        {
            trustGapReasons.Add(firstGapReason);
        }

        return false;
    }

    private static bool IsDecisionCurrent(TrustDecision decision, AssumptionRecord assumption, EvidenceValidatorOptions options, out string gapReason)
    {
        ApprovalDecision approval = options.Approvals.GetApproval(decision.ApprovalPr);
        if (!approval.Exists || !approval.Merged)
        {
            gapReason = $"trust decision '{decision.Id}' approval PR '{decision.ApprovalPr}' is not merged.";
            return false;
        }

        if (decision.ReviewAfter is not null && decision.ReviewAfter.Value < options.EvaluationDate)
        {
            gapReason = $"trust decision '{decision.Id}' expired on '{decision.ReviewAfter.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}'.";
            return false;
        }

        string sourceHash = EvidenceHashing.NormalizeHash(assumption.Source.Sha256);
        if (!decision.BoundArtifactHashes.Select(EvidenceHashing.NormalizeHash).Contains(sourceHash, StringComparer.Ordinal))
        {
            gapReason = $"trust decision '{decision.Id}' does not bind assumption source artifact hash '{sourceHash}'.";
            return false;
        }

        gapReason = string.Empty;
        return true;
    }

    private static EvidenceProjection BuildProjection(EvidenceManifest manifest, ObligationState state, EvidenceValidatorOptions options)
    {
        string obligationId = state.Obligation.Id;
        List<string> blockingReasons = new();
        blockingReasons.AddRange(state.SemanticReasons);
        blockingReasons.AddRange(state.ValidationReasons);
        if (state.Verification == VerificationFacet.NotRun)
        {
            blockingReasons.Add($"obligation '{obligationId}' has no usable verification receipt.");
        }
        else if (state.Verification != VerificationFacet.Proved)
        {
            blockingReasons.Add($"obligation '{obligationId}' verification verdict is {VerificationText(state.Verification)}.");
        }

        blockingReasons.AddRange(state.StaleReasons);
        blockingReasons.AddRange(state.DependencyReasons);
        bool currentProofClaim = state.Semantic == SemanticState.Approved
            && state.Validation == ValidationFacet.Validated
            && state.Verification == VerificationFacet.Proved
            && state.Freshness == FreshnessFacet.Current
            && blockingReasons.Count == 0;
        return new EvidenceProjection(
            manifest.Repository,
            options.RequestedCommit ?? manifest.Commit,
            obligationId,
            state.Semantic,
            state.Validation,
            state.Verification,
            state.Freshness,
            state.Trust,
            currentProofClaim,
            blockingReasons,
            state.Obligation.Ci,
            state.Obligation.Backend,
            state.Obligation.Receipt?.Sha256,
            state.TrustedAssumptions,
            state.TrustGapReasons,
            state.StaleReasons,
            Limitations);
    }

    private static EvidenceProjection FailClosedProjection(EvidenceManifest manifest, Obligation obligation, EvidenceValidatorOptions options, ManifestValidationResult structural)
    {
        List<string> blockingReasons = new() { "manifest validation failed" };
        blockingReasons.AddRange(structural.Errors);
        List<string> trustGapReasons = new();
        TrustFacet trust = TrustFacet.NotEvaluated;
        if (options.Consumer is not null)
        {
            trust = TrustFacet.Untrusted;
            trustGapReasons.Add($"consumer '{options.Consumer}': manifest validation failed; reliance is denied.");
        }

        return new EvidenceProjection(
            manifest.Repository,
            options.RequestedCommit ?? manifest.Commit,
            obligation.Id,
            SemanticState.Candidate,
            ValidationFacet.Invalid,
            VerificationFacet.Error,
            FreshnessFacet.Stale,
            trust,
            false,
            blockingReasons,
            obligation.Ci,
            obligation.Backend,
            obligation.Receipt?.Sha256,
            Array.Empty<string>(),
            trustGapReasons,
            Array.Empty<string>(),
            Limitations);
    }

    private static string VerificationText(VerificationFacet verification)
    {
        if (verification == VerificationFacet.Refuted)
        {
            return "refuted";
        }

        if (verification == VerificationFacet.Inconclusive)
        {
            return "inconclusive";
        }

        return "error";
    }

    private static string EdgeTypeText(EdgeType type)
    {
        if (type == EdgeType.Inherits)
        {
            return "inherits";
        }

        if (type == EdgeType.Composes)
        {
            return "composes";
        }

        return "references";
    }

    private static bool ContainsId(IReadOnlyList<AssumptionRecord> assumptions, string assumptionId)
    {
        foreach (AssumptionRecord assumption in assumptions)
        {
            if (string.Equals(assumption.Id, assumptionId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsObligationId(IReadOnlyList<Obligation> obligations, string obligationId)
    {
        foreach (Obligation obligation in obligations)
        {
            if (string.Equals(obligation.Id, obligationId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsCommitSha(string value)
    {
        if (value.Length != 40)
        {
            return false;
        }

        foreach (char c in value)
        {
            bool isHex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!isHex)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Per-obligation mutable evaluation state; never exposed publicly.</summary>
    private sealed class ObligationState
    {
        public ObligationState(Obligation obligation)
        {
            this.Obligation = obligation;
        }

        public Obligation Obligation { get; }

        public SemanticState Semantic { get; set; } = SemanticState.Candidate;

        public ValidationFacet Validation { get; set; } = ValidationFacet.Invalid;

        public VerificationFacet Verification { get; set; } = VerificationFacet.NotRun;

        public FreshnessFacet Freshness { get; set; } = FreshnessFacet.Stale;

        public TrustFacet Trust { get; set; } = TrustFacet.NotEvaluated;

        public List<string> SemanticReasons { get; } = new();

        public List<string> ValidationReasons { get; } = new();

        public List<string> StaleReasons { get; } = new();

        public List<string> DependencyReasons { get; } = new();

        public List<string> TrustGapReasons { get; } = new();

        public List<string> TrustedAssumptions { get; } = new();
    }
}