#if HEXALITH_SOURCE_FIXTURE
namespace Hexalith.Projects.Server.Tests.Queries;

using System.Collections.Concurrent;
using Hexalith.EventStore.Contracts.Projections;
using Microsoft.AspNetCore.Builder;

internal sealed class GatewayFixtureLocalRoutes
    {
        public ConcurrentDictionary<string, Uri> Hosts { get; } = new();
        public System.Net.HttpStatusCode? OwnerStatusOverride { get; set; }
        public string? OwnerResponseOverride { get; set; }
        public bool TamperNextProjectQuery { get; set; }
        public bool HumanBearerForwarded { get; set; }
        public int OwnerQueries { get; set; }
        public string? CutoverGatewayFailure { get; set; }
        /// <summary>Gets the actual serialized Gateway-to-Projects envelopes observed on the existing transport.</summary>
        public ConcurrentQueue<Hexalith.EventStore.Contracts.Queries.QueryEnvelope> ProjectQueries { get; } = new();
        public ConcurrentQueue<ProjectionCurrentProof> SignedSetupProofs { get; } = new();
        public ConcurrentQueue<string> TransportResponses { get; } = new();
        public void Add(string name, WebApplication app) => Hosts[name] = new Uri(app.Urls.Single());
    }
#endif
