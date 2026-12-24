#!/usr/bin/env bash
# Source this file from Bash to prepare a Projects checkout for local Aspire commands.

projects_reference_roots() {
    local repository_root="$1" module_name
    export HexalithCommonsRoot="${HexalithCommonsRoot:-$repository_root/references/Hexalith.Commons}"
    for module_name in EventStore Tenants Folders Conversations Memories FrontComposer Parties McpCli Builds Platform; do
        export "Hexalith${module_name}Root=$repository_root/references/Hexalith.$module_name"
    done
    export HexalithTenantsBasePath="$repository_root/references/Hexalith.Tenants/src"
}

projects_prepare_source() {
    local repository_root="$1" workspace="$2" mapping_assignment builds_url
    local mapping_file="$workspace/preparation.json"
    local builds="$repository_root/references/Hexalith.Builds"
    local mapper_repo="$workspace/debug-mapper"
    local mapper_project="src/libraries/Hexalith.Builds.Module.Cli/Hexalith.Builds.Module.Cli.csproj"
    local mapper="src/libraries/Hexalith.Builds.Module.Cli/bin/Release/net11.0/Hexalith.Builds.Module.Cli.dll"
    # Builds v6.23.2 includes the per-item root binding fix and YamlDotNet 18.1.2.
    # It runs the mapper only. The Projects gitlinks still select all build inputs.
    local mapper_revision="7077a301e6156e21f0f5fdf74d9cc3c6e8a2ac73"

    git -c submodule.recurse=false clone --quiet --shared --no-checkout -- "$builds" "$mapper_repo" || return 1
    if ! git -C "$mapper_repo" cat-file -e "$mapper_revision^{commit}" 2>/dev/null; then
        builds_url=$(git -C "$repository_root" config -f .gitmodules --get submodule.Hexalith.Builds.url) || return 1
        git -C "$mapper_repo" fetch --no-recurse-submodules --no-tags "$builds_url" "$mapper_revision" || return 1
    fi
    git -c submodule.recurse=false -C "$mapper_repo" checkout --quiet --detach "$mapper_revision" || return 1
    mapper_repo=$(cd "$mapper_repo" && pwd) || return 1

    projects_reference_roots "$repository_root"
    unset CustomBeforeDirectoryBuildProps CustomAfterMicrosoftCommonProps CustomBeforeDirectoryBuildTargets
    unset CustomAfterDirectoryBuildTargets AfterMicrosoftNETSdkTargets HEXALITH_SOURCE_MAPPING_HASH

    # Keep compiler and restore messages out of the producer's JSON.
    (cd "$mapper_repo" && CI=true dotnet build "$mapper_project" --configuration Release --nologo \
        -p:UseHexalithProjectReferences=false -p:UseNuGetDeps=true -p:RestoreConfigFile=NuGet.ci.Config) >&2 || return 1

    export Configuration=Debug UseHexalithProjectReferences=true UseNuGetDeps=false
    if ! (cd "$repository_root" && dotnet "$mapper_repo/$mapper" prepare-build \
        --manifest module/hexalith.module-manifest.v2.json --mode source --workspace "$workspace/prepared" \
        --output json) >"$mapping_file"; then
        jq '.diagnostics[]? | {ruleId, phase, category, message}' "$mapping_file" >&2
        return 1
    fi
    jq -e '.status == "prepared" and .buildPreparation.environment.Configuration == "Debug" and
        (.buildPreparation.environment | keys | sort) ==
        (["AfterMicrosoftNETSdkTargets", "Configuration", "CustomAfterDirectoryBuildTargets",
          "CustomAfterMicrosoftCommonProps", "CustomBeforeDirectoryBuildProps",
          "CustomBeforeDirectoryBuildTargets", "HEXALITH_SOURCE_MAPPING_HASH"] | sort) and
        all(.buildPreparation.environment[]; type == "string" and all(explode[]; . >= 32))' \
        "$mapping_file" >/dev/null || { echo 'Projects source preparation did not return a valid Debug mapping.' >&2; return 1; }
    while IFS= read -r -d '' mapping_assignment; do
        export "$mapping_assignment"
    done < <(jq -j '.buildPreparation.environment | to_entries[] | .key + "=" + .value + "\u0000"' "$mapping_file")
}
