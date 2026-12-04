#!/usr/bin/env bash
# Publishes the packed Relay packages to nuget.org in dependency order.
#
#   NUGET_API_KEY=... scripts/publish.sh [version]
#
# The version defaults to <Version> in Directory.Build.props. The packages are packed first, so a
# stale .nupkg in artifacts/packages is never pushed, and --skip-duplicate keeps a re-run
# resumable after a partial push. The version must already be verified with the package smoke test
# (see "Verifying a version bump" in AGENTS.md).
set -euo pipefail

root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$root"

version="${1:-$(sed -n 's/.*<Version Condition=[^>]*>\([^<]*\)<\/Version>.*/\1/p' Directory.Build.props | head -n 1)}"

if [ -z "$version" ]; then
  echo "could not read the version from Directory.Build.props" >&2
  exit 1
fi

if [ -z "${NUGET_API_KEY:-}" ]; then
  echo "set NUGET_API_KEY to a nuget.org push key" >&2
  exit 1
fi

# dependencies before dependents, so nuget.org never sees a missing Relay dependency
packages=(
  Relay.FeatureBuilder.Abstractions
  Relay.Dispatcher
  Relay.Dispatcher.Adapters.InMemory
  Relay.Mapper
  Relay.Mapper.Adapters.InMemory
  Relay.Validation
  Relay.Validation.Adapters.InMemory
  Relay.Authorization
  Relay.Authorization.Adapters.InMemory
  Relay.DependencyInjection
)

echo "packing Relay $version"
dotnet pack Relay.slnx -c Release -o artifacts/packages

for package in "${packages[@]}"; do
  nupkg="artifacts/packages/$package.$version.nupkg"

  if [ ! -f "$nupkg" ]; then
    echo "missing $nupkg" >&2
    exit 1
  fi

  echo "pushing $nupkg"
  dotnet nuget push "$nupkg" \
    --api-key "$NUGET_API_KEY" \
    --source https://api.nuget.org/v3/index.json \
    --skip-duplicate
done

echo "published Relay $version"
