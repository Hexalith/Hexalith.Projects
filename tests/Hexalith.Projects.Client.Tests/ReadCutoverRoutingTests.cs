namespace Hexalith.Projects.Client.Tests;

using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.Projects.Client;

using Shouldly;
using Xunit;

/// <summary>Exercises exhaustive evidence admission, explicit rollback and immutable startup selection.</summary>
public sealed class ReadCutoverRoutingTests
{
    private const string Revision = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string Contract = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";
    private static readonly ProjectsReadIntrinsicIdentity SyntheticIntrinsicIdentity = new(
        Revision,
        Contract,
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Hexalith.Projects.Client"] = new('1', 64),
            ["Hexalith.Projects.Contracts"] = new('2', 64),
            ["Hexalith.EventStore.Client"] = new('3', 64),
            ["Hexalith.EventStore.Contracts"] = new('4', 64),
        });

    [Theory]
    [InlineData("null-receipt")]
    [InlineData("boolean-receipt")]
    [InlineData("inconsistent-total")]
    [InlineData("not-run")]
    [InlineData("inconsistent-passed")]
    [InlineData("missing-not-run")]
    public void MalformedOrUnexecutedNativeReceiptsSelectUnavailable(string fault)
    {
        string directory = Path.Combine(Path.GetTempPath(), "story67-xml-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string xml = BuildNativeXml(AllPassingTestNames());
            int total = AllPassingTestNames().Count;
            xml = fault switch
            {
                "inconsistent-total" => xml.Replace($"total=\"{total}\"", $"total=\"{total + 1}\"", StringComparison.Ordinal),
                "not-run" => xml.Replace("not-run=\"0\"", "not-run=\"1\"", StringComparison.Ordinal),
                "missing-not-run" => xml.Replace(" not-run=\"0\"", string.Empty, StringComparison.Ordinal),
                "inconsistent-passed" => xml.Replace($"passed=\"{total}\"", $"passed=\"{total - 1}\"", StringComparison.Ordinal),
                _ => xml,
            };
            byte[] xmlBytes = System.Text.Encoding.UTF8.GetBytes(xml);
            File.WriteAllBytes(Path.Combine(directory, "native.xml"), xmlBytes);
            string xmlHash = Convert.ToHexString(SHA256.HashData(xmlBytes));
            JsonObject evidence = Evidence(xmlHash);
            evidence["nativeReceipts"] = new JsonArray(new JsonObject { ["path"] = "native.xml", ["sha256"] = xmlHash });
            if (fault == "null-receipt") ((JsonArray)evidence["nativeReceipts"]!)[0] = null;
            if (fault == "boolean-receipt") ((JsonArray)evidence["nativeReceipts"]!)[0] = true;
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(evidence);
            string path = Path.Combine(directory, "receipt.json");
            File.WriteAllBytes(path, bytes);
            ProjectsReadRouteSelection selected = ProjectsReadRouteSelection.Create(new ProjectsReadRoutingOptions
            {
                Mode = "Supported", EvidencePath = path, EvidenceHash = Convert.ToHexString(SHA256.HashData(bytes)), SourceRevision = Revision, ContractHash = Contract,
            }, SyntheticIntrinsicIdentity);
            selected.Mode.ShouldBe("Unavailable");
            selected.RefusalReason.ShouldBe("native-receipts-rejected");
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void CompleteSyntheticGateControlRequiresEveryExecutedCell()
    {
        JsonObject evidence = Evidence();
        Activate(evidence).ShouldBeTrue();
        var cases = (JsonArray)evidence["cases"]!;
        foreach (JsonNode? cell in cases.ToArray())
        {
            int position = cases.IndexOf(cell);
            cases.RemoveAt(position);
            Activate(evidence).ShouldBeFalse();
            cases.Insert(position, cell);
        }
        cases.Add(cases[0]!.DeepClone());
        Activate(evidence).ShouldBeFalse();
    }

    [Theory]
    [InlineData("executed")]
    [InlineData("passed")]
    [InlineData("canonicalOutput")]
    [InlineData("independentKeys")]
    [InlineData("exactPositions")]
    [InlineData("cursorScope")]
    [InlineData("isolation")]
    [InlineData("supportedOnlyAssertions")]
    [InlineData("noDomainWrites")]
    public void AnyFailedOrUnexecutedComparisonBlocksActivation(string field)
    {
        JsonObject evidence = Evidence();
        evidence["cases"]![0]![field] = false;
        Activate(evidence).ShouldBeFalse();
        ((JsonObject)evidence["cases"]![0]!).Remove(field);
        Activate(evidence).ShouldBeFalse();
    }

    [Fact]
    public void SkipsWrongRevisionContractOrRulesCannotPass()
    {
        foreach (string field in new[] { "sourceRevision", "contractHash", "normalizationRevision" })
        {
            JsonObject evidence = Evidence();
            evidence[field] = "other";
            Activate(evidence).ShouldBeFalse();
        }
        JsonObject skipped = Evidence();
        skipped["cases"]![0]!["skipped"] = true;
        Activate(skipped).ShouldBeFalse();
    }

    [Fact]
    public void ExplicitRollbackRequiresItsOwnSecurityProofAndFailureNeverChangesSelection()
    {
        string directory = Path.Combine(Path.GetTempPath(), "story67-rollback-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            byte[] xml = System.Text.Encoding.UTF8.GetBytes(BuildNativeXml(AllPassingTestNames()));
            File.WriteAllBytes(Path.Combine(directory, "native.xml"), xml);
            string xmlHash = Convert.ToHexString(SHA256.HashData(xml));
            JsonObject evidence = Evidence(xmlHash);
            evidence["nativeReceipts"] = new JsonArray(new JsonObject { ["path"] = "native.xml", ["sha256"] = xmlHash });
            string path = Path.Combine(directory, "receipt.json");
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(evidence);
            File.WriteAllBytes(path, bytes);
            ProjectsReadRoutingOptions options = new()
            {
                Mode = "Supported", EvidencePath = path, EvidenceHash = Convert.ToHexString(SHA256.HashData(bytes)),
                SourceRevision = Revision, ContractHash = Contract,
            };
            ProjectsReadRouteSelection selected = ProjectsReadRouteSelection.Create(options, SyntheticIntrinsicIdentity);
            selected.Mode.ShouldBe("Supported");
            options.Mode = "LegacyRollback";
            ProjectsReadRouteSelection.Create(options, SyntheticIntrinsicIdentity).Mode.ShouldBe("Unavailable");
            selected.Mode.ShouldBe("Supported");

            evidence["legacySecurity"] = new JsonArray(ProjectReadCutoverGate.Operations.Select(operation => (JsonNode)new JsonObject
            {
                ["operation"] = operation, ["executed"] = true, ["passed"] = true, ["currentAuthority"] = true,
                ["safeMetadata"] = true, ["safeDenial"] = true, ["noDomainWrites"] = true, ["nativeXmlHash"] = xmlHash, ["nativeTestName"] = "rollback:" + operation,
            }).ToArray());
            bytes = JsonSerializer.SerializeToUtf8Bytes(evidence);
            File.WriteAllBytes(path, bytes);
            options.EvidenceHash = Convert.ToHexString(SHA256.HashData(bytes));
            ProjectsReadRouteSelection.Create(options, SyntheticIntrinsicIdentity).Mode.ShouldBe("LegacyRollback");
            evidence["legacySecurity"]![0]!["currentAuthority"] = false;
            bytes = JsonSerializer.SerializeToUtf8Bytes(evidence);
            File.WriteAllBytes(path, bytes);
            options.EvidenceHash = Convert.ToHexString(SHA256.HashData(bytes));
            ProjectsReadRouteSelection.Create(options, SyntheticIntrinsicIdentity).Mode.ShouldBe("Unavailable");
            selected.Mode.ShouldBe("Supported");
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Theory]
    [InlineData("evidence-hash", "evidence-hash-mismatch")]
    [InlineData("receipt-hash", "native-receipts-rejected")]
    [InlineData("receipt-traversal", "native-receipts-rejected")]
    [InlineData("duplicate-property", "duplicate-evidence-property")]
    [InlineData("missing-test-name", "supported-gate-rejected")]
    [InlineData("unmatched-test-name", "native-receipts-rejected")]
    [InlineData("aliased-cell-test", "supported-gate-rejected")]
    [InlineData("single-test-all-cells", "supported-gate-rejected")]
    [InlineData("aliased-host-and-parity-test", "supported-gate-rejected")]
    [InlineData("aliased-identity-and-parity-test", "supported-gate-rejected")]
    [InlineData("aliased-identity-and-host-test", "supported-gate-rejected")]
    [InlineData("aliased-cell-and-parity-test", "supported-gate-rejected")]
    [InlineData("aliased-cell-and-host-test", "supported-gate-rejected")]
    [InlineData("aliased-cell-and-identity-test", "supported-gate-rejected")]
    [InlineData("missing-contract-parity-proof", "supported-gate-rejected")]
    [InlineData("empty-contract-parity-tests", "supported-gate-rejected")]
    [InlineData("duplicate-contract-parity-tests", "supported-gate-rejected")]
    [InlineData("mismatched-contract-parity-hash", "native-receipts-rejected")]
    [InlineData("unmatched-contract-parity-test", "native-receipts-rejected")]
    [InlineData("unmatched-host-parity-test", "native-receipts-rejected")]
    [InlineData("missing-identity-proof", "supported-gate-rejected")]
    [InlineData("empty-identity-tests", "supported-gate-rejected")]
    [InlineData("malformed-ulid-hash", "supported-gate-rejected")]
    [InlineData("mismatched-identity-hash", "native-receipts-rejected")]
    [InlineData("unmatched-identity-test", "native-receipts-rejected")]
    [InlineData("unverified-ulid-hash", "native-receipts-rejected")]
    [InlineData("contractParity", "supported-gate-rejected")]
    [InlineData("identityCompatibility", "supported-gate-rejected")]
    [InlineData("mode-case", "invalid-mode")]
    [InlineData("missing-evidence", "evidence-file-missing")]
    [InlineData("missing-contract-hash", "missing-evidence-configuration")]
    [InlineData("missing-receipt", "native-receipts-rejected")]
    public void InvalidStartupEvidenceHasABoundedRefusalReason(string fault, string reason)
    {
        string directory = Path.Combine(Path.GetTempPath(), "story67-refusal-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            byte[] xml = System.Text.Encoding.UTF8.GetBytes(BuildNativeXml(AllPassingTestNames()));
            File.WriteAllBytes(Path.Combine(directory, "native.xml"), xml);
            string hash = Convert.ToHexString(SHA256.HashData(xml));
            JsonObject evidence = Evidence(hash);
            evidence["nativeReceipts"] = new JsonArray(new JsonObject { ["path"] = "native.xml", ["sha256"] = hash });
            if (fault == "receipt-hash") evidence["nativeReceipts"]![0]!["sha256"] = new string('c', 64);
            if (fault == "receipt-traversal") evidence["nativeReceipts"]![0]!["path"] = "../native.xml";
            if (fault == "missing-test-name") ((JsonObject)evidence["cases"]![0]!).Remove("nativeTestName");
            if (fault == "unmatched-test-name") evidence["cases"]![0]!["nativeTestName"] = "absent-native-test";
            if (fault == "aliased-cell-test") evidence["cases"]![1]!["nativeTestName"] = evidence["cases"]![0]!["nativeTestName"]!.GetValue<string>();
            if (fault == "single-test-all-cells")
            {
                foreach (JsonNode? cell in (JsonArray)evidence["cases"]!) cell!["nativeTestName"] = "cell:list/complete";
            }
            if (fault == "aliased-host-and-parity-test") evidence["contractParityProof"]!["hostNativeTest"] = "parity:fingerprint";
            if (fault == "aliased-identity-and-parity-test") evidence["identityCompatibilityProof"]!["nativeTests"] = new JsonArray("parity:fingerprint");
            if (fault == "aliased-identity-and-host-test") evidence["identityCompatibilityProof"]!["nativeTests"] = new JsonArray("parity:host");
            if (fault == "aliased-cell-and-parity-test") evidence["cases"]![0]!["nativeTestName"] = "parity:fingerprint";
            if (fault == "aliased-cell-and-host-test") evidence["cases"]![0]!["nativeTestName"] = "parity:host";
            if (fault == "aliased-cell-and-identity-test") evidence["cases"]![0]!["nativeTestName"] = "identity:opaque";
            if (fault == "missing-contract-parity-proof") evidence.Remove("contractParityProof");
            if (fault == "empty-contract-parity-tests") evidence["contractParityProof"]!["nativeTests"] = new JsonArray();
            if (fault == "duplicate-contract-parity-tests") evidence["contractParityProof"]!["nativeTests"] = new JsonArray("parity:fingerprint", "parity:fingerprint");
            if (fault == "mismatched-contract-parity-hash") evidence["contractParityProof"]!["nativeXmlHash"] = new string('d', 64);
            if (fault == "unmatched-contract-parity-test") evidence["contractParityProof"]!["nativeTests"] = new JsonArray("parity:absent");
            if (fault == "unmatched-host-parity-test") evidence["contractParityProof"]!["hostNativeTest"] = "parity:host-absent";
            if (fault == "missing-identity-proof") evidence.Remove("identityCompatibilityProof");
            if (fault == "empty-identity-tests") evidence["identityCompatibilityProof"]!["nativeTests"] = new JsonArray();
            if (fault == "malformed-ulid-hash") evidence["identityCompatibilityProof"]!["currentUlidNativeXmlHash"] = "not-a-digest";
            if (fault == "mismatched-identity-hash") evidence["identityCompatibilityProof"]!["nativeXmlHash"] = new string('e', 64);
            if (fault == "unmatched-identity-test") evidence["identityCompatibilityProof"]!["nativeTests"] = new JsonArray("identity:absent");
            if (fault == "unverified-ulid-hash") evidence["identityCompatibilityProof"]!["currentUlidNativeXmlHash"] = new string('f', 64);
            if (fault is "contractParity" or "identityCompatibility") evidence[fault] = false;
            string json = evidence.ToJsonString();
            if (fault == "duplicate-property") json = json.Insert(1, "\"contractParity\":true,");
            byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);
            string path = Path.Combine(directory, "receipt.json");
            File.WriteAllBytes(path, bytes);
            var options = new ProjectsReadRoutingOptions { Mode = fault == "mode-case" ? "supported" : "Supported",
                EvidencePath = path, EvidenceHash = fault == "evidence-hash" ? new string('c', 64) : Convert.ToHexString(SHA256.HashData(bytes)),
                SourceRevision = Revision, ContractHash = fault == "missing-contract-hash" ? null : Contract };
            if (fault == "missing-evidence") File.Delete(path);
            if (fault == "missing-receipt") File.Delete(Path.Combine(directory, "native.xml"));
            var selected = ProjectsReadRouteSelection.Create(options, SyntheticIntrinsicIdentity);
            selected.Mode.ShouldBe("Unavailable");
            selected.RefusalReason.ShouldBe(reason);
            selected.RefusalReason!.ShouldNotContain(directory);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Theory]
    [InlineData("revision-mismatch", "intrinsic-revision-mismatch")]
    [InlineData("contract-mismatch", "intrinsic-contract-mismatch")]
    [InlineData("dependency-missing", "intrinsic-dependency-missing")]
    [InlineData("dependency-entry-missing", "intrinsic-dependency-missing")]
    [InlineData("dependency-mismatch", "intrinsic-dependency-mismatch")]
    [InlineData("revision-unavailable", "intrinsic-revision-unavailable")]
    public void StaleReceiptWithMatchingStaleOptionsFailsClosedAgainstIntrinsicRuntimeIdentity(string fault, string expectedReason)
    {
        string directory = Path.Combine(Path.GetTempPath(), "story67-intrinsic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            byte[] xml = System.Text.Encoding.UTF8.GetBytes(BuildNativeXml(AllPassingTestNames()));
            File.WriteAllBytes(Path.Combine(directory, "native.xml"), xml);
            string xmlHash = Convert.ToHexString(SHA256.HashData(xml));
            JsonObject evidence = Evidence(xmlHash);
            evidence["nativeReceipts"] = new JsonArray(new JsonObject { ["path"] = "native.xml", ["sha256"] = xmlHash });

            ProjectsReadIntrinsicIdentity runtimeIdentity = SyntheticIntrinsicIdentity;
            if (fault == "revision-mismatch")
            {
                runtimeIdentity = runtimeIdentity with { SourceRevision = new string('9', 40) };
            }
            else if (fault == "contract-mismatch")
            {
                runtimeIdentity = runtimeIdentity with { ContractHash = new string('8', 64) };
            }
            else if (fault == "dependency-missing")
            {
                evidence.Remove("dependencyFingerprints");
            }
            else if (fault == "dependency-entry-missing")
            {
                ((JsonObject)evidence["dependencyFingerprints"]!).Remove("Hexalith.EventStore.Client");
            }
            else if (fault == "dependency-mismatch")
            {
                Dictionary<string, string> updated = new(runtimeIdentity.DependencyFingerprints, StringComparer.Ordinal)
                {
                    ["Hexalith.EventStore.Client"] = new('7', 64),
                };
                runtimeIdentity = runtimeIdentity with { DependencyFingerprints = updated };
            }
            else if (fault == "revision-unavailable")
            {
                runtimeIdentity = runtimeIdentity with { SourceRevision = null };
            }

            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(evidence);
            string path = Path.Combine(directory, "receipt.json");
            File.WriteAllBytes(path, bytes);
            ProjectsReadRoutingOptions staleMatchingOptions = new()
            {
                Mode = "Supported",
                EvidencePath = path,
                EvidenceHash = Convert.ToHexString(SHA256.HashData(bytes)),
                SourceRevision = Revision,
                ContractHash = Contract,
            };

            ProjectsReadRouteSelection selected = ProjectsReadRouteSelection.Create(staleMatchingOptions, runtimeIdentity);
            selected.Mode.ShouldBe("Unavailable");
            selected.RefusalReason.ShouldBe(expectedReason);
            selected.RefusalReason!.ShouldNotContain(directory);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void RollbackEnforcesIntrinsicRevisionAndDependencyBinding()
    {
        string directory = Path.Combine(Path.GetTempPath(), "story67-rollback-intrinsic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            byte[] xml = System.Text.Encoding.UTF8.GetBytes(BuildNativeXml(AllPassingTestNames()));
            File.WriteAllBytes(Path.Combine(directory, "native.xml"), xml);
            string xmlHash = Convert.ToHexString(SHA256.HashData(xml));
            JsonObject evidence = Evidence(xmlHash);
            evidence["nativeReceipts"] = new JsonArray(new JsonObject { ["path"] = "native.xml", ["sha256"] = xmlHash });
            evidence["legacySecurity"] = new JsonArray(ProjectReadCutoverGate.Operations.Select(operation => (JsonNode)new JsonObject
            {
                ["operation"] = operation, ["executed"] = true, ["passed"] = true, ["currentAuthority"] = true,
                ["safeMetadata"] = true, ["safeDenial"] = true, ["noDomainWrites"] = true, ["nativeXmlHash"] = xmlHash, ["nativeTestName"] = "rollback:" + operation,
            }).ToArray());
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(evidence);
            string path = Path.Combine(directory, "receipt.json");
            File.WriteAllBytes(path, bytes);
            ProjectsReadRoutingOptions options = new()
            {
                Mode = "LegacyRollback",
                EvidencePath = path,
                EvidenceHash = Convert.ToHexString(SHA256.HashData(bytes)),
                SourceRevision = Revision,
            };

            ProjectsReadRouteSelection.Create(options, SyntheticIntrinsicIdentity).Mode.ShouldBe("LegacyRollback");

            ProjectsReadRouteSelection staleRevision = ProjectsReadRouteSelection.Create(
                options,
                SyntheticIntrinsicIdentity with { SourceRevision = new string('9', 40) });
            staleRevision.Mode.ShouldBe("Unavailable");
            staleRevision.RefusalReason.ShouldBe("intrinsic-revision-mismatch");

            Dictionary<string, string> changedDeps = new(SyntheticIntrinsicIdentity.DependencyFingerprints, StringComparer.Ordinal)
            {
                ["Hexalith.Projects.Contracts"] = new('6', 64),
            };
            ProjectsReadRouteSelection staleDependency = ProjectsReadRouteSelection.Create(
                options,
                SyntheticIntrinsicIdentity with { DependencyFingerprints = changedDeps });
            staleDependency.Mode.ShouldBe("Unavailable");
            staleDependency.RefusalReason.ShouldBe("intrinsic-dependency-mismatch");
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void CurrentIntrinsicIdentityBindsCompiledContractSpineAndCoreAssemblies()
    {
        ProjectsReadIntrinsicIdentity current = ProjectsReadIntrinsicIdentity.Current;
        current.ContractHash.ShouldBe(Hexalith.Projects.Client.Generated.HexalithProjectsGeneratedArtifacts.ContractSpineSha256);
        current.DependencyFingerprints.Keys.ShouldContain("Hexalith.Projects.Client");
        current.DependencyFingerprints.Keys.ShouldContain("Hexalith.Projects.Contracts");
        current.DependencyFingerprints.Keys.ShouldContain("Hexalith.EventStore.Client");
        current.DependencyFingerprints.Keys.ShouldContain("Hexalith.EventStore.Contracts");
        string? entryAssemblyName = System.Reflection.Assembly.GetEntryAssembly()?.GetName().Name;
        if (!string.IsNullOrWhiteSpace(entryAssemblyName))
        {
            current.DependencyFingerprints.Keys.ShouldContain(entryAssemblyName);
        }

        current.DependencyFingerprints.Values.ShouldAllBe(value => value.Length == 64 && value.All(Uri.IsHexDigit));

        ProjectsReadIntrinsicIdentity.ExtractGitRevision("1.0.0+" + Revision).ShouldBe(Revision);
        ProjectsReadIntrinsicIdentity.ExtractGitRevision("1.0.0+" + Revision + ".dirty").ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ExtractGitRevision("1.0.0+local").ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ExtractGitRevision("1.0.0").ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ExtractGitRevision(null).ShouldBeNull();

        // Dirty or non-commit '+' informational version suffixes fail closed without falling back to SourceRevisionId metadata.
        ProjectsReadIntrinsicIdentity.ResolveAssemblyRevision("1.0.0+local", Revision).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveAssemblyRevision("1.0.0+" + Revision + ".dirty", Revision).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveAssemblyRevision("1.0.0+", Revision).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveAssemblyRevision("1.0.0", Revision).ShouldBe(Revision);
        ProjectsReadIntrinsicIdentity.ResolveAssemblyRevision(null, Revision).ShouldBe(Revision);

        // When an entry assembly is present, both entry and client assemblies must carry clean matching 40-hex revisions.
        string otherRevision = new('c', 40);
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(true, "1.0.0+" + Revision, null, "1.0.0+" + Revision, null).ShouldBe(Revision);
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(true, "1.0.0+local", Revision, "1.0.0+" + Revision, Revision).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(true, "1.0.0+" + Revision + ".dirty", Revision, "1.0.0+" + Revision, Revision).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(true, "1.0.0+" + Revision, null, "1.0.0+local", Revision).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(true, "1.0.0+" + Revision, null, "1.0.0+" + otherRevision, null).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(true, null, null, "1.0.0+" + Revision, null).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(true, "1.0.0+" + Revision, null, null, null).ShouldBeNull();
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(false, null, null, "1.0.0+" + Revision, null).ShouldBe(Revision);
        ProjectsReadIntrinsicIdentity.ResolveRuntimeRevision(false, null, null, "1.0.0+local", Revision).ShouldBeNull();

        // Default Create(options) rejects a synthetic stale receipt even when options match the stale receipt.
        string directory = Path.Combine(Path.GetTempPath(), "story67-default-intrinsic-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            byte[] xml = System.Text.Encoding.UTF8.GetBytes(BuildNativeXml(AllPassingTestNames()));
            File.WriteAllBytes(Path.Combine(directory, "native.xml"), xml);
            string xmlHash = Convert.ToHexString(SHA256.HashData(xml));
            JsonObject stale = Evidence(xmlHash);
            stale["nativeReceipts"] = new JsonArray(new JsonObject { ["path"] = "native.xml", ["sha256"] = xmlHash });
            byte[] staleBytes = JsonSerializer.SerializeToUtf8Bytes(stale);
            string stalePath = Path.Combine(directory, "stale.json");
            File.WriteAllBytes(stalePath, staleBytes);

            ProjectsReadRouteSelection rejected = ProjectsReadRouteSelection.Create(new ProjectsReadRoutingOptions
            {
                Mode = "Supported",
                EvidencePath = stalePath,
                EvidenceHash = Convert.ToHexString(SHA256.HashData(staleBytes)),
                SourceRevision = Revision,
                ContractHash = Contract,
            });
            rejected.Mode.ShouldBe("Unavailable");
            rejected.RefusalReason.ShouldBeOneOf("intrinsic-revision-mismatch", "intrinsic-revision-unavailable");

            if (current.SourceRevision is not null)
            {
                JsonObject matching = Evidence(xmlHash, current);
                matching["nativeReceipts"] = new JsonArray(new JsonObject { ["path"] = "native.xml", ["sha256"] = xmlHash });
                byte[] matchingBytes = JsonSerializer.SerializeToUtf8Bytes(matching);
                string matchingPath = Path.Combine(directory, "matching.json");
                File.WriteAllBytes(matchingPath, matchingBytes);

                ProjectsReadRouteSelection admitted = ProjectsReadRouteSelection.Create(new ProjectsReadRoutingOptions
                {
                    Mode = "Supported",
                    EvidencePath = matchingPath,
                    EvidenceHash = Convert.ToHexString(SHA256.HashData(matchingBytes)),
                    SourceRevision = current.SourceRevision,
                    ContractHash = current.ContractHash,
                });
                admitted.Mode.ShouldBe("Supported");
                admitted.RefusalReason.ShouldBeNull();
            }
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    [Fact]
    public void RollbackRejectsSingleTestAliasingAcrossLegacySlices()
    {
        string directory = Path.Combine(Path.GetTempPath(), "story67-rollback-alias-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            byte[] xml = System.Text.Encoding.UTF8.GetBytes(BuildNativeXml(AllPassingTestNames()));
            File.WriteAllBytes(Path.Combine(directory, "native.xml"), xml);
            string hash = Convert.ToHexString(SHA256.HashData(xml));
            JsonObject evidence = new()
            {
                ["sourceRevision"] = Revision,
                ["nativeReceipts"] = new JsonArray(new JsonObject { ["path"] = "native.xml", ["sha256"] = hash }),
                ["legacySecurity"] = new JsonArray(ProjectReadCutoverGate.Operations.Select(operation => (JsonNode)new JsonObject
                {
                    ["operation"] = operation, ["executed"] = true, ["passed"] = true, ["currentAuthority"] = true,
                    ["safeMetadata"] = true, ["safeDenial"] = true, ["noDomainWrites"] = true, ["nativeXmlHash"] = hash, ["nativeTestName"] = "rollback:list",
                }).ToArray()),
            };
            using (JsonDocument parsed = JsonDocument.Parse(evidence.ToJsonString()))
            {
                ProjectReadCutoverGate.CanRollback(parsed.RootElement, Revision).ShouldBeFalse();
            }

            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(evidence);
            string path = Path.Combine(directory, "receipt.json");
            File.WriteAllBytes(path, bytes);
            ProjectsReadRouteSelection selected = ProjectsReadRouteSelection.Create(new ProjectsReadRoutingOptions
            {
                Mode = "LegacyRollback",
                EvidencePath = path,
                EvidenceHash = Convert.ToHexString(SHA256.HashData(bytes)),
                SourceRevision = Revision,
            });
            selected.Mode.ShouldBe("Unavailable");
            selected.RefusalReason.ShouldBe("legacy-security-rejected");
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private static bool Activate(JsonObject evidence)
    {
        using JsonDocument parsed = JsonDocument.Parse(evidence.ToJsonString());
        return ProjectReadCutoverGate.CanActivate(parsed.RootElement, Revision, Contract);
    }

    private static IReadOnlyList<string> AllPassingTestNames()
        => ProjectReadCutoverGate.Operations
            .SelectMany(operation => ProjectReadCutoverGate.Scenarios.Select(scenario => $"cell:{operation}/{scenario}"))
            .Concat(ProjectReadCutoverGate.Operations.Select(operation => $"rollback:{operation}"))
            .Concat(["parity:fingerprint", "parity:host", "identity:opaque"])
            .ToArray();

    private static string BuildNativeXml(IReadOnlyList<string> testNames)
    {
        string tests = string.Concat(testNames.Select(name => $"<test name=\"{System.Security.SecurityElement.Escape(name)}\" result=\"Pass\" />"));
        return $"<assemblies><assembly total=\"{testNames.Count}\" passed=\"{testNames.Count}\" failed=\"0\" skipped=\"0\" errors=\"0\" not-run=\"0\"><collection>{tests}</collection></assembly></assemblies>";
    }

    private static JsonObject Evidence(string xmlHash = Contract, ProjectsReadIntrinsicIdentity? identity = null)
    {
        ProjectsReadIntrinsicIdentity effective = identity ?? SyntheticIntrinsicIdentity;
        JsonObject deps = new();
        foreach (KeyValuePair<string, string> pair in effective.DependencyFingerprints)
        {
            deps[pair.Key] = pair.Value;
        }

        return new()
        {
            ["normalizationRevision"] = ProjectReadCutoverGate.NormalizationRevision, ["sourceRevision"] = effective.SourceRevision ?? Revision,
            ["contractHash"] = effective.ContractHash, ["contractParity"] = true, ["identityCompatibility"] = true,
            ["dependencyFingerprints"] = deps,
            ["contractParityProof"] = new JsonObject
            {
                ["nativeXmlHash"] = xmlHash,
                ["nativeTests"] = new JsonArray("parity:fingerprint"),
                ["hostNativeXmlHash"] = xmlHash,
                ["hostNativeTest"] = "parity:host",
            },
            ["identityCompatibilityProof"] = new JsonObject
            {
                ["nativeXmlHash"] = xmlHash,
                ["nativeTests"] = new JsonArray("identity:opaque"),
                ["currentUlidNativeXmlHash"] = xmlHash,
            },
            ["cases"] = new JsonArray(ProjectReadCutoverGate.Operations.SelectMany(operation => ProjectReadCutoverGate.Scenarios.Select(scenario => (JsonNode)new JsonObject
            {
                ["operation"] = operation, ["scenario"] = scenario, ["executed"] = true, ["passed"] = true, ["skipped"] = false,
                ["canonicalOutput"] = true, ["independentKeys"] = true, ["exactPositions"] = true,
                ["cursorScope"] = true, ["isolation"] = true, ["supportedOnlyAssertions"] = true, ["noDomainWrites"] = true,
                ["nativeXmlHash"] = xmlHash, ["nativeTestName"] = $"cell:{operation}/{scenario}",
            })).ToArray()),
        };
    }
}
