#if HEXALITH_SOURCE_FIXTURE
namespace Hexalith.Projects.Server.Tests.Queries;

using System.Collections.Concurrent;
using Hexalith.EventStore.Contracts.Projections;
using Microsoft.AspNetCore.Builder;

internal sealed class GatewayFixtureLocalRoutes
    {
        /// <summary>Enables the isolated native writer and enrolled receiver for one fixture.</summary>
        public bool NativeOwner { get; init; }
        /// <summary>The installed Projects catalog including the observed named capability fingerprint.</summary>
        public Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? ProjectCatalog { get; set; }
        public ConcurrentDictionary<string, Uri> Hosts { get; } = new();
        public System.Net.HttpStatusCode? OwnerStatusOverride { get; set; }
        public string? OwnerResponseOverride { get; set; }
        public bool TamperNextProjectQuery { get; set; }
        private int _bearerCount;
        public int BearerCount => Volatile.Read(ref _bearerCount);
        public bool HumanBearerForwarded => BearerCount != 0;
        public void RecordBearer() => Interlocked.Increment(ref _bearerCount);
        public int OwnerQueries { get; set; }
        public string? CutoverGatewayFailure { get; set; }
        /// <summary>Gets the actual serialized Gateway-to-Projects envelopes observed on the existing transport.</summary>
        public ConcurrentQueue<Hexalith.EventStore.Contracts.Queries.QueryEnvelope> ProjectQueries { get; } = new();
        public ConcurrentQueue<System.Net.HttpStatusCode> SignedSetupInspections { get; } = new();
        public ConcurrentQueue<ProjectionCurrentProof> SignedSetupProofs { get; } = new();
        public ConcurrentQueue<string> TransportResponses { get; } = new();
        public void Add(string name, WebApplication app) => Hosts[name] = new Uri(app.Urls.Single());
    }
#endif
