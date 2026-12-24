#!/usr/bin/env bash
# Fails unless the pushed tag is on main, matches <Version>, and has a CHANGELOG section. Writes
# the section to release-notes.md and the version to the step's output. Needs PROJECT, and a
# checkout with full history.
set -euo pipefail

tag="${GITHUB_REF_NAME}"
version="${tag#v}"
git fetch --quiet origin main
if ! git merge-base --is-ancestor "$GITHUB_SHA" origin/main; then
  echo "::error::$tag is not on main. Releases are tagged on main."
  exit 1
fi
# Both packages take <Version> from Directory.Build.props.
project_version="$(dotnet msbuild "$PROJECT" -getProperty:Version)"
if [ "$project_version" != "$version" ]; then
  echo "::error::$tag does not match the project version $project_version."
  exit 1
fi
awk -v heading="## $version" '
  $0 == heading { found = 1; next }
  found && /^## / { exit }
  found { print }
' CHANGELOG.md > release-notes.md
if ! grep -q '[^[:space:]]' release-notes.md; then
  echo "::error::CHANGELOG.md has no '## $version' section."
  exit 1
fi
echo "version=$version" >> "$GITHUB_OUTPUT"
