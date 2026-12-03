namespace Hexalith.Projects.Server.Tests.Queries;

using Hexalith.Projects.Server.Folders;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

/// <summary>Isolates injected owner responses to individual gateway comparison cells.</summary>
internal static class GatewayFixtureOwnerHttpClients
{
    /// <summary>Configures only the Projects fixture pipelines whose transport can inject an owner failure.</summary>
    /// <param name="services">The comparison host's services, after the SDK's defaults are installed.</param>
    /// <param name="createLoopback">A fresh in-process owner transport for each direct client.</param>
    internal static void Configure(IServiceCollection services, Func<HttpMessageHandler> createLoopback)
    {
        string[] faultableClients =
        [
            nameof(Hexalith.Conversations.Client.IConversationClient),
            FoldersV1ProjectReadDirectory.ClientName,
            nameof(Hexalith.Folders.Client.Generated.IClient),
            Options.DefaultName, // The SDK's signed DelegatedOwnerQueryClient calls CreateClient() without a name.
        ];
        foreach (string clientName in faultableClients)
        {
            IHttpClientBuilder client = services.AddHttpClient(clientName)
                .ConfigureAdditionalHttpMessageHandlers(static (handlers, _) =>
                {
                    for (int index = handlers.Count - 1; index >= 0; index--)
                    {
                        if (handlers[index] is ResilienceHandler)
                        {
                            handlers.RemoveAt(index);
                        }
                    }
                });
            // Builder already supplies this fixture's default loopback transport.
            if (clientName != Options.DefaultName)
            {
                client.ConfigurePrimaryHttpMessageHandler(createLoopback);
            }
        }
    }
}
