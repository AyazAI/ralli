#!/usr/bin/env bash
# Builds the committed code for the web and puts it on the gh-pages branch, which GitHub Pages serves.
set -euo pipefail
cd "$(dirname "$0")"
remote=$(git remote get-url origin)
commit=$(git rev-parse --short HEAD)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
git clone --quiet . "$work/source"
dotnet publish "$work/source/Ralli/Ralli.csproj" -f net10.0-browserwasm -c Release -o "$work/out"
cd "$work/out/wwwroot"
find . \( -name '*.br' -o -name '*.gz' \) -delete # GitHub Pages compresses files itself.
touch .nojekyll
git init --quiet -b gh-pages
git add -A
git -c user.name=AyazAI -c user.email=AyazAI@users.noreply.github.com commit --quiet -m "Web demo from $commit"
git push --force "$remote" gh-pages
