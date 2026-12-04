using System.ClientModel;
using System.ClientModel.Primitives;
using Anthropic.Foundry;
using Azure.Identity;
using DviqMarketing.Core.Configuration;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;

namespace DviqMarketing.Core.Ai;

/// <summary>
/// Builds clients for the models in your Microsoft Foundry project.
/// Chat models are returned as <see cref="IChatClient"/> so the Agent Framework code is identical
/// whichever provider (Azure OpenAI, Claude, or other Foundry models) you test with.
/// </summary>
public static class FoundryClients
{
    private static readonly Lazy<DefaultAzureCredential> Credential = new(() => new DefaultAzureCredential());

    /// <summary>OpenAI v1 client for the Foundry resource (chat, image and speech deployments).</summary>
    public static OpenAIClient CreateOpenAIClient(FoundrySettings foundry)
    {
        var options = new OpenAIClientOptions
        {
            Endpoint = foundry.ResolveOpenAIEndpoint(),
            NetworkTimeout = TimeSpan.FromMinutes(5),
        };

        return string.IsNullOrWhiteSpace(foundry.ApiKey)
            ? new OpenAIClient(new BearerTokenPolicy(Credential.Value, foundry.TokenScope), options)
            : new OpenAIClient(new ApiKeyCredential(foundry.ApiKey), options);
    }

    /// <summary>Claude on Microsoft Foundry through the official Anthropic SDK.</summary>
    public static AnthropicFoundryClient CreateAnthropicClient(FoundrySettings foundry)
    {
        string resource = foundry.ResolveResourceName();
        IAnthropicFoundryCredentials credentials = string.IsNullOrWhiteSpace(foundry.ApiKey)
            ? new AnthropicFoundryIdentityTokenCredentials(Credential.Value, resource, null!)
            : new AnthropicFoundryApiKeyCredentials(foundry.ApiKey, resource);
        return new AnthropicFoundryClient(credentials);
    }

    public static IChatClient CreateChatClient(AppSettings settings)
    {
        ChatModelSettings chat = settings.Models.Chat;
        if (string.IsNullOrWhiteSpace(chat.Deployment))
        {
            throw new InvalidOperationException(
                "Models:Chat:Deployment is not set. Add it with dotnet user-secrets (see README.md).");
        }

        return chat.Provider.Trim().ToLowerInvariant() switch
        {
            "anthropic" or "claude" =>
                CreateAnthropicClient(settings.Foundry).AsIChatClient(chat.Deployment, chat.MaxOutputTokens),
            "openai" or "azureopenai" or "foundry" => CreateOpenAIChatClient(settings.Foundry, chat.Deployment),
            _ => throw new InvalidOperationException(
                $"Unknown Models:Chat:Provider '{chat.Provider}'. Use 'OpenAI' or 'Anthropic'."),
        };
    }

    private static IChatClient CreateOpenAIChatClient(FoundrySettings foundry, string deployment)
    {
        IChatClient chatClient = CreateOpenAIClient(foundry).GetChatClient(deployment).AsIChatClient();
        if (!string.Equals(deployment, "gpt-6-sol", StringComparison.OrdinalIgnoreCase))
        {
            return chatClient;
        }

        return new ChatClientBuilder(chatClient)
            .ConfigureOptions(options =>
            {
                options.RawRepresentationFactory ??= _ => new ChatCompletionOptions
                {
                    ReasoningEffortLevel = ChatReasoningEffortLevel.None,
                };
            })
            .Build();
    }
}
