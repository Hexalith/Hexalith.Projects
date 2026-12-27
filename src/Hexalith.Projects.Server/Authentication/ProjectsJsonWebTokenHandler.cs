// <copyright file="ProjectsJsonWebTokenHandler.cs" company="Hexalith">
// Copyright (c) Hexalith. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.
// </copyright>

namespace Hexalith.Projects.Server.Authentication;

using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

/// <summary>Checks signed Projects identity evidence before EventStore normalizes the human claims.</summary>
internal sealed class ProjectsJsonWebTokenHandler : JsonWebTokenHandler
{
    /// <inheritdoc />
    public override async Task<TokenValidationResult> ValidateTokenAsync(string token, TokenValidationParameters validationParameters)
    {
        TokenValidationResult result = await base.ValidateTokenAsync(token, validationParameters).ConfigureAwait(false);
        if (!result.IsValid)
        {
            return result;
        }

        if (result.SecurityToken is JsonWebToken jwt && result.ClaimsIdentity is { IsAuthenticated: true } identity
            && HasValidIdentity(jwt, identity))
        {
            return result;
        }

        return new TokenValidationResult { Exception = new SecurityTokenValidationException("The access token identity is invalid.") };
    }

    private static bool HasValidIdentity(JsonWebToken token, ClaimsIdentity identity)
    {
        // IdentityModel can coerce a numeric subject and omit malformed array members.
        using JsonDocument payload = JsonDocument.Parse(Base64UrlEncoder.DecodeBytes(token.EncodedPayload));
        if (!payload.RootElement.TryGetProperty("sub", out JsonElement subject)
            || subject.ValueKind != JsonValueKind.String
            || identity.FindAll("sub").ToArray() is not [Claim actor]
            || string.IsNullOrWhiteSpace(actor.Value) || actor.Value != subject.GetString()
            || identity.FindAll(ClaimTypes.NameIdentifier).Any(claim => claim.Value != actor.Value)
            || (identity.FindAll("act").Any(static claim => !string.IsNullOrWhiteSpace(claim.Value))
                && DualPrincipalClaimsHelper.Extract(new ClaimsPrincipal(identity), actor.Value).DelegationId is null))
        {
            return false;
        }

        // The shared normalizer unions raw grants. Inspect signed members before duplicate
        // names collapse so neither an earlier value nor an alias can expand permission.
        if (payload.RootElement.EnumerateObject().Count(static property =>
            property.Name is JwtBearerAuthenticationContract.HumanPermissionClaimType or "permissions") > 1)
        {
            return false;
        }

        ProjectTenantClaims.PreserveMalformedJwtClaims(identity, payload.RootElement);
        return true;
    }
}
